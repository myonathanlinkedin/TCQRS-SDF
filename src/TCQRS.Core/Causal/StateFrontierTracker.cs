using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace TCQRS.Core.Causal
{
    /// <summary>
    /// Tracks causal frontiers and transitive ancestor closures for state variables across event streams.
    /// Implements the State Determination Frontier (SDF) mechanism.
    /// </summary>
    public sealed class StateFrontierTracker
    {
        private readonly ConcurrentDictionary<string, CausalNode> _latestTransitions = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, HashSet<string>> _causalLineage = new(StringComparer.Ordinal);

        /// <summary>
        /// Records a state transition event that altered the specified state key.
        /// Automatically indexes transitive causal dependencies.
        /// </summary>
        public void RecordStateTransition(string stateKey, CausalNode node)
        {
            if (string.IsNullOrEmpty(stateKey) || string.IsNullOrEmpty(node.EventId))
                return;

            _latestTransitions[stateKey] = node;
            
            var ancestors = new HashSet<string>(StringComparer.Ordinal);
            if (!node.Prerequisites.IsDefaultOrEmpty)
            {
                foreach (var prereq in node.Prerequisites)
                {
                    ancestors.Add(prereq);
                    if (_causalLineage.TryGetValue(prereq, out var parentAncestors))
                    {
                        ancestors.UnionWith(parentAncestors);
                    }
                }
            }
            _causalLineage[node.EventId] = ancestors;
        }

        /// <summary>
        /// Gets the latest frontier node that determined the state for the given key.
        /// </summary>
        public bool TryGetFrontier(string stateKey, out CausalNode frontierNode)
        {
            return _latestTransitions.TryGetValue(stateKey, out frontierNode);
        }

        /// <summary>
        /// Computes the causal closure C_q = Ancestors(F_q) U {F_q} for the given state key.
        /// Events outside this closure cannot alter the target state under deterministic projection.
        /// </summary>
        public HashSet<string> GetCausalClosure(string stateKey)
        {
            var closure = new HashSet<string>(StringComparer.Ordinal);
            if (_latestTransitions.TryGetValue(stateKey, out var frontierNode))
            {
                closure.Add(frontierNode.EventId);
                if (_causalLineage.TryGetValue(frontierNode.EventId, out var ancestors))
                {
                    closure.UnionWith(ancestors);
                }
            }
            return closure;
        }

        /// <summary>
        /// Computes the combined causal closure for multiple state variables in a query predicate.
        /// </summary>
        public HashSet<string> GetCompositeCausalClosure(ReadOnlySpan<StateVariable> variables)
        {
            var combinedClosure = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < variables.Length; i++)
            {
                var closure = GetCausalClosure(variables[i].StateKey);
                combinedClosure.UnionWith(closure);
            }
            return combinedClosure;
        }

        /// <summary>
        /// Clears all tracked transitions (used for benchmarking and test resets).
        /// </summary>
        public void Clear()
        {
            _latestTransitions.Clear();
            _causalLineage.Clear();
        }
    }
}
