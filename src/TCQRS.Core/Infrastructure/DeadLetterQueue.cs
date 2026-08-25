using System.Collections.Concurrent;
using TCQRS.Core.Causal;

namespace TCQRS.Core.Infrastructure
{
    /// <summary>
    /// Serves as a destination for orphan or anomalous events that have exceeded their TTL 
    /// without their causal prerequisites being met, preventing memory leaks in the DAG buffer.
    /// </summary>
    public class DeadLetterQueue
    {
        public ConcurrentQueue<CausalNode> Items { get; } = new();

        public void Enqueue(CausalNode node)
        {
            Items.Enqueue(node);
        }

        public int Count => Items.Count;
    }
}
