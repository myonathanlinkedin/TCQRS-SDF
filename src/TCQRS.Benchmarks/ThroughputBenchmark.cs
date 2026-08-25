using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;

namespace TCQRS.Benchmarks
{
    [MemoryDiagnoser]
    [ShortRunJob]
    public class ThroughputBenchmark
    {
        private List<CausalNode> _nodes100k = new();

        [GlobalSetup]
        public void Setup()
        {
            _nodes100k = new List<CausalNode>(100_000);
            for (int i = 0; i < 100_000; i++)
            {
                var prereqs = i > 0 ? ImmutableArray.Create($"evt_{i - 1}") : ImmutableArray<string>.Empty;
                _nodes100k.Add(new CausalNode
                {
                    EventId = $"evt_{i}",
                    StreamId = "perf_stream",
                    Prerequisites = prereqs,
                    IngestedAt = DateTime.UtcNow
                });
            }
        }

        [Benchmark]
        public void Throughput_100k_SingleThread()
        {
            var resolver = new TopologicalResolver();
            foreach (var node in _nodes100k)
            {
                resolver.Ingest(node);
            }
        }

        [Benchmark]
        public void Latency_SingleThread()
        {
            var resolver = new TopologicalResolver();
            // Ingest just a subset to measure typical latency per event
            for (int i = 0; i < 1000; i++)
            {
                resolver.Ingest(_nodes100k[i]);
            }
        }

        [Benchmark]
        public async Task Latency_10Threads()
        {
            var resolver = new TopologicalResolver();
            var tasks = new List<Task>();
            
            // Partition data into 10 chunks of 1000
            for (int t = 0; t < 10; t++)
            {
                int threadIndex = t;
                tasks.Add(Task.Run(() =>
                {
                    for (int i = 0; i < 1000; i++)
                    {
                        var idx = threadIndex * 1000 + i;
                        resolver.Ingest(_nodes100k[idx]);
                    }
                }));
            }
            await Task.WhenAll(tasks);
        }
    }
}
