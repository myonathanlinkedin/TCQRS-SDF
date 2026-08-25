// ini adalah alpha version
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using TCQRS.Core.Causal;

namespace TCQRS.Evaluator
{
    public class TopologicalResolver
    {
        // Waiting sub-graphs: EventId -> Node
        private readonly ConcurrentDictionary<string, CausalNode> _pendingNodes;
        
        // Resolved event history (to check prerequisites)
        private readonly ConcurrentDictionary<string, bool> _resolvedIds;

        public TopologicalResolver(int estimatedCapacity = 1024)
        {
            int concurrencyLevel = Environment.ProcessorCount;
            // Pre-allocate to reduce heap allocations during runtime
            _pendingNodes = new ConcurrentDictionary<string, CausalNode>(concurrencyLevel, estimatedCapacity);
            _resolvedIds = new ConcurrentDictionary<string, bool>(concurrencyLevel, estimatedCapacity);
        }

        public event Action<CausalNode>? OnNodeResolved;

        public void Ingest(CausalNode node)
        {
            if (node.EventId == null) 
                throw new ArgumentNullException(nameof(node.EventId));
            if (node.EventId == string.Empty)
                throw new ArgumentException("EventId cannot be empty", nameof(node.EventId));

            // IDEMPOTENCY: Jika event sudah pernah sukses ter-resolve atau sedang menunggu (pending), abaikan.
            if (_resolvedIds.ContainsKey(node.EventId) || _pendingNodes.ContainsKey(node.EventId))
            {
                return;
            }

            // Check if all prerequisites are already resolved without LINQ
            bool canResolve = true;
            if (!node.Prerequisites.IsDefaultOrEmpty)
            {
                foreach (var p in node.Prerequisites)
                {
                    if (!_resolvedIds.ContainsKey(p))
                    {
                        canResolve = false;
                        break;
                    }
                }
            }

            if (canResolve)
            {
                ResolveInternal(node);
            }
            else
            {
                // Park the node in the DAG
                _pendingNodes.TryAdd(node.EventId, node);
            }
        }

        private void ResolveInternal(CausalNode node)
        {
            _resolvedIds.TryAdd(node.EventId, true);
            
            OnNodeResolved?.Invoke(node);

            // Avalanche resolution: check if any pending nodes can now be resolved
            TriggerAvalanche();
        }

        private void TriggerAvalanche()
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                
                int pendingCount = _pendingNodes.Count;
                if (pendingCount == 0) break;
                
                var pool = System.Buffers.ArrayPool<CausalNode>.Shared;
                var readyNodes = pool.Rent(pendingCount);
                PoolRentCount++;
                int readyCount = 0;

                foreach (var kvp in _pendingNodes)
                {
                    var node = kvp.Value;
                    bool allResolved = true;
                    if (!node.Prerequisites.IsDefaultOrEmpty)
                    {
                        foreach (var p in node.Prerequisites)
                        {
                            if (!_resolvedIds.ContainsKey(p))
                            {
                                allResolved = false;
                                break;
                            }
                        }
                    }

                    if (allResolved)
                    {
                        readyNodes[readyCount++] = node;
                    }
                }

                for (int i = 0; i < readyCount; i++)
                {
                    var node = readyNodes[i];
                    if (_pendingNodes.TryRemove(node.EventId, out _))
                    {
                        _resolvedIds.TryAdd(node.EventId, true);
                        OnNodeResolved?.Invoke(node);
                        changed = true;
                    }
                }
                
                pool.Return(readyNodes);
                PoolReturnCount++;
            }
        }
        
        public int PendingCount => _pendingNodes.Count;
        public ConcurrentDictionary<string, CausalNode> PendingNodes => _pendingNodes;

        // Metrics for Memory Tests
        public int PoolRentCount { get; private set; }
        public int PoolReturnCount { get; private set; }
    }
}
