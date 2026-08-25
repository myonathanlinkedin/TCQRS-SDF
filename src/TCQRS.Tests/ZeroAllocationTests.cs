using System;
using System.Collections.Immutable;
using FluentAssertions;
using TCQRS.Core.Allocators;
using TCQRS.Core.Causal;
using Xunit;

namespace TCQRS.Tests
{
    public class ZeroAllocationTests
    {
        [Fact]
        public void ArenaAllocator_WithCausalNodeStruct_ShouldNotAllocateOnHeap()
        {
            // Arrange
            int nodeCount = 100_000;
            // Act
            using (var allocator = new ArenaAllocator<CausalNode>(nodeCount))
            {
                var span = allocator.GetSpan();
                
                // Warmup JIT untuk memastikan tidak ada alokasi compiler
                span[0] = new CausalNode
                {
                    EventId = "evt-warm",
                    StreamId = "str-warm",
                    Payload = ReadOnlyMemory<byte>.Empty,
                    Prerequisites = ImmutableArray<string>.Empty,
                    IngestedAt = DateTime.UtcNow
                };

                // Mulai mengukur MURNI alokasi instansiasi event
                long beforeAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
                
                for (int i = 1; i < nodeCount; i++)
                {
                    span[i] = new CausalNode
                    {
                        EventId = "evt-1", 
                        StreamId = "str-1",
                        Payload = ReadOnlyMemory<byte>.Empty,
                        Prerequisites = ImmutableArray<string>.Empty,
                        IngestedAt = DateTime.UtcNow
                    };
                }
                
                long afterAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
                long totalAllocated = afterAllocatedBytes - beforeAllocatedBytes;

                // Assert
                totalAllocated.Should().BeLessThan(1000, $"karena loop murni instansiasi struct ke dalam Span tidak boleh menggunakan Heap. Alokasi tercatat: {totalAllocated} bytes");
            }
        }
        [Fact]
        public void Ingest_10000Nodes_ShouldNotExceedAllocationThreshold()
        {
            var resolver = new TCQRS.Evaluator.TopologicalResolver(10000);
            
            // Warmup JIT
            resolver.Ingest(new CausalNode 
            { 
                EventId = "warmup", 
                Prerequisites = ImmutableArray<string>.Empty 
            });

            var nodes = new CausalNode[10000];
            for (int i = 0; i < 10000; i++)
            {
                nodes[i] = new CausalNode
                {
                    EventId = $"evt-{i}",
                    Prerequisites = ImmutableArray<string>.Empty
                };
            }

            long beforeAllocated = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 10000; i++)
            {
                resolver.Ingest(nodes[i]);
            }

            long afterAllocated = GC.GetAllocatedBytesForCurrentThread();
            long delta = afterAllocated - beforeAllocated;

            // 1MB limit (Dictionary internal nodes allocation is ~90 bytes per entry, so 10k nodes = ~900KB)
            delta.Should().BeLessThan(1_048_576L, $"Alokasi untuk 10k event independent harus di bawah 1MB. Actual: {delta}");
        }

        [Fact]
        public void ArrayPool_AfterAvalanche_ShouldNotLeak()
        {
            var resolver = new TCQRS.Evaluator.TopologicalResolver();
            
            // Ingest 1000 nodes in reverse order to trigger a massive avalanche chain when the root is ingested
            var nodes = new CausalNode[1000];
            for (int i = 1; i < 1000; i++)
            {
                nodes[i] = new CausalNode
                {
                    EventId = $"node-{i}",
                    Prerequisites = ImmutableArray.Create($"node-{i-1}")
                };
            }
            
            nodes[0] = new CausalNode
            {
                EventId = "node-0",
                Prerequisites = ImmutableArray<string>.Empty
            };

            // Reverse ingest
            for (int i = 999; i > 0; i--)
            {
                resolver.Ingest(nodes[i]);
            }

            // Avalanche trigger
            resolver.Ingest(nodes[0]);

            resolver.PendingCount.Should().Be(0);
            
            // Verify Rent and Return are symmetrical
            resolver.PoolRentCount.Should().BeGreaterThan(0);
            resolver.PoolRentCount.Should().Be(resolver.PoolReturnCount, "Setiap peminjaman dari ArrayPool harus dikembalikan untuk mencegah memory leak");
        }

        [Fact]
        public void CausalNode_SpanTraversal_ShouldNotBox()
        {
            int count = 1000;
            using var allocator = new ArenaAllocator<CausalNode>(count);
            var span = allocator.GetSpan();

            for (int i = 0; i < count; i++)
            {
                span[i] = new CausalNode { EventId = $"span-{i}", Prerequisites = ImmutableArray<string>.Empty };
            }

            long beforeAlloc = GC.GetAllocatedBytesForCurrentThread();

            int traverseCount = 0;
            // Iterate using foreach on Span (which is implemented using ref struct enumerator)
            foreach (var node in span)
            {
                if (node.EventId != null)
                {
                    traverseCount++;
                }
            }

            long afterAlloc = GC.GetAllocatedBytesForCurrentThread();
            long delta = afterAlloc - beforeAlloc;

            traverseCount.Should().Be(count);
            delta.Should().Be(0, "Iterasi foreach pada Span<T> struct tidak boleh memicu boxing (alokasi memori heap)");
        }

        [Fact]
        public void CausalNode_Size_ShouldFitInOneCacheLine()
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<CausalNode>();
            size.Should().BeLessThanOrEqualTo(64, $"Struct CausalNode harus muat di dalam 1 cache line (64 byte) agar ramah CPU. Ukuran aktual: {size} bytes");
        }
        [Fact]
        public void Repeated_IngestResolve_ShouldNotTriggerGen0GC()
        {
            var resolver = new TCQRS.Evaluator.TopologicalResolver(1000);
            
            // Warmup JIT
            resolver.Ingest(new CausalNode 
            { 
                EventId = "warmup-gc", 
                Prerequisites = ImmutableArray<string>.Empty 
            });

            GC.Collect(); // Force clean slate
            int beforeGC = GC.CollectionCount(0);

            for (int i = 0; i < 1000; i++)
            {
                resolver.Ingest(new CausalNode
                {
                    EventId = $"evt-gc-{i}",
                    Prerequisites = ImmutableArray<string>.Empty
                });
            }

            int afterGC = GC.CollectionCount(0);

            afterGC.Should().Be(beforeGC, "Memproses 1000 event tidak boleh memicu Garbage Collection Gen 0 sama sekali");
        }
    }
}
