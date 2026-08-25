using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EGPO.Core.Models;
using EGPO.Embedding;
using EGPO.Pipeline;
using EGPO.Retriever;
using FluentAssertions;
using Moq;
using Xunit;

namespace EGPO.Tests
{
    public class DataSeederTests
    {
        [Fact]
        public async Task SeedSampleFeverDataAsync_ShouldBeReproducible_DueToFixedSeed()
        {
            // Arrange
            var uploaderMock1 = new Mock<QdrantUploader>("localhost", 6334, "test");
            var embeddingMock1 = new Mock<EmbeddingService>("models/test");
            
            var capturedNodes1 = new List<NodeData>();
            uploaderMock1.Setup(x => x.UpsertNodesAsync(It.IsAny<List<NodeData>>()))
                         .Callback<List<NodeData>>(nodes => capturedNodes1.AddRange(nodes))
                         .Returns(Task.CompletedTask);
            
            embeddingMock1.Setup(x => x.GenerateEmbedding(It.IsAny<string>()))
                          .Returns(new float[] { 0.1f, 0.2f, 0.3f });

            var seeder1 = new DataSeeder(uploaderMock1.Object, embeddingMock1.Object);

            var uploaderMock2 = new Mock<QdrantUploader>("localhost", 6334, "test");
            var embeddingMock2 = new Mock<EmbeddingService>("models/test");
            
            var capturedNodes2 = new List<NodeData>();
            uploaderMock2.Setup(x => x.UpsertNodesAsync(It.IsAny<List<NodeData>>()))
                         .Callback<List<NodeData>>(nodes => capturedNodes2.AddRange(nodes))
                         .Returns(Task.CompletedTask);
            
            embeddingMock2.Setup(x => x.GenerateEmbedding(It.IsAny<string>()))
                          .Returns(new float[] { 0.1f, 0.2f, 0.3f });

            var seeder2 = new DataSeeder(uploaderMock2.Object, embeddingMock2.Object);

            // Create a dummy JSONL file for testing
            string dummyFile = "test_fever_sample.jsonl";
            File.WriteAllText(dummyFile, "{\"id\": 1, \"text\": \"claim 1\"}\n{\"id\": 2, \"text\": \"claim 2\"}");

            try
            {
                // Act
                await seeder1.SeedSampleFeverDataAsync(dummyFile);
                await seeder2.SeedSampleFeverDataAsync(dummyFile);

                // Assert
                capturedNodes1.Should().HaveCount(2);
                capturedNodes2.Should().HaveCount(2);

                // Check reproducibility of the randomized timestamp variance
                for (int i = 0; i < capturedNodes1.Count; i++)
                {
                    capturedNodes1[i].Timestamp.Should().BeCloseTo(capturedNodes2[i].Timestamp, TimeSpan.FromMilliseconds(100), "Random seed 42 should generate identical variance each run");
                }
            }
            finally
            {
                if (File.Exists(dummyFile))
                {
                    File.Delete(dummyFile);
                }
            }
        }
    }
}
