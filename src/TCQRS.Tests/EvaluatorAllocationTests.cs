using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class EvaluatorAllocationTests
    {
        [Fact]
        public void TopologicalResolver_IngestAndAvalanche_ShouldProcessCorrectly_WithMinimalAllocation()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            
            // Warmup JIT
            resolver.Ingest(new CausalNode
            {
                EventId = "evt-warmup",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            });
            
            int count = 10_000;
            var nodes = new CausalNode[count];
            
            // Simulate reverse order ingestion so they all park, then a single root triggers a massive avalanche
            for (int i = 1; i < count; i++)
            {
                nodes[i] = new CausalNode
                {
                    EventId = $"evt-{i}",
                    Prerequisites = ImmutableArray.Create($"evt-{i-1}"),
                    IngestedAt = DateTime.UtcNow
                };
            }
            // Root node
            nodes[0] = new CausalNode
            {
                EventId = "evt-0",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };

            // Ingest children first (they will be parked)
            for (int i = count - 1; i > 0; i--)
            {
                resolver.Ingest(nodes[i]);
            }
            
            resolver.PendingCount.Should().Be(count - 1);

            // Act - Ingest root which should trigger a full avalanche
            long beforeAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
            
            resolver.Ingest(nodes[0]);
            
            long afterAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
            long totalAllocated = afterAllocatedBytes - beforeAllocatedBytes;

            // Assert
            resolver.PendingCount.Should().Be(0, "All nodes should be resolved in the avalanche");
            
            // Cek alokasi memori saat avalanche (harusnya O(1) tambahan heap karena ArrayPool dan foreach struct)
            // ConcurrentDictionary.TryRemove dll mungkin menghasilkan sedikit jitter, beri buffer kecil.
            totalAllocated.Should().BeLessThan(5_000_000, $"Avalanche 10K nodes should not allocate massive objects like LINQ ToList did. Actual: {totalAllocated} bytes");
        }

        [Fact]
        public void CausalWatermark_Prune_ShouldRemoveOrphans_WithMinimalAllocation()
        {
            // Arrange
            var watermark = new CausalWatermark(TimeSpan.FromSeconds(5));
            var pending = new ConcurrentDictionary<string, CausalNode>();
            var dlq = new TCQRS.Core.Infrastructure.DeadLetterQueue();
            
            int count = 10_000;
            for (int i = 0; i < count; i++)
            {
                pending.TryAdd($"evt-{i}", new CausalNode
                {
                    EventId = $"evt-{i}",
                    IngestedAt = DateTime.UtcNow.AddSeconds(-10) // All expired
                });
            }

            // Warmup ArrayPool with the exact size to avoid first-rent allocation
            var dummyPending = new ConcurrentDictionary<string, CausalNode>();
            var dummyDlq = new TCQRS.Core.Infrastructure.DeadLetterQueue();
            for (int i = 0; i < count; i++) dummyPending.TryAdd($"dummy-{i}", new CausalNode { EventId = $"dummy-{i}", IngestedAt = DateTime.UtcNow.AddSeconds(-10) });
            watermark.Prune(dummyPending, dummyDlq);

            // Act
            long beforeAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
            
            watermark.Prune(pending, dlq);
            
            long afterAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
            long totalAllocated = afterAllocatedBytes - beforeAllocatedBytes;

            // Assert
            pending.Count.Should().Be(0);
            dlq.Count.Should().Be(count);
            
            // Rent Array dari pool + loop. Jika ArrayPool alloc baru, butuh ~780KB.
            totalAllocated.Should().BeLessThan(1_000_000, $"Prune 10K nodes should be zero-allocation or bounded by ArrayPool. Actual: {totalAllocated} bytes");
        }
    }
}
