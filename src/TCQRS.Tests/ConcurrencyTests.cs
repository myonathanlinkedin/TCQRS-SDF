using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Core.Infrastructure;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class ConcurrencyTests
    {
        [Fact]
        public async Task ParallelIngest_10Threads_ShouldNotThrowOrCorrupt()
        {
            var resolver = new TopologicalResolver();
            int totalNodes = 1000;
            int threadCount = 10;
            int nodesPerThread = totalNodes / threadCount;

            int resolvedCount = 0;
            resolver.OnNodeResolved += _ => Interlocked.Increment(ref resolvedCount);

            var tasks = new Task[threadCount];
            for (int t = 0; t < threadCount; t++)
            {
                int threadIndex = t;
                tasks[t] = Task.Run(() =>
                {
                    for (int i = 0; i < nodesPerThread; i++)
                    {
                        var node = new CausalNode
                        {
                            EventId = $"evt-{threadIndex}-{i}",
                            Prerequisites = ImmutableArray<string>.Empty,
                            IngestedAt = DateTime.UtcNow
                        };
                        resolver.Ingest(node);
                    }
                });
            }

            await Task.WhenAll(tasks);

            resolvedCount.Should().Be(totalNodes);
            resolver.PendingCount.Should().Be(0);
        }

        [Fact]
        public async Task PendingCount_ReadFromMultipleThreads_ShouldNeverBeNegative()
        {
            var resolver = new TopologicalResolver();
            bool isIngesting = true;

            var ingestTask = Task.Run(() =>
            {
                for (int i = 0; i < 5000; i++)
                {
                    resolver.Ingest(new CausalNode
                    {
                        EventId = $"orphan-{i}",
                        Prerequisites = ImmutableArray.Create("never-comes"),
                        IngestedAt = DateTime.UtcNow
                    });
                }
                isIngesting = false;
            });

            var readTasks = new Task[5];
            for (int t = 0; t < 5; t++)
            {
                readTasks[t] = Task.Run(() =>
                {
                    while (isIngesting)
                    {
                        int count = resolver.PendingCount;
                        count.Should().BeGreaterThanOrEqualTo(0);
                    }
                });
            }

            await Task.WhenAll(readTasks.Concat(new[] { ingestTask }));
            resolver.PendingCount.Should().Be(5000);
        }

        [Fact]
        public async Task OnNodeResolved_ParallelIngest_ShouldFireExactlyOncePerEvent()
        {
            var resolver = new TopologicalResolver();
            var callbackCounter = new ConcurrentDictionary<string, int>();

            resolver.OnNodeResolved += node =>
            {
                callbackCounter.AddOrUpdate(node.EventId, 1, (_, count) => count + 1);
            };

            int totalNodes = 500;
            int threadCount = 10;
            var tasks = new Task[threadCount];

            for (int t = 0; t < threadCount; t++)
            {
                int threadIndex = t;
                tasks[t] = Task.Run(() =>
                {
                    for (int i = 0; i < totalNodes / threadCount; i++)
                    {
                        resolver.Ingest(new CausalNode
                        {
                            EventId = $"evt-{threadIndex}-{i}",
                            Prerequisites = ImmutableArray<string>.Empty,
                            IngestedAt = DateTime.UtcNow
                        });
                    }
                });
            }

            await Task.WhenAll(tasks);

            callbackCounter.Count.Should().Be(totalNodes);
            foreach (var kvp in callbackCounter)
            {
                kvp.Value.Should().Be(1, $"Event {kvp.Key} should only be fired exactly once");
            }
        }

        [Fact]
        public async Task PruneAndIngest_Concurrent_ShouldNotCorruptDictionary()
        {
            var resolver = new TopologicalResolver();
            var watermark = new CausalWatermark(TimeSpan.FromMilliseconds(5));
            var dlq = new DeadLetterQueue();
            
            bool isRunning = true;

            var ingestTask = Task.Run(async () =>
            {
                int i = 0;
                while (isRunning)
                {
                    resolver.Ingest(new CausalNode
                    {
                        EventId = $"orphan-{i++}",
                        Prerequisites = ImmutableArray.Create("never"),
                        IngestedAt = DateTime.UtcNow.Subtract(TimeSpan.FromDays(1)) // Instantly expire
                    });
                    await Task.Delay(1);
                }
            });

            var pruneTask = Task.Run(async () =>
            {
                while (isRunning)
                {
                    watermark.Prune(resolver.PendingNodes, dlq);
                    await Task.Delay(5);
                }
            });

            await Task.Delay(2000);
            isRunning = false;
            await Task.WhenAll(ingestTask, pruneTask);
        }
    }
}
