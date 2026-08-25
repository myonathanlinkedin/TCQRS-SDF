using System;
using System.Threading.Tasks;
using EGPO.Pipeline;
using EGPO.Retriever;
using EGPO.Embedding;
using Newtonsoft.Json;
using System.IO;
using Microsoft.Extensions.Configuration;

class Program
{
    static async Task Main(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile(ConfigConstants.AppSettingsFile, optional: false)
            .Build();

        var llmSettings = config.GetSection(ConfigConstants.LlmSettings);
        var qdrantSettings = config.GetSection(ConfigConstants.QdrantSettings);
        var egpoSettings = config.GetSection(ConfigConstants.EgpoSettings);

        Console.WriteLine("EGPO Pipeline Runner");
        Console.WriteLine("--------------------");

        string mode = args.Length > 0 ? args[0] : ConfigConstants.ModeIgProv;
        int budget = egpoSettings.GetValue<int>(ConfigConstants.TokenBudget);

        var retriever = new QdrantRetriever(
            qdrantSettings[ConfigConstants.Host]!, 
            qdrantSettings.GetValue<int>(ConfigConstants.Port), 
            qdrantSettings[ConfigConstants.CollectionName]!);
        
        var embedding = new EmbeddingService();
        
        var llm = new LlmService(
            llmSettings[ConfigConstants.BaseUrl]!, 
            llmSettings[ConfigConstants.ModelName]!,
            llmSettings.GetValue<double>(ConfigConstants.Temperature));
            
        var pipeline = new MainPipeline(retriever, embedding, llm, 
            egpoSettings.GetValue<double>(ConfigConstants.DefaultTemperature),
            egpoSettings.GetValue<double>(ConfigConstants.DiversityWeight),
            egpoSettings.GetValue<double>(ConfigConstants.Alpha));

        if (args.Length > 0 && args[0].ToLower() == ConfigConstants.ModeSeed)
        {
            Console.WriteLine("Mode: DATA SEEDING");
            var uploader = new QdrantUploader(qdrantSettings[ConfigConstants.Host]!, qdrantSettings.GetValue<int>(ConfigConstants.Port), qdrantSettings[ConfigConstants.CollectionName]!);
            var seeder = new DataSeeder(uploader, embedding);
            await seeder.SeedSampleFeverDataAsync(ConfigConstants.SampleDataFile);
            return;
        }

        string configPath = mode switch
        {
            ConfigConstants.ModeBaseline => ConfigConstants.SetupBaseline,
            ConfigConstants.ModeIg => ConfigConstants.SetupIg,
            ConfigConstants.ModeIgProv => ConfigConstants.SetupIgProv,
            _ => ConfigConstants.SetupFever
        };
        if (args.Length > 1) configPath = args[1];

        Console.WriteLine($"Mode: EXPERIMENT ({mode})");
        Console.WriteLine($"Config: {configPath}");

        if (!File.Exists(configPath))
        {
            Console.WriteLine($"Error: Config file not found at {configPath}");
            return;
        }

        var experimentSetup = JsonConvert.DeserializeObject<dynamic>(File.ReadAllText(configPath));
        var queries = experimentSetup?.queries;

        if (queries == null)
        {
            Console.WriteLine("Error: No queries found in config.");
            return;
        }

        var summaryList = new List<dynamic>();
        foreach (var queryItem in queries)
        {
            string queryId = queryItem.id;
            string queryText = queryItem.text;

            Console.WriteLine($"\nProcessing Query [{queryId}]: {queryText}");
            
            try
            {
                var result = await pipeline.RunAsync(queryText, mode, budget);

                Console.WriteLine($" -> Selected Nodes: {result.SelectedNodes.Count}");
                Console.WriteLine($" -> Tokens Used: {result.TotalTokens}");
                Console.WriteLine($" -> Entropy: {result.InitialEntropy:F4} -> {result.FinalEntropy:F4}");

                // Save result
                string resultDir = ConfigConstants.ResultsDir;
                Directory.CreateDirectory(resultDir);
                string resultPath = Path.Combine(resultDir, $"{mode}_{queryId}.json");
                File.WriteAllText(resultPath, JsonConvert.SerializeObject(result, Formatting.Indented));

                summaryList.Add(new {
                   Id = queryId,
                   Nodes = result.SelectedNodes.Count,
                   DeltaH = result.InitialEntropy - result.FinalEntropy,
                   Tokens = result.TotalTokens
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($" -> Error: {ex.Message}");
            }
        }

        Console.WriteLine("\n=== EXPERIMENT SUMMARY TABLE ===");
        Console.WriteLine("| Query ID | Nodes | Delta H | Tokens |");
        Console.WriteLine("|----------|-------|---------|--------|");
        foreach (var s in summaryList)
        {
            Console.WriteLine($"| {s.Id,-8} | {s.Nodes,-5} | {s.DeltaH,7:F3} | {s.Tokens,6} |");
        }

        Console.WriteLine("\nBatch Experiment Complete.");
    }
}
