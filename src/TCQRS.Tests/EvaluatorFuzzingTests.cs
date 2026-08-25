using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class EvaluatorFuzzingTests
    {
        [Fact]
        public void Fuzzing_RandomIngestion_ShouldMatchSequentialState()
        {
            // Arrange: Generate 10,000 valid DAG nodes
            int totalNodes = 10000;
            var random = new Random(42); // Fixed seed for reproducibility
            var nodes = new List<CausalNode>(totalNodes);

            for (int i = 0; i < totalNodes; i++)
            {
                var prerequisites = new List<string>();
                // Node 'i' can only depend on nodes '0' to 'i-1'
                if (i > 0)
                {
                    int numDependencies = random.Next(0, 4); // 0 to 3 dependencies
                    for (int d = 0; d < numDependencies; d++)
                    {
                        int depIndex = random.Next(0, i);
                        prerequisites.Add($"node_{depIndex}");
                    }
                }

                nodes.Add(new CausalNode
                {
                    EventId = $"node_{i}",
                    StreamId = "fuzz_stream",
                    Prerequisites = prerequisites.Distinct().ToImmutableArray(),
                    IngestedAt = DateTime.UtcNow
                });
            }

            var sequentialResolver = new TopologicalResolver();
            var chaosResolver = new TopologicalResolver();

            // Act 1: Ground Truth (Sequential Execution)
            int sequentialResolvedCount = 0;
            sequentialResolver.OnNodeResolved += _ => sequentialResolvedCount++;
            foreach (var node in nodes)
            {
                sequentialResolver.Ingest(node);
            }

            // Act 2: Chaos Injection (Fisher-Yates style shuffle via OrderBy)
            int chaosResolvedCount = 0;
            chaosResolver.OnNodeResolved += _ => chaosResolvedCount++;
            
            var shuffledNodes = nodes.OrderBy(x => random.Next()).ToList();
            foreach (var node in shuffledNodes)
            {
                chaosResolver.Ingest(node);
            }

            // Assert
            sequentialResolver.PendingCount.Should().Be(0);
            sequentialResolvedCount.Should().Be(totalNodes);

            // The Chaos Resolver must eventually resolve everything and have 0 orphans
            chaosResolver.PendingCount.Should().Be(0, "chaos ingestion should eventually resolve all dependencies once all nodes arrive");
            chaosResolvedCount.Should().Be(totalNodes, "all nodes should be resolved identically to sequential execution");
        }

        [Fact]
        [Trait("Category", "LongRunning")]
        public void Fuzzing_100k_ShouldNotOOMOrTimeout()
        {
            int totalNodes = 100_000;
            var random = new Random(99);
            var nodes = new List<CausalNode>(totalNodes);

            for (int i = 0; i < totalNodes; i++)
            {
                var prerequisites = new List<string>();
                if (i > 0)
                {
                    int numDependencies = random.Next(0, 3);
                    for (int d = 0; d < numDependencies; d++)
                    {
                        prerequisites.Add($"node_{random.Next(0, i)}");
                    }
                }

                nodes.Add(new CausalNode
                {
                    EventId = $"node_{i}",
                    StreamId = "fuzz_stream_100k",
                    Prerequisites = prerequisites.Distinct().ToImmutableArray(),
                    IngestedAt = DateTime.UtcNow
                });
            }

            var chaosResolver = new TopologicalResolver(100_000);
            int chaosResolvedCount = 0;
            chaosResolver.OnNodeResolved += _ => chaosResolvedCount++;

            var shuffledNodes = nodes.OrderBy(x => random.Next()).ToList();
            
            foreach (var node in shuffledNodes)
            {
                chaosResolver.Ingest(node);
            }

            chaosResolver.PendingCount.Should().Be(0);
            chaosResolvedCount.Should().Be(totalNodes);
        }
    }
}
