using System;
using System.Collections.Generic;
using TCQRS.Core.Causal;

namespace TCQRS.Materializer
{
    public class MaterializerDispatcher
    {
        private readonly List<IEventMaterializer> _materializers = new();

        public void Register(IEventMaterializer materializer)
        {
            if (materializer == null) throw new ArgumentNullException(nameof(materializer));
            _materializers.Add(materializer);
        }

        public void Dispatch(CausalNode node)
        {
            // OCP: Iterate all registered materializers and delegate based on CanHandle
            foreach (var materializer in _materializers)
            {
                if (materializer.CanHandle(node.StreamId))
                {
                    materializer.Apply(node);
                }
            }
        }
    }
}
