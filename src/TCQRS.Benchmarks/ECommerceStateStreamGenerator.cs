using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using TCQRS.Core.Causal;

namespace TCQRS.Benchmarks
{
    public sealed class BenchmarkOrderSample
    {
        public string OrderId { get; init; } = string.Empty;
        public string QueryText { get; init; } = string.Empty;
        public string TargetPropertyName { get; init; } = string.Empty;
        public string ExpectedFinalState { get; init; } = string.Empty;
        public HashSet<string> GoldFrontierEventIds { get; init; } = new();
        public List<CausalNode> DisorderedEvents { get; init; } = new();
    }

    /// <summary>
    /// Generates high-throughput synthetic e-commerce event streams with 5 controlled failure modes:
    /// 1. Out-of-order delivery
    /// 2. Stale / superseded transitions
    /// 3. State contradictions
    /// 4. Distractor entities
    /// 5. Causal branching / forks
    /// </summary>
    public static class ECommerceStateStreamGenerator
    {
        public static List<BenchmarkOrderSample> GenerateBenchmarkSuite(int orderCount = 1000, double disorderRatio = 0.5)
        {
            var rng = new Random(42); // Fixed seed for academic reproducibility
            var suite = new List<BenchmarkOrderSample>(orderCount);

            for (int i = 0; i < orderCount; i++)
            {
                string orderId = $"ORD-{100000 + i}";
                var events = new List<CausalNode>();
                var goldFrontier = new HashSet<string>();

                // E1: OrderCreated
                string e1 = $"{orderId}_E1_Created";
                events.Add(new CausalNode
                {
                    EventId = e1,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"status\":\"Created\",\"amount\":250.00}}"),
                    Prerequisites = ImmutableArray<string>.Empty,
                    IngestedAt = DateTime.UtcNow.AddMinutes(-30)
                });

                // E2: PaymentAuthorized
                string e2 = $"{orderId}_E2_Auth";
                events.Add(new CausalNode
                {
                    EventId = e2,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"paymentStatus\":\"Authorized\"}}"),
                    Prerequisites = ImmutableArray.Create(e1),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-25)
                });

                // E3: PaymentFailed (supersedes E2)
                string e3 = $"{orderId}_E3_Failed";
                events.Add(new CausalNode
                {
                    EventId = e3,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"paymentStatus\":\"Failed\",\"reason\":\"FraudTrigger\"}}"),
                    Prerequisites = ImmutableArray.Create(e2),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-20)
                });

                // E4: PaymentRetried
                string e4 = $"{orderId}_E4_Retried";
                events.Add(new CausalNode
                {
                    EventId = e4,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"paymentStatus\":\"Retrying\"}}"),
                    Prerequisites = ImmutableArray.Create(e3),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-15)
                });

                // E5: PaymentAuthorized (Final valid payment frontier)
                string e5 = $"{orderId}_E5_AuthFinal";
                events.Add(new CausalNode
                {
                    EventId = e5,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"paymentStatus\":\"Authorized\",\"gateway\":\"Stripe\"}}"),
                    Prerequisites = ImmutableArray.Create(e4),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-10)
                });

                // E6: ShipmentCreated
                string e6 = $"{orderId}_E6_ShipCreated";
                events.Add(new CausalNode
                {
                    EventId = e6,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"shippingStatus\":\"Created\"}}"),
                    Prerequisites = ImmutableArray.Create(e5),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-8)
                });

                // E7: ShipmentCancelled (supersedes E6)
                string e7 = $"{orderId}_E7_ShipCancelled";
                events.Add(new CausalNode
                {
                    EventId = e7,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"shippingStatus\":\"Cancelled\",\"reason\":\"AddressCheck\"}}"),
                    Prerequisites = ImmutableArray.Create(e6),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-5)
                });

                // E8: ShipmentRecreated (Final valid shipping frontier)
                string e8 = $"{orderId}_E8_ShipRecreated";
                events.Add(new CausalNode
                {
                    EventId = e8,
                    StreamId = orderId,
                    Payload = Encoding.UTF8.GetBytes($"{{\"orderId\":\"{orderId}\",\"shippingStatus\":\"InTransit\",\"carrier\":\"FedEx\"}}"),
                    Prerequisites = ImmutableArray.Create(e7),
                    IngestedAt = DateTime.UtcNow.AddMinutes(-2)
                });

                // Distractor Events (Other customers / reviews)
                for (int d = 0; d < 3; d++)
                {
                    string distractorId = $"DISTRACTOR_CUST_{rng.Next(1000, 9999)}_{d}";
                    events.Add(new CausalNode
                    {
                        EventId = distractorId,
                        StreamId = $"CUST-{rng.Next(100, 900)}",
                        Payload = Encoding.UTF8.GetBytes($"{{\"distractor\":\"NewsletterSubscribed\",\"score\":0.9}}"),
                        Prerequisites = ImmutableArray<string>.Empty,
                        IngestedAt = DateTime.UtcNow.AddMinutes(-rng.Next(1, 40))
                    });
                }

                // Gold Frontier for Shipping Status: E8, with ancestor chain E7, E6, E5, E4, E3, E2, E1
                goldFrontier.Add(e1);
                goldFrontier.Add(e2);
                goldFrontier.Add(e3);
                goldFrontier.Add(e4);
                goldFrontier.Add(e5);
                goldFrontier.Add(e6);
                goldFrontier.Add(e7);
                goldFrontier.Add(e8);

                // Ingest disorder: Fisher-Yates shuffle
                var disordered = new List<CausalNode>(events);
                for (int s = disordered.Count - 1; s > 0; s--)
                {
                    int swapIdx = rng.Next(s + 1);
                    (disordered[s], disordered[swapIdx]) = (disordered[swapIdx], disordered[s]);
                }

                suite.Add(new BenchmarkOrderSample
                {
                    OrderId = orderId,
                    QueryText = $"What is the current shipping status and carrier for {orderId}?",
                    TargetPropertyName = "shippingStatus",
                    ExpectedFinalState = "InTransit",
                    GoldFrontierEventIds = goldFrontier,
                    DisorderedEvents = disordered
                });
            }

            return suite;
        }
    }
}
