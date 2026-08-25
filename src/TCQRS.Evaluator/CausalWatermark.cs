// ini adalah alpha version
using System;
using System.Collections.Concurrent;
using System.Linq;
using TCQRS.Core.Causal;

namespace TCQRS.Evaluator
{
    /// <summary>
    /// Prunes the graph based on Time-To-Live (TTL) to prevent memory leaks from lost packets.
    /// </summary>
    public class CausalWatermark
    {
        private readonly TimeSpan _maxAllowedLatency;

        public CausalWatermark(TimeSpan maxAllowedLatency)
        {
            _maxAllowedLatency = maxAllowedLatency;
        }

        public void Prune(ConcurrentDictionary<string, CausalNode> pendingNodes, TCQRS.Core.Infrastructure.DeadLetterQueue dlq)
        {
            int pendingCount = pendingNodes.Count;
            if (pendingCount == 0) return;

            var now = DateTime.UtcNow;
            var pool = System.Buffers.ArrayPool<CausalNode>.Shared;
            var orphans = pool.Rent(pendingCount);
            int orphanCount = 0;

            foreach (var kvp in pendingNodes)
            {
                if ((now - kvp.Value.IngestedAt) > _maxAllowedLatency)
                {
                    orphans[orphanCount++] = kvp.Value;
                }
            }

            for (int i = 0; i < orphanCount; i++)
            {
                var orphan = orphans[i];
                if (pendingNodes.TryRemove(orphan.EventId, out _))
                {
                    dlq.Enqueue(orphan);
                }
            }
            
            pool.Return(orphans);
        }
    }
}
