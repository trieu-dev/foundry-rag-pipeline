using Azure.AI.Projects;
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using DotNetEnv;

static void TryLoadLocalEnv()
{
    var path = Path.Combine(Directory.GetCurrentDirectory(), ".env");
    if (File.Exists(path))
        Env.Load(path);
}

TryLoadLocalEnv();

var searchEndpoint = Environment.GetEnvironmentVariable("AZURE_SEARCH_ENDPOINT")
    ?? throw new InvalidOperationException("Set AZURE_SEARCH_ENDPOINT (e.g. https://myservice.search.windows.net).");
var indexName = Environment.GetEnvironmentVariable("AZURE_SEARCH_INDEX_NAME") ?? "rag-documents";
var vectorDimensions = int.Parse(Environment.GetEnvironmentVariable("AZURE_SEARCH_VECTOR_DIMENSIONS") ?? "1536");

var credential = new DefaultAzureCredential();
var indexClient = new SearchIndexClient(new Uri(searchEndpoint), credential);

const string algorithmName = "hnsw";
const string profileName = "vector-profile";

var index = new SearchIndex(indexName)
{
    Fields =
    {
        new SearchField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
        new SearchField("title", SearchFieldDataType.String) { IsSearchable = true, IsFilterable = true },
        new SearchField("content", SearchFieldDataType.String) { IsSearchable = true },
        new SearchField("filepath", SearchFieldDataType.String) { IsFilterable = true },
        new SearchField("contentVector", SearchFieldDataType.Collection(SearchFieldDataType.Single))
        {
            VectorSearchDimensions = vectorDimensions,
            VectorSearchProfileName = profileName,
            IsSearchable = true,
        },
    },
    VectorSearch = new VectorSearch
    {
        Algorithms = { new HnswAlgorithmConfiguration(algorithmName) },
        Profiles = { new VectorSearchProfile(profileName, algorithmName) },
    },
};

await indexClient.CreateOrUpdateIndexAsync(index).ConfigureAwait(false);
Console.WriteLine($"Azure AI Search index '{indexName}' created or updated (vector dims: {vectorDimensions}).");

var foundryEndpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT");
var connectionName = Environment.GetEnvironmentVariable("AI_SEARCH_CONNECTION_NAME");
var projectIndexName = Environment.GetEnvironmentVariable("PROJECT_INDEX_NAME");
var projectIndexVersion = Environment.GetEnvironmentVariable("PROJECT_INDEX_VERSION") ?? "1.0";

if (string.IsNullOrWhiteSpace(foundryEndpoint) || string.IsNullOrWhiteSpace(connectionName) ||
    string.IsNullOrWhiteSpace(projectIndexName))
{
    Console.WriteLine("Skipping Foundry project index registration (set FOUNDRY_PROJECT_ENDPOINT, AI_SEARCH_CONNECTION_NAME, PROJECT_INDEX_NAME).");
    return;
}

var projectClient = new AIProjectClient(new Uri(foundryEndpoint), credential);
AzureAISearchIndex projectIndex = new(connectionName, indexName)
{
    Description = "RAG index registered as a knowledge source in the Foundry project.",
};

projectIndex = (AzureAISearchIndex)projectClient.Indexes.CreateOrUpdate(
    name: projectIndexName,
    version: projectIndexVersion,
    index: projectIndex);

Console.WriteLine($"Foundry project index '{projectIndexName}' version '{projectIndexVersion}' registered.");
