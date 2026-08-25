using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using EGPO.Core;
using EGPO.Core.Models;
using TCQRS.Core.Causal;
using Xunit;

namespace EGPO.Tests
{
    public class FrontierFilterTests
    {
        [Fact]
        public void FilterByFrontierClosure_WithDistractorAndStaleEvents_ShouldIsolateCausalClosure()
        {
            // Arrange
            var tracker = new StateFrontierTracker();

            // Set up causal chain: E1 (OrderCreated) -> E2 (PaymentAuthorized)
            tracker.RecordStateTransition("Order-100_PaymentStatus", new CausalNode
            {
                EventId = "E1_OrderCreated",
                Prerequisites = ImmutableArray<string>.Empty
            });
            tracker.RecordStateTransition("Order-100_PaymentStatus", new CausalNode
            {
                EventId = "E2_PaymentAuthorized",
                Prerequisites = ImmutableArray.Create("E1_OrderCreated")
            });

            var filter = new StateFrontierFilter(tracker);

            var candidates = new List<NodeData>
            {
                new NodeData { NodeId = "E1_OrderCreated", Text = "Order 100 created", AdjustedScore = 0.8 },
                new NodeData { NodeId = "E2_PaymentAuthorized", Text = "Order 100 payment authorized", AdjustedScore = 0.95 },
                new NodeData { NodeId = "E_Distractor_Weather", Text = "Sunny day in Jakarta", AdjustedScore = 0.92 },
                new NodeData { NodeId = "E_OtherOrder_Paid", Text = "Order 999 paid", AdjustedScore = 0.89 }
            };

            var predicate = new QueryStatePredicate(
                queryId: "Q1",
                primaryEntityId: "Order-100",
                targetVariables: ImmutableArray.Create(new StateVariable("Order-100", "PaymentStatus", "Authorized"))
            );

            // Act
            var filtered = filter.FilterByFrontierClosure(candidates, predicate);

            // Assert
            Assert.Equal(2, filtered.Count);
            Assert.Contains(filtered, n => n.NodeId == "E1_OrderCreated");
            Assert.Contains(filtered, n => n.NodeId == "E2_PaymentAuthorized");
            Assert.DoesNotContain(filtered, n => n.NodeId == "E_Distractor_Weather");
            Assert.DoesNotContain(filtered, n => n.NodeId == "E_OtherOrder_Paid");
        }

        [Fact]
        public void FilterByFrontierClosure_EmptyPredicate_ShouldFallbackToAllCandidates()
        {
            // Arrange
            var tracker = new StateFrontierTracker();
            var filter = new StateFrontierFilter(tracker);

            var candidates = new List<NodeData>
            {
                new NodeData { NodeId = "Doc1", Text = "Sample 1" },
                new NodeData { NodeId = "Doc2", Text = "Sample 2" }
            };

            var emptyPredicate = new QueryStatePredicate("Q_Empty", "Unknown", ImmutableArray<StateVariable>.Empty);

            // Act
            var filtered = filter.FilterByFrontierClosure(candidates, emptyPredicate);

            // Assert
            Assert.Equal(2, filtered.Count);
        }
    }
}
