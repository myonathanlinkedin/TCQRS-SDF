namespace EGPO.Pipeline
{
    public static class ConfigConstants
    {
        public const string AppSettingsFile = "appsettings.json";
        
        // Sections
        public const string LlmSettings = "LlmSettings";
        public const string QdrantSettings = "QdrantSettings";
        public const string EgpoSettings = "EgpoSettings";
        
        // Qdrant Keys
        public const string Host = "Host";
        public const string Port = "Port";
        public const string CollectionName = "CollectionName";
        
        // LLM Keys
        public const string BaseUrl = "BaseUrl";
        public const string ModelName = "ModelName";
        public const string Temperature = "Temperature";
        
        // EGPO Keys
        public const string TokenBudget = "TokenBudget";
        public const string DefaultTemperature = "DefaultTemperature";
        public const string DiversityWeight = "DiversityWeight";
        public const string Alpha = "Alpha";

        // Execution Modes
        public const string ModeBaseline = "Baseline";
        public const string ModeIg = "IG";
        public const string ModeIgProv = "IG+Prov";
        public const string ModeSeed = "seed";

        // File Paths
        public const string SetupBaseline = "../../experiments/setup_baseline.json";
        public const string SetupIg = "../../experiments/setup_ig.json";
        public const string SetupIgProv = "../../experiments/setup_ig_prov.json";
        public const string SetupFever = "../../experiments/setup_fever.json";
        public const string ResultsDir = "../../experiments/results";
        public const string SampleDataFile = "../../experiments/fever_sample.jsonl";
    }
}
