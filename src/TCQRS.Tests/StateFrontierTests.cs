using System;
using System.Collections.Immutable;
using System.Text;
using TCQRS.Core.Causal;
using TCQRS.Core.State;
using Xunit;

namespace TCQRS.Tests
{
    public class StateFrontierTests
    {
        [Fact]
        public void FrontierClosure_ShouldRejectEventsOutsideCausalLineage_WithZeroRecallLoss()
        {
            // Arrange
            var tracker = new StateFrontierTracker();

            // E1: OrderCreated
            var e1 = new CausalNode
            {
                EventId = "E1_OrderCreated",
                StreamId = "Order-123",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };
            tracker.RecordStateTransition("Order-123_Status", e1);

            // E2: PaymentAuthorized (depends on E1)
            var e2 = new CausalNode
            {
                EventId = "E2_PaymentAuthorized",
                StreamId = "Order-123",
                Prerequisites = ImmutableArray.Create("E1_OrderCreated"),
                IngestedAt = DateTime.UtcNow
            };
            tracker.RecordStateTransition("Order-123_PaymentStatus", e2);

            // E3: Unrelated distractor event from customer profile or another order
            var e3_distractor = new CausalNode
            {
                EventId = "E3_CustomerUpdatedProfile",
                StreamId = "Customer-999",
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };
            tracker.RecordStateTransition("Customer-999_Profile", e3_distractor);

            // Act
            var paymentClosure = tracker.GetCausalClosure("Order-123_PaymentStatus");

            // Assert
            // PaymentStatus frontier is E2, with ancestor E1
            Assert.Equal(2, paymentClosure.Count);
            Assert.Contains("E1_OrderCreated", paymentClosure);
            Assert.Contains("E2_PaymentAuthorized", paymentClosure);
            
            // Distractor event MUST be strictly rejected (100% precision on causal lineage)
            Assert.DoesNotContain("E3_CustomerUpdatedProfile", paymentClosure);
        }

        [Fact]
        public void StateFrontierTracker_SupersededState_ShouldUpdateFrontierAndPreserveAncestry()
        {
            // Arrange: Payment lifecycle E1 (Auth) -> E2 (Failed) -> E3 (Retried) -> E4 (Auth)
            var tracker = new StateFrontierTracker();

            var e1 = new CausalNode { EventId = "E1_Auth", Prerequisites = ImmutableArray<string>.Empty };
            tracker.RecordStateTransition("Order-123_Payment", e1);

            var e2 = new CausalNode { EventId = "E2_Failed", Prerequisites = ImmutableArray.Create("E1_Auth") };
            tracker.RecordStateTransition("Order-123_Payment", e2);

            var e3 = new CausalNode { EventId = "E3_Retried", Prerequisites = ImmutableArray.Create("E2_Failed") };
            tracker.RecordStateTransition("Order-123_Payment", e3);

            var e4 = new CausalNode { EventId = "E4_AuthFinal", Prerequisites = ImmutableArray.Create("E3_Retried") };
            tracker.RecordStateTransition("Order-123_Payment", e4);

            // Act
            var closure = tracker.GetCausalClosure("Order-123_Payment");
            bool hasFrontier = tracker.TryGetFrontier("Order-123_Payment", out var frontier);

            // Assert
            Assert.True(hasFrontier);
            Assert.Equal("E4_AuthFinal", frontier.EventId);
            Assert.Equal(4, closure.Count);
            Assert.Contains("E1_Auth", closure);
            Assert.Contains("E2_Failed", closure);
            Assert.Contains("E3_Retried", closure);
            Assert.Contains("E4_AuthFinal", closure);
        }

        [Fact]
        public void StateComparator_EvaluateSCS_IdenticalPayload_ShouldYieldZeroSCS()
        {
            // Arrange: Identical payment status update (idempotent event)
            var payload = Encoding.UTF8.GetBytes("{\"paymentStatus\":\"Authorized\",\"amount\":150.00}");
            var variable = new StateVariable("Order-123", "paymentStatus", "Authorized");

            // Act: Previous materialized state is already "Authorized"
            int scs = StateComparator.EvaluateSCS(payload, variable, "Authorized");

            // Assert: SCS = 0 (No state change)
            Assert.Equal(0, scs);
        }

        [Fact]
        public void StateComparator_EvaluateSCS_ModifiedPayload_ShouldYieldSCSOne()
        {
            // Arrange: State transition from "Pending" to "Authorized"
            var payload = Encoding.UTF8.GetBytes("{\"paymentStatus\":\"Authorized\",\"amount\":150.00}");
            var variable = new StateVariable("Order-123", "paymentStatus", "Authorized");

            // Act: Previous materialized state was "Pending"
            int scs = StateComparator.EvaluateSCS(payload, variable, "Pending");

            // Assert: SCS = 1 (State-Changing Transition)
            Assert.Equal(1, scs);
        }

        [Fact]
        public void CompositeClosure_MultipleStateVariables_ShouldUnionAllAncestors()
        {
            // Arrange: Query asking for both PaymentStatus and ShippingStatus
            var tracker = new StateFrontierTracker();

            var ePayment = new CausalNode { EventId = "E_Pay", Prerequisites = ImmutableArray<string>.Empty };
            tracker.RecordStateTransition("Order-123_PaymentStatus", ePayment);

            var eShip = new CausalNode { EventId = "E_Ship", Prerequisites = ImmutableArray.Create("E_Pay") };
            tracker.RecordStateTransition("Order-123_ShippingStatus", eShip);

            var vars = new[]
            {
                new StateVariable("Order-123", "PaymentStatus", "Authorized"),
                new StateVariable("Order-123", "ShippingStatus", "Shipped")
            };

            // Act
            var compositeClosure = tracker.GetCompositeCausalClosure(vars);

            // Assert
            Assert.Equal(2, compositeClosure.Count);
            Assert.Contains("E_Pay", compositeClosure);
            Assert.Contains("E_Ship", compositeClosure);
        }
    }
}
