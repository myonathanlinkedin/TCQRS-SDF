using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class DagResolutionTests
    {
        [Fact]
        public void Ingest_LinearChain_ShouldResolveInOrder()
        {
            var resolver = new TopologicalResolver();
            var nodes = new List<CausalNode>();
            
            // Generate A -> B -> C -> ... -> Z (26 nodes)
            // Note: node i depends on node i-1
            for (int i = 0; i < 26; i++)
            {
                var prereq = i == 0 ? ImmutableArray<string>.Empty : ImmutableArray.Create($"node-{i - 1}");
                nodes.Add(new CausalNode
                {
                    EventId = $"node-{i}",
                    Prerequisites = prereq
                });
            }

            var resolvedOrder = new List<string>();
            resolver.OnNodeResolved += n => resolvedOrder.Add(n.EventId);

            // Ingest terbalik (Z to B). Semua harus parkir.
            for (int i = 25; i > 0; i--)
            {
                resolver.Ingest(nodes[i]);
            }
            resolver.PendingCount.Should().Be(25);
            resolvedOrder.Should().BeEmpty();

            // Ingest A. Harus trigger avalanche berurutan sampai Z.
            resolver.Ingest(nodes[0]);

            resolver.PendingCount.Should().Be(0);
            resolvedOrder.Count.Should().Be(26);
            for (int i = 0; i < 26; i++)
            {
                resolvedOrder[i].Should().Be($"node-{i}");
            }
        }

        [Fact]
        public void Ingest_DiamondDependency_ShouldWaitForBothParents()
        {
            var resolver = new TopologicalResolver();
            var a = new CausalNode { EventId = "A", Prerequisites = ImmutableArray<string>.Empty };
            var b = new CausalNode { EventId = "B", Prerequisites = ImmutableArray.Create("A") };
            var c = new CausalNode { EventId = "C", Prerequisites = ImmutableArray.Create("A") };
            var d = new CausalNode { EventId = "D", Prerequisites = ImmutableArray.Create("B", "C") };

            var resolved = new List<string>();
            resolver.OnNodeResolved += n => resolved.Add(n.EventId);

            resolver.Ingest(d);
            resolver.Ingest(b);
            resolver.Ingest(c);

            resolver.PendingCount.Should().Be(3);
            resolved.Should().BeEmpty();

            resolver.Ingest(a);

            resolver.PendingCount.Should().Be(0);
            resolved.Should().ContainInOrder("A", "B", "D"); // C could be before or after B, but both before D
            resolved.Should().ContainInOrder("A", "C", "D");
            resolved.Count.Should().Be(4);
        }

        [Fact]
        public void Ingest_FanOut_1000Children_ShouldAvalancheOnParent()
        {
            var resolver = new TopologicalResolver();
            int childrenCount = 1000;

            int resolvedCount = 0;
            resolver.OnNodeResolved += _ => resolvedCount++;

            for (int i = 0; i < childrenCount; i++)
            {
                resolver.Ingest(new CausalNode
                {
                    EventId = $"child-{i}",
                    Prerequisites = ImmutableArray.Create("parent")
                });
            }

            resolver.PendingCount.Should().Be(childrenCount);
            resolvedCount.Should().Be(0);

            resolver.Ingest(new CausalNode
            {
                EventId = "parent",
                Prerequisites = ImmutableArray<string>.Empty
            });

            resolver.PendingCount.Should().Be(0);
            resolvedCount.Should().Be(childrenCount + 1);
        }

        [Fact]
        public void Ingest_ChildBeforeParent_ShouldParkThenResolve()
        {
            var resolver = new TopologicalResolver();
            
            var child = new CausalNode { EventId = "child", Prerequisites = ImmutableArray.Create("parent") };
            var parent = new CausalNode { EventId = "parent", Prerequisites = ImmutableArray<string>.Empty };

            resolver.Ingest(child);
            resolver.PendingCount.Should().Be(1);

            resolver.Ingest(parent);
            resolver.PendingCount.Should().Be(0);
        }

        [Fact]
        public void OnNodeResolved_ShouldOnlyFireAfterAllPrerequisitesMet()
        {
            var resolver = new TopologicalResolver();
            var c = new CausalNode { EventId = "C", Prerequisites = ImmutableArray.Create("A", "B") };
            
            bool isCFired = false;
            resolver.OnNodeResolved += n => 
            {
                if (n.EventId == "C") isCFired = true;
            };

            resolver.Ingest(c);
            isCFired.Should().BeFalse();

            resolver.Ingest(new CausalNode { EventId = "A", Prerequisites = ImmutableArray<string>.Empty });
            isCFired.Should().BeFalse("B belum masuk");

            resolver.Ingest(new CausalNode { EventId = "B", Prerequisites = ImmutableArray<string>.Empty });
            isCFired.Should().BeTrue("A dan B sudah terpenuhi");
        }
    }
}
