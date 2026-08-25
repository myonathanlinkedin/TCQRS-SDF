using TCQRS.Core.Causal;

namespace TCQRS.Materializer
{
    public interface IEventMaterializer
    {
        bool CanHandle(string streamId);
        void Apply(CausalNode node);
    }
}
