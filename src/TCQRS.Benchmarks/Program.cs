using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;

namespace TCQRS.Benchmarks
{
    public class Program
    {
        static List<CausalNode> GenerateSequential(int count)
        {
            var list = new List<CausalNode>(count);
            for (int i = 0; i < count; i++)
            {
                var prereqs = i > 0
                    ? ImmutableArray.Create($"node_{i - 1}")
                    : ImmutableArray<string>.Empty;
                list.Add(new CausalNode
                {
                    EventId       = $"node_{i}",
                    StreamId      = "bench_stream",
                    Prerequisites = prereqs,
                    IngestedAt    = DateTime.UtcNow
                });
            }
            return list;
        }

        static List<CausalNode> GenerateChaos(int count)
        {
            var nodes = GenerateSequential(count);
            var rnd = new Random(42);
            for (int i = nodes.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                (nodes[i], nodes[j]) = (nodes[j], nodes[i]);
            }
            return nodes;
        }

        static (double MeanMs, int Gen0, long AllocatedBytes) Measure(
            Action<List<CausalNode>> action, List<CausalNode> nodes, int iterations = 5)
        {
            // Warm-up run
            action(nodes);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();

            long totalMs    = 0;
            int  totalGen0  = 0;
            long totalAlloc = 0;

            for (int iter = 0; iter < iterations; iter++)
            {
                GC.Collect(0, GCCollectionMode.Forced, true, true);
                int  gen0Before   = GC.CollectionCount(0);
                long allocBefore  = GC.GetTotalAllocatedBytes(precise: true);
                var  sw           = Stopwatch.StartNew();

                action(nodes);

                sw.Stop();
                int  gen0After  = GC.CollectionCount(0);
                long allocAfter = GC.GetTotalAllocatedBytes(precise: true);

                totalMs    += sw.ElapsedMilliseconds;
                totalGen0  += gen0After  - gen0Before;
                totalAlloc += allocAfter - allocBefore;
            }

            return (totalMs    / (double)iterations,
                    totalGen0  / iterations,
                    totalAlloc / iterations);
        }

        public static void Main(string[] args)
        {
            int[] sizes = { 1_000, 10_000 };

            Console.WriteLine("==========================================================");
            Console.WriteLine($"T-CQRS Memory & Latency Benchmark — .NET {Environment.Version}");
            Console.WriteLine($"OS      : {Environment.OSVersion}");
            Console.WriteLine($"CPU     : {Environment.ProcessorCount} logical cores");
            Console.WriteLine("==========================================================");
            Console.WriteLine();
            Console.WriteLine($"{"Method",-40} {"N",8} {"Mean(ms)",12} {"Gen0",6} {"Alloc(B)",14}");
            Console.WriteLine(new string('-', 86));

            foreach (int n in sizes)
            {
                var seqNodes   = GenerateSequential(n);
                var chaosNodes = GenerateChaos(n);

                // Baseline: Traditional CQRS (List.Add + Sort by timestamp)
                var (tradMs, tradG0, tradAlloc) = Measure(nodes =>
                {
                    var tmp = new List<CausalNode>(nodes.Count);
                    foreach (var node in nodes) tmp.Add(node);
                    tmp.Sort((a, b) => a.IngestedAt.CompareTo(b.IngestedAt));
                }, chaosNodes);
                Console.WriteLine($"{"TraditionalCQRS_Sort",-40} {n,8} {tradMs,12:F2} {tradG0,6} {tradAlloc,14:N0}");

                // T-CQRS Sequential (best case)
                var (seqMs, seqG0, seqAlloc) = Measure(nodes =>
                {
                    var resolver = new TopologicalResolver();
                    foreach (var node in nodes) resolver.Ingest(node);
                }, seqNodes);
                Console.WriteLine($"{"TCQRS_Sequential",-40} {n,8} {seqMs,12:F2} {seqG0,6} {seqAlloc,14:N0}");

                // T-CQRS Chaos (out-of-order)
                var (chaosMs, chaosG0, chaosAlloc) = Measure(nodes =>
                {
                    var resolver = new TopologicalResolver();
                    foreach (var node in nodes) resolver.Ingest(node);
                }, chaosNodes);
                Console.WriteLine($"{"TCQRS_Chaos",-40} {n,8} {chaosMs,12:F2} {chaosG0,6} {chaosAlloc,14:N0}");
                Console.WriteLine();
            }

            Console.WriteLine("==========================================================");
            Console.WriteLine("Benchmark complete. Data is factual — no mocking.");
            Console.WriteLine("==========================================================");
        }
    }
}
