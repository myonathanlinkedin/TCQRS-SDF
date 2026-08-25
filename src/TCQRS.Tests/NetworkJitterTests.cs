using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using FluentAssertions;
using TCQRS.Core.Causal;
using TCQRS.Core.Infrastructure;
using TCQRS.Evaluator;
using Xunit;

namespace TCQRS.Tests
{
    public class NetworkJitterTests
    {
        [Fact]
        public void Prune_ShouldRemoveOrphans_ThatExceedLatency_WithoutLeak()
        {
            // Arrange: Max allowed latency is 50ms
            var latency = TimeSpan.FromMilliseconds(50);
            var watermark = new CausalWatermark(latency);
            var pending = new ConcurrentDictionary<string, CausalNode>();
            var dlq = new DeadLetterQueue();
            
            var oldNode = new CausalNode
            {
                EventId = "old_node",
                Prerequisites = ImmutableArray.Create("missing_parent"),
                IngestedAt = DateTime.UtcNow.Subtract(TimeSpan.FromSeconds(2))
            };
            pending.TryAdd(oldNode.EventId, oldNode);

            var newNode = new CausalNode
            {
                EventId = "new_node",
                Prerequisites = ImmutableArray.Create("missing_parent_2"),
                IngestedAt = DateTime.UtcNow
            };
            pending.TryAdd(newNode.EventId, newNode);

            // Act
            watermark.Prune(pending, dlq);

            // Assert
            dlq.Count.Should().Be(1);
            dlq.Items.TryPeek(out var orphan).Should().BeTrue();
            orphan!.EventId.Should().Be("old_node");

            pending.Count.Should().Be(1);
            pending.ContainsKey("new_node").Should().BeTrue();
            pending.ContainsKey("old_node").Should().BeFalse();
        }

        [Fact]
        public void Prune_10000OrphanNodes_ShouldEmptyDictionary()
        {
            var watermark = new CausalWatermark(TimeSpan.FromMilliseconds(50));
            var pending = new ConcurrentDictionary<string, CausalNode>();
            var dlq = new DeadLetterQueue();

            var oldTime = DateTime.UtcNow.Subtract(TimeSpan.FromSeconds(1));
            for (int i = 0; i < 10000; i++)
            {
                var node = new CausalNode
                {
                    EventId = $"orphan-{i}",
                    IngestedAt = oldTime
                };
                pending.TryAdd(node.EventId, node);
            }

            // Act
            watermark.Prune(pending, dlq);

            // Assert
            pending.Count.Should().Be(0);
            dlq.Count.Should().Be(10000);
        }

        [Fact]
        public void Prune_WithZeroTTL_ShouldPruneAll()
        {
            var watermark = new CausalWatermark(TimeSpan.Zero);
            var pending = new ConcurrentDictionary<string, CausalNode>();
            var dlq = new DeadLetterQueue();

            pending.TryAdd("A", new CausalNode { EventId = "A", IngestedAt = DateTime.UtcNow });
            pending.TryAdd("B", new CausalNode { EventId = "B", IngestedAt = DateTime.UtcNow });

            // Ensure tiny time drift to make (now - IngestedAt) > 0
            System.Threading.Thread.Sleep(1);

            watermark.Prune(pending, dlq);

            pending.Count.Should().Be(0);
            dlq.Count.Should().Be(2);
        }

        [Fact]
        public void Prune_WithMaxTTL_ShouldPruneNothing()
        {
            var watermark = new CausalWatermark(TimeSpan.MaxValue);
            var pending = new ConcurrentDictionary<string, CausalNode>();
            var dlq = new DeadLetterQueue();

            var veryOld = DateTime.UtcNow.Subtract(TimeSpan.FromDays(3650)); // 10 years old
            pending.TryAdd("A", new CausalNode { EventId = "A", IngestedAt = veryOld });

            watermark.Prune(pending, dlq);

            pending.Count.Should().Be(1);
            dlq.Count.Should().Be(0);
        }
    }
}
