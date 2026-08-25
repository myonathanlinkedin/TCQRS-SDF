using System;
using System.Text.Json;
using TCQRS.Core.Causal;

namespace TCQRS.Core.State
{
    /// <summary>
    /// Evaluates State-Change Sufficiency (SCS) to determine whether an event modifies the target state variable:
    /// Delta_q(e) = S_q_after(e) - S_q_before(e) != 0.
    /// </summary>
    public static class StateComparator
    {
        /// <summary>
        /// Evaluates if an incoming event payload alters the target state property compared to the previous value.
        /// Returns true (SCS = 1) if state changed; false (SCS = 0) if idempotent/duplicate/irrelevant.
        /// </summary>
        public static bool HasStateDelta(ReadOnlySpan<byte> currentPayload, string propertyName, string previousValue)
        {
            if (currentPayload.IsEmpty || string.IsNullOrEmpty(propertyName))
                return false;

            try
            {
                var reader = new Utf8JsonReader(currentPayload);
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals(propertyName))
                    {
                        if (reader.Read())
                        {
                            string? currentValue = reader.GetString();
                            return !string.Equals(currentValue, previousValue, StringComparison.Ordinal);
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Fallback on malformed payload: treat as non-changing
                return false;
            }

            return false;
        }

        /// <summary>
        /// Evaluates State-Change Sufficiency for a target StateVariable.
        /// </summary>
        public static int EvaluateSCS(ReadOnlySpan<byte> payload, StateVariable variable, string currentMaterializedState)
        {
            return HasStateDelta(payload, variable.PropertyName, currentMaterializedState) ? 1 : 0;
        }
    }
}
