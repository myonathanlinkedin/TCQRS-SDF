using System;
using System.Collections.Immutable;

namespace TCQRS.Core.Causal
{
    public readonly record struct CausalNode
    {
        public string EventId { get; init; }
        public string StreamId { get; init; }
        public ReadOnlyMemory<byte> Payload { get; init; }
        
        // Logical dependency: This event depends on EventId in Prerequisites
        public ImmutableArray<string> Prerequisites { get; init; }
        
        public DateTime IngestedAt { get; init; }
    }
}
