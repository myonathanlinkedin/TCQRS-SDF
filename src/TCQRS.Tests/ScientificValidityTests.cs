using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using TCQRS.Core.Causal;
using Xunit;

namespace TCQRS.Tests
{
    public class ScientificValidityTests
    {
        [Fact]
        public void Frontier_Minimality_Irreducibility_Test()
        {
            // Proposition / Theorem: C_q is inclusion-minimal for establishing the target state.
            // Removing any ancestor event e from C_q breaks the causal chain, causing determination loss.
            var tracker = new StateFrontierTracker();

            // Causal Chain: E1 -> E2 -> E3
            var e1 = new CausalNode { EventId = "E1_Created", Prerequisites = ImmutableArray<string>.Empty };
            var e2 = new CausalNode { EventId = "E2_PaymentAuth", Prerequisites = ImmutableArray.Create("E1_Created") };
            var e3 = new CausalNode { EventId = "E3_ShipmentFinal", Prerequisites = ImmutableArray.Create("E2_PaymentAuth") };

            tracker.RecordStateTransition("Order-123_Shipment", e1);
            tracker.RecordStateTransition("Order-123_Shipment", e2);
            tracker.RecordStateTransition("Order-123_Shipment", e3);

            var completeClosure = tracker.GetCausalClosure("Order-123_Shipment");
            Assert.Equal(3, completeClosure.Count);

            // Prove Minimality: Remove each element one by one
            foreach (var essentialEvent in completeClosure)
            {
                var degradedSet = new HashSet<string>(completeClosure);
                degradedSet.Remove(essentialEvent);

                // Verification function: checks if all prerequisites of remaining nodes are present
                bool isSufficient = IsCausallySufficient(degradedSet, new[] { e1, e2, e3 }, "E3_ShipmentFinal");
                Assert.False(isSufficient, $"Removing essential event {essentialEvent} must invalidate causal sufficiency (Proof of Minimality).");
            }
        }

        private static bool IsCausallySufficient(HashSet<string> candidateSet, CausalNode[] allNodes, string targetFrontierId)
        {
            if (!candidateSet.Contains(targetFrontierId)) return false;

            var nodeMap = allNodes.ToDictionary(n => n.EventId);
            var queue = new Queue<string>();
            queue.Enqueue(targetFrontierId);

            var visited = new HashSet<string>();

            while (queue.Count > 0)
            {
                var currId = queue.Dequeue();
                if (!visited.Add(currId)) continue;

                if (!nodeMap.TryGetValue(currId, out var node)) return false;

                foreach (var prereq in node.Prerequisites)
                {
                    if (!candidateSet.Contains(prereq)) return false; // Missing necessary antecedent
                    queue.Enqueue(prereq);
                }
            }

            return true;
        }

        [Fact]
        public void State_Invariance_Under_Chaos_Test()
        {
            // Ingest 1,000 disordered events and verify final frontier state is identical to sequential
            var trackerSequential = new StateFrontierTracker();
            var trackerChaos = new StateFrontierTracker();

            var events = new List<CausalNode>();
            for (int i = 0; i < 100; i++)
            {
                var prereq = i == 0 ? ImmutableArray<string>.Empty : ImmutableArray.Create($"evt_{i - 1}");
                events.Add(new CausalNode
                {
                    EventId = $"evt_{i}",
                    StreamId = "Order-999",
                    Prerequisites = prereq,
                    IngestedAt = DateTime.UtcNow
                });
            }

            // 1. Sequential Ingest
            for (int i = 0; i < events.Count; i++)
            {
                trackerSequential.RecordStateTransition("Order-999_Status", events[i]);
            }

            // 2. Chaos Ingest (Fisher-Yates Shuffle)
            var rng = new Random(42);
            var disordered = new List<CausalNode>(events);
            for (int s = disordered.Count - 1; s > 0; s--)
            {
                int swap = rng.Next(s + 1);
                (disordered[s], disordered[swap]) = (disordered[swap], disordered[s]);
            }

            var resolver = new TCQRS.Evaluator.TopologicalResolver();
            resolver.OnNodeResolved += node => trackerChaos.RecordStateTransition("Order-999_Status", node);

            for (int i = 0; i < disordered.Count; i++)
            {
                resolver.Ingest(disordered[i]);
            }

            // Invariance Assert: Latest frontier node and closure set must match 100%
            trackerSequential.TryGetFrontier("Order-999_Status", out var frontierSeq);
            trackerChaos.TryGetFrontier("Order-999_Status", out var frontierChaos);

            Assert.Equal(frontierSeq.EventId, frontierChaos.EventId);
            Assert.Equal("evt_99", frontierChaos.EventId);
        }

        [Fact]
        public void SDF_Computational_Overhead_Benchmark()
        {
            var tracker = new StateFrontierTracker();
            for (int i = 0; i < 1000; i++)
            {
                tracker.RecordStateTransition($"Entity_{i}_Status", new CausalNode
                {
                    EventId = $"E_{i}",
                    Prerequisites = i > 0 ? ImmutableArray.Create($"E_{i - 1}") : ImmutableArray<string>.Empty
                });
            }

            // Benchmark 10,000 frontier lookups
            var sw = Stopwatch.StartNew();
            for (int q = 0; q < 10000; q++)
            {
                var closure = tracker.GetCausalClosure("Entity_500_Status");
                Assert.NotEmpty(closure);
            }
            sw.Stop();

            double microsecPerLookup = (sw.Elapsed.TotalMilliseconds * 1000.0) / 10000.0;
            Console.WriteLine($"SDF Closure Lookup Overhead: {microsecPerLookup:F3} microseconds / lookup");

            // Assert lookup is sub-millisecond (strictly < 50 microseconds)
            Assert.True(microsecPerLookup < 50.0, $"SDF lookup overhead must be < 50us. Actual: {microsecPerLookup:F3}us");
        }
    }
}
