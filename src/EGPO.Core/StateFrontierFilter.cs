using System;
using System.Collections.Generic;
using System.Linq;
using EGPO.Core.Models;
using TCQRS.Core.Causal;

namespace EGPO.Core
{
    /// <summary>
    /// Filters candidate retrieved nodes using the State Determination Frontier (SDF).
    /// Ensures that only causally valid state-changing transitions within the target closure are passed to token selection.
    /// </summary>
    public sealed class StateFrontierFilter
    {
        private readonly StateFrontierTracker _tracker;

        public StateFrontierFilter(StateFrontierTracker tracker)
        {
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        }

        /// <summary>
        /// Filters candidate nodes by the causal closure of the targeted state key.
        /// If the closure is empty (untracked entity), returns candidates as fallback.
        /// </summary>
        public List<NodeData> FilterByStateKey(IEnumerable<NodeData> candidates, string stateKey)
        {
            if (candidates == null) return new List<NodeData>();

            var validClosure = _tracker.GetCausalClosure(stateKey);
            if (validClosure.Count == 0)
            {
                return candidates.ToList();
            }

            return candidates.Where(c => validClosure.Contains(c.NodeId)).ToList();
        }

        /// <summary>
        /// Filters candidate nodes by the composite causal closure of all state variables in a query predicate.
        /// </summary>
        public List<NodeData> FilterByFrontierClosure(IEnumerable<NodeData> candidates, QueryStatePredicate predicate)
        {
            if (candidates == null) return new List<NodeData>();
            if (predicate.TargetVariables.IsDefaultOrEmpty)
            {
                return candidates.ToList();
            }

            var combinedClosure = _tracker.GetCompositeCausalClosure(predicate.TargetVariables.AsSpan());
            if (combinedClosure.Count == 0)
            {
                return candidates.ToList();
            }

            return candidates.Where(c => combinedClosure.Contains(c.NodeId)).ToList();
        }
    }
}
