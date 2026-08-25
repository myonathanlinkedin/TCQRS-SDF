using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Evaluator;

namespace TCQRS.Tests
{
    public class BaselineComparisonTests
    {
        [Fact]
        public void Traditional_OutOfOrder_ShouldFail_TCQRS_ShouldSucceed()
        {
            // Kasus: A -> B -> C (A harus sebelum B, B harus sebelum C)
            // Namun jaringan mengirimkan C lalu B lalu A.
            
            var nodeA = new CausalNode { EventId = "A", Prerequisites = ImmutableArray<string>.Empty, IngestedAt = DateTime.UtcNow };
            var nodeB = new CausalNode { EventId = "B", Prerequisites = ImmutableArray.Create("A"), IngestedAt = nodeA.IngestedAt.AddMilliseconds(1) };
            var nodeC = new CausalNode { EventId = "C", Prerequisites = ImmutableArray.Create("B"), IngestedAt = nodeB.IngestedAt.AddMilliseconds(1) };

            var outOfOrderIncoming = new List<CausalNode> { nodeC, nodeB, nodeA };

            // 1. Traditional CQRS (biasanya di-append ke List lalu di sort berdasarkan Timestamp IngestedAt)
            // Jika ada jitter timestamp atau urutan batch salah, maka causal integrity hancur.
            var traditionalList = new List<CausalNode>();
            foreach (var node in outOfOrderIncoming)
            {
                traditionalList.Add(node);
            }
            // Walaupun di sort berdasarkan IngestedAt, tidak menjamin DAG terpenuhi jika C masuk dgn timestamp lebih lama dll.
            // Namun di test ini kita tunjukkan bahaya "immediate processing" (misal event listener langsung nembak materializer).
            
            var processedTraditional = new List<string>();
            foreach (var node in outOfOrderIncoming)
            {
                // Simulasi memproses tanpa ngecek DAG
                processedTraditional.Add(node.EventId);
            }
            // C, B, A (salah secara bisnis logic karena A harus diproses duluan)
            processedTraditional.Should().BeEquivalentTo(new[] { "C", "B", "A" }, options => options.WithStrictOrdering());

            // 2. T-CQRS (Topological Resolver)
            var tcqrsList = new List<string>();
            var resolver = new TopologicalResolver();
            resolver.OnNodeResolved += n => tcqrsList.Add(n.EventId);

            foreach (var node in outOfOrderIncoming)
            {
                resolver.Ingest(node);
            }

            // T-CQRS otomatis menahan C dan B sampai A masuk, baru melakukan avalanche
            tcqrsList.Should().BeEquivalentTo(new[] { "A", "B", "C" }, options => options.WithStrictOrdering());
            resolver.PendingCount.Should().Be(0);
        }
    }
}
