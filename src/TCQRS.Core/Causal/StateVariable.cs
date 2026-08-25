using System;
using System.Collections.Immutable;

namespace TCQRS.Core.Causal
{
    /// <summary>
    /// Represents a discrete state variable predicate evaluated during retrieval.
    /// </summary>
    public readonly record struct StateVariable
    {
        public string EntityId { get; init; }
        public string PropertyName { get; init; }
        public string ExpectedValue { get; init; }

        public StateVariable(string entityId, string propertyName, string expectedValue)
        {
            EntityId = entityId ?? string.Empty;
            PropertyName = propertyName ?? string.Empty;
            ExpectedValue = expectedValue ?? string.Empty;
        }

        public string StateKey => $"{EntityId}_{PropertyName}";
    }

    /// <summary>
    /// Represents the targeted query state predicate defining the required state determination variables.
    /// </summary>
    public readonly record struct QueryStatePredicate
    {
        public string QueryId { get; init; }
        public string PrimaryEntityId { get; init; }
        public ImmutableArray<StateVariable> TargetVariables { get; init; }

        public QueryStatePredicate(string queryId, string primaryEntityId, ImmutableArray<StateVariable> targetVariables)
        {
            QueryId = queryId ?? string.Empty;
            PrimaryEntityId = primaryEntityId ?? string.Empty;
            TargetVariables = targetVariables.IsDefault ? ImmutableArray<StateVariable>.Empty : targetVariables;
        }
    }
}
