using System;
using System.Collections.Immutable;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class EvaluatorEdgeCaseTests
    {
        [Fact]
        public void Ingest_NullEventId_ShouldThrowArgumentNullException()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            var node = new CausalNode 
            { 
                EventId = null!, // Intentionally null
                Prerequisites = ImmutableArray.Create("some-parent"),
                IngestedAt = DateTime.UtcNow
            };

            // Act & Assert
            // TryAdd internally throws ArgumentNullException if key is null
            Action act = () => resolver.Ingest(node);
            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void Ingest_NullDataOrEmptyPayload_ShouldProcessNormally()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            var node = new CausalNode
            {
                EventId = "evt-no-payload",
                Payload = ReadOnlyMemory<byte>.Empty, // Empty data
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };

            bool wasResolved = false;
            resolver.OnNodeResolved += n => wasResolved = (n.EventId == "evt-no-payload");

            // Act
            resolver.Ingest(node);

            // Assert
            wasResolved.Should().BeTrue();
            resolver.PendingCount.Should().Be(0);
        }

        [Fact]
        public void Ingest_CircularDependency_ShouldNotStackOverflow_ButRemainParked()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            
            // Node A depends on B
            var nodeA = new CausalNode
            {
                EventId = "A",
                Prerequisites = ImmutableArray.Create("B"),
                IngestedAt = DateTime.UtcNow
            };
            
            // Node B depends on A
            var nodeB = new CausalNode
            {
                EventId = "B",
                Prerequisites = ImmutableArray.Create("A"),
                IngestedAt = DateTime.UtcNow
            };

            // Act
            resolver.Ingest(nodeA);
            resolver.Ingest(nodeB);

            // Assert
            // Kedua node tidak akan pernah me-resolve satu sama lain karena kondisi prasyarat melingkar (circular)
            // Ini membuktikan bahwa graf menolak resolusi tak terhingga (stack overflow proof).
            resolver.PendingCount.Should().Be(2);
        }

        [Fact]
        public void Ingest_DuplicateEvent_ShouldBeIdempotent()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            var node = new CausalNode
            {
                EventId = "evt-duplicate",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };

            int resolveCount = 0;
            resolver.OnNodeResolved += _ => resolveCount++;

            // Act
            for (int i = 0; i < 50; i++)
            {
                resolver.Ingest(node);
            }

            // Assert
            resolveCount.Should().Be(1, "Idempotency harus mencegah event yang sama memicu resolusi berulang kali meskipun dikirim 50x");
            resolver.PendingCount.Should().Be(0);
        }

        [Fact]
        public void Ingest_SelfDependency_ShouldNotStackOverflow()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            var node = new CausalNode
            {
                EventId = "evt-narcissist",
                Prerequisites = ImmutableArray.Create("evt-narcissist"), // Bergantung pada dirinya sendiri
                IngestedAt = DateTime.UtcNow
            };

            // Act
            resolver.Ingest(node);

            // Assert
            resolver.PendingCount.Should().Be(1, "Node yang menunggu dirinya sendiri tidak akan pernah ter-resolve dan hanya akan parkir dengan aman");
        }

        [Fact]
        public void Ingest_EmptyStringEventId_ShouldThrowArgumentException()
        {
            // Arrange
            var resolver = new TopologicalResolver();
            var node = new CausalNode 
            { 
                EventId = string.Empty,
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };

            // Act & Assert
            Action act = () => resolver.Ingest(node);
            act.Should().Throw<ArgumentException>().WithMessage("*EventId cannot be empty*");
        }

        [Fact]
        public void Ingest_CircularThreeNode_ShouldRemainParked()
        {
            var resolver = new TopologicalResolver();
            
            var a = new CausalNode { EventId = "A", Prerequisites = ImmutableArray.Create("B") };
            var b = new CausalNode { EventId = "B", Prerequisites = ImmutableArray.Create("C") };
            var c = new CausalNode { EventId = "C", Prerequisites = ImmutableArray.Create("A") };

            resolver.Ingest(a);
            resolver.Ingest(b);
            resolver.Ingest(c);

            resolver.PendingCount.Should().Be(3);
        }

        [Fact]
        public void Ingest_NodeWithMassivePrerequisites_ShouldNotOOM()
        {
            var resolver = new TopologicalResolver();
            
            // Resolve 10,000 independent nodes first
            var reqs = new string[10000];
            for (int i = 0; i < 10000; i++)
            {
                var id = $"pre-{i}";
                reqs[i] = id;
                resolver.Ingest(new CausalNode { EventId = id, Prerequisites = ImmutableArray<string>.Empty });
            }

            // Create a node that depends on all 10,000 nodes
            var massiveNode = new CausalNode
            {
                EventId = "massive",
                Prerequisites = reqs.ToImmutableArray()
            };

            resolver.Ingest(massiveNode);

            resolver.PendingCount.Should().Be(0);
        }

        [Fact]
        public void Ingest_NoPrerequisites_WhileResolverFull_ShouldResolveImmediately()
        {
            var resolver = new TopologicalResolver();
            
            // Fill resolver with 10,000 orphan nodes
            for (int i = 0; i < 10000; i++)
            {
                resolver.Ingest(new CausalNode 
                { 
                    EventId = $"orphan-{i}", 
                    Prerequisites = ImmutableArray.Create("never-comes") 
                });
            }

            int resolvedCount = 0;
            resolver.OnNodeResolved += _ => resolvedCount++;

            // Ingest a node with no prerequisites
            resolver.Ingest(new CausalNode 
            { 
                EventId = "lucky", 
                Prerequisites = ImmutableArray<string>.Empty 
            });

            resolver.PendingCount.Should().Be(10000, "Orphans should remain pending");
            resolvedCount.Should().Be(1, "The lucky node should resolve immediately");
        }
    }
}
