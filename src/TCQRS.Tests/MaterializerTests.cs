using System;
using System.Collections.Immutable;
using Moq;
using TCQRS.Core.Causal;
using TCQRS.Materializer;
using Xunit;

namespace TCQRS.Tests
{
    public class MaterializerTests
    {
        [Fact]
        public void Dispatcher_ShouldOnlyCall_MaterializersThatCanHandleStream()
        {
            // Arrange
            var dispatcher = new MaterializerDispatcher();
            
            var mockMatA = new Mock<IEventMaterializer>();
            mockMatA.Setup(m => m.CanHandle("StreamA")).Returns(true);
            mockMatA.Setup(m => m.CanHandle("StreamB")).Returns(false);
            
            var mockMatB = new Mock<IEventMaterializer>();
            mockMatB.Setup(m => m.CanHandle("StreamA")).Returns(false);
            mockMatB.Setup(m => m.CanHandle("StreamB")).Returns(true);
            
            dispatcher.Register(mockMatA.Object);
            dispatcher.Register(mockMatB.Object);

            var node = new CausalNode 
            { 
                EventId = "evt-1", 
                StreamId = "StreamA", 
                Prerequisites = ImmutableArray<string>.Empty,
                IngestedAt = DateTime.UtcNow
            };

            // Act
            dispatcher.Dispatch(node);

            // Assert
            mockMatA.Verify(m => m.Apply(It.Is<CausalNode>(n => n.EventId == "evt-1")), Times.Once);
            mockMatB.Verify(m => m.Apply(It.IsAny<CausalNode>()), Times.Never);
        }
        [Fact]
        public void Dispatcher_ShouldNotCall_MaterializerThatCannotHandle()
        {
            var dispatcher = new MaterializerDispatcher();
            var mockMat = new Mock<IEventMaterializer>();
            mockMat.Setup(m => m.CanHandle(It.IsAny<string>())).Returns(false);
            
            dispatcher.Register(mockMat.Object);
            dispatcher.Dispatch(new CausalNode { StreamId = "TestStream" });

            mockMat.Verify(m => m.Apply(It.IsAny<CausalNode>()), Times.Never);
        }

        [Fact]
        public void Dispatcher_WithNoMaterializers_ShouldNotThrow()
        {
            var dispatcher = new MaterializerDispatcher();
            // Should not throw
            dispatcher.Dispatch(new CausalNode { StreamId = "EmptyStream" });
        }

        [Fact]
        public void Dispatcher_AddNewMaterializer_WithoutModifyingDispatcher()
        {
            var dispatcher = new MaterializerDispatcher();
            var mockMat1 = new Mock<IEventMaterializer>();
            mockMat1.Setup(m => m.CanHandle("StreamA")).Returns(true);
            
            var mockMat2 = new Mock<IEventMaterializer>();
            mockMat2.Setup(m => m.CanHandle("StreamA")).Returns(true);
            
            dispatcher.Register(mockMat1.Object);
            // This is the core of OCP: adding new behavior without modifying the Dispatcher class
            dispatcher.Register(mockMat2.Object);
            
            dispatcher.Dispatch(new CausalNode { StreamId = "StreamA" });

            mockMat1.Verify(m => m.Apply(It.IsAny<CausalNode>()), Times.Once);
            mockMat2.Verify(m => m.Apply(It.IsAny<CausalNode>()), Times.Once);
        }

        [Fact]
        public void Dispatcher_MultipleHandlers_ShouldCallAll()
        {
            var dispatcher = new MaterializerDispatcher();
            var mocks = new Mock<IEventMaterializer>[3];
            
            for (int i = 0; i < 3; i++)
            {
                mocks[i] = new Mock<IEventMaterializer>();
                mocks[i].Setup(m => m.CanHandle("FanOutStream")).Returns(true);
                dispatcher.Register(mocks[i].Object);
            }
            
            dispatcher.Dispatch(new CausalNode { StreamId = "FanOutStream" });

            for (int i = 0; i < 3; i++)
            {
                mocks[i].Verify(m => m.Apply(It.IsAny<CausalNode>()), Times.Once);
            }
        }
    }
}
