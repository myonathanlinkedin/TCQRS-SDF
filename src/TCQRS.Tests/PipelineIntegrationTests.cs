using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Core.Infrastructure;
using TCQRS.Evaluator;
using TCQRS.Materializer;
using Xunit;

namespace TCQRS.Tests
{
    public class PipelineIntegrationTests
    {
        private class MockMaterializer : IEventMaterializer
        {
            public ConcurrentBag<string> ProcessedEvents { get; } = new();
            
            public bool CanHandle(string streamId) => streamId == "test-stream";

            public void Apply(CausalNode node)
            {
                ProcessedEvents.Add(node.EventId);
            }
        }

        [Fact]
        public void Pipeline_HappyPath_E2E_SingleEvent()
        {
            var resolver = new TopologicalResolver();
            var dispatcher = new MaterializerDispatcher();
            var materializer = new MockMaterializer();
            dispatcher.Register(materializer);
            
            resolver.OnNodeResolved += node => dispatcher.Dispatch(node);

            resolver.Ingest(new CausalNode 
            { 
                EventId = "evt-1", 
                StreamId = "test-stream",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            });

            materializer.ProcessedEvents.Should().ContainSingle("evt-1");
        }

        [Fact]
        public void Pipeline_OutOfOrder_MaterializerShouldWait()
        {
            var resolver = new TopologicalResolver();
            var dispatcher = new MaterializerDispatcher();
            var materializer = new MockMaterializer();
            dispatcher.Register(materializer);
            resolver.OnNodeResolved += node => dispatcher.Dispatch(node);

            var parent = new CausalNode { EventId = "parent", StreamId = "test-stream", Prerequisites = ImmutableArray<string>.Empty, IngestedAt = DateTime.UtcNow };
            var child = new CausalNode { EventId = "child", StreamId = "test-stream", Prerequisites = ImmutableArray.Create("parent"), IngestedAt = DateTime.UtcNow };

            resolver.Ingest(child);
            materializer.ProcessedEvents.Should().BeEmpty(); // Should wait

            resolver.Ingest(parent);
            materializer.ProcessedEvents.Should().BeEquivalentTo(new[] { "parent", "child" });
        }

        [Fact]
        public void Pipeline_OrphanNode_ShouldGotoDLQ_NotMaterializer()
        {
            var resolver = new TopologicalResolver();
            var dispatcher = new MaterializerDispatcher();
            var materializer = new MockMaterializer();
            var dlq = new DeadLetterQueue();
            var watermark = new CausalWatermark(TimeSpan.FromSeconds(1));
            
            dispatcher.Register(materializer);
            resolver.OnNodeResolved += node => dispatcher.Dispatch(node);

            var orphan = new CausalNode 
            { 
                EventId = "orphan", 
                StreamId = "test-stream",
                Prerequisites = ImmutableArray.Create("missing"),
                IngestedAt = DateTime.UtcNow.Subtract(TimeSpan.FromSeconds(10))
            };

            resolver.Ingest(orphan);
            watermark.Prune(resolver.PendingNodes, dlq);

            dlq.Count.Should().Be(1);
            materializer.ProcessedEvents.Should().BeEmpty();
        }

        [Fact]
        public void Pipeline_ChaosInput_1000Events_OutputShouldBeClean()
        {
            var resolver = new TopologicalResolver();
            var dispatcher = new MaterializerDispatcher();
            var materializer = new MockMaterializer();
            var dlq = new DeadLetterQueue();
            var watermark = new CausalWatermark(TimeSpan.FromSeconds(1));
            
            dispatcher.Register(materializer);
            resolver.OnNodeResolved += node => dispatcher.Dispatch(node);

            var nodes = new List<CausalNode>();
            
            // 700 Valid
            for (int i = 0; i < 700; i++)
            {
                nodes.Add(new CausalNode 
                { 
                    EventId = $"v_{i}", 
                    StreamId = "test-stream",
                    Prerequisites = i > 0 ? ImmutableArray.Create($"v_{i-1}") : ImmutableArray<string>.Empty,
                    IngestedAt = DateTime.UtcNow 
                });
            }

            // 200 Duplicate (from valid)
            for (int i = 0; i < 200; i++)
            {
                nodes.Add(new CausalNode 
                { 
                    EventId = $"v_{i}", 
                    StreamId = "test-stream",
                    Prerequisites = i > 0 ? ImmutableArray.Create($"v_{i-1}") : ImmutableArray<string>.Empty,
                    IngestedAt = DateTime.UtcNow 
                });
            }

            // 100 Orphan
            for (int i = 0; i < 100; i++)
            {
                nodes.Add(new CausalNode 
                { 
                    EventId = $"o_{i}", 
                    StreamId = "test-stream",
                    Prerequisites = ImmutableArray.Create("missing_forever"),
                    IngestedAt = DateTime.UtcNow.Subtract(TimeSpan.FromSeconds(10))
                });
            }

            var rnd = new Random(42);
            var shuffled = nodes.OrderBy(x => rnd.Next()).ToList();

            foreach (var n in shuffled)
            {
                resolver.Ingest(n);
            }

            watermark.Prune(resolver.PendingNodes, dlq);

            dlq.Count.Should().Be(100);
            materializer.ProcessedEvents.Count.Should().Be(700);
            materializer.ProcessedEvents.Distinct().Count().Should().Be(700);
        }

        [Fact]
        public async Task Pipeline_10Threads_NoDuplicateDispatch()
        {
            var resolver = new TopologicalResolver();
            var dispatcher = new MaterializerDispatcher();
            var materializer = new MockMaterializer();
            
            dispatcher.Register(materializer);
            resolver.OnNodeResolved += node => dispatcher.Dispatch(node);

            int totalEvents = 1000;
            var tasks = new Task[10];
            int chunkSize = totalEvents / 10;
            
            // First we need to make them independent so they don't deadlock pending on each other,
            // or we make sure root is ingested.
            for (int t = 0; t < 10; t++)
            {
                int tid = t;
                tasks[t] = Task.Run(() => 
                {
                    for (int i = 0; i < chunkSize; i++)
                    {
                        var eventId = tid * chunkSize + i;
                        resolver.Ingest(new CausalNode 
                        { 
                            EventId = $"evt_{eventId}", 
                            StreamId = "test-stream",
                            Prerequisites = ImmutableArray<string>.Empty,
                            IngestedAt = DateTime.UtcNow 
                        });
                    }
                });
            }
            
            await Task.WhenAll(tasks);
            
            materializer.ProcessedEvents.Count.Should().Be(1000);
            materializer.ProcessedEvents.Distinct().Count().Should().Be(1000);
        }
    }
}
