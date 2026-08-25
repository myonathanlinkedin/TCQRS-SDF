using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;

namespace TCQRS.Benchmarks
{
    [MemoryDiagnoser]
    [ShortRunJob]
    public class BaselineComparisonBenchmark
    {
        private List<CausalNode> _nodes10k = new();
        private List<CausalNode> _nodes100k = new();

        [GlobalSetup]
        public void Setup()
        {
            _nodes10k = GenerateNodes(10_000);
            _nodes100k = GenerateNodes(100_000);
            
            // Warmup
            var pool = System.Buffers.ArrayPool<CausalNode>.Shared;
            var dummy = pool.Rent(100_000);
            pool.Return(dummy);
        }

        private List<CausalNode> GenerateNodes(int count)
        {
            var list = new List<CausalNode>(count);
            for (int i = 0; i < count; i++)
            {
                var prereqs = i > 0 ? ImmutableArray.Create($"evt_{i - 1}") : ImmutableArray<string>.Empty;
                list.Add(new CausalNode
                {
                    EventId = $"evt_{i}",
                    StreamId = "stream_1",
                    Prerequisites = prereqs,
                    IngestedAt = DateTime.UtcNow.AddMilliseconds(i)
                });
            }
            // Shuffle to simulate out-of-order ingestion
            var rnd = new Random(42);
            return list.OrderBy(x => rnd.Next()).ToList();
        }

        [Benchmark(Baseline = true)]
        public void TraditionalCQRS_Ingest10k()
        {
            var list = new List<CausalNode>(10_000);
            foreach (var node in _nodes10k)
            {
                list.Add(node);
            }
            // Traditional CQRS usually relies on ordering by timestamp
            list.Sort((a, b) => a.IngestedAt.CompareTo(b.IngestedAt));
        }

        [Benchmark]
        public void TCQRS_Ingest10k()
        {
            var resolver = new TopologicalResolver();
            foreach (var node in _nodes10k)
            {
                resolver.Ingest(node);
            }
        }

        [Benchmark]
        public void TraditionalCQRS_Ingest100k()
        {
            var list = new List<CausalNode>(100_000);
            foreach (var node in _nodes100k)
            {
                list.Add(node);
            }
            list.Sort((a, b) => a.IngestedAt.CompareTo(b.IngestedAt));
        }

        [Benchmark]
        public void TCQRS_Ingest100k()
        {
            var resolver = new TopologicalResolver();
            foreach (var node in _nodes100k)
            {
                resolver.Ingest(node);
            }
        }
    }
}
