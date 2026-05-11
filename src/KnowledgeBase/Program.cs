using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Azure.AI.OpenAI;
using Azure.AI.Projects;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using DotNetEnv;
using OpenAI.Embeddings;

static void TryLoadLocalEnv()
{
    var path = Path.Combine(Directory.GetCurrentDirectory(), ".env");
    if (File.Exists(path))
        Env.Load(path);
}

TryLoadLocalEnv();

var mode = (Environment.GetEnvironmentVariable("KB_MODE") ?? "index").Trim().ToLowerInvariant();
if (mode is "dataset" or "foundry-dataset")
{
    await UploadFoundryDatasetAsync().ConfigureAwait(false);
}
else
{
    await IndexLocalDocumentsAsync().ConfigureAwait(false);
}

static Task UploadFoundryDatasetAsync()
{
    var endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT")
        ?? throw new InvalidOperationException("KB_MODE=dataset requires FOUNDRY_PROJECT_ENDPOINT.");
    var connectionName = Environment.GetEnvironmentVariable("FOUNDRY_STORAGE_CONNECTION_NAME")
        ?? Environment.GetEnvironmentVariable("CONNECTION_NAME")
        ?? throw new InvalidOperationException("Set FOUNDRY_STORAGE_CONNECTION_NAME or CONNECTION_NAME for dataset upload.");
    var datasetName = Environment.GetEnvironmentVariable("DATASET_NAME")
        ?? throw new InvalidOperationException("Set DATASET_NAME.");
    var datasetVersion = Environment.GetEnvironmentVariable("DATASET_VERSION") ?? "1.0";
    var folderPath = Environment.GetEnvironmentVariable("DATA_FOLDER_PATH")
        ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "data", "sample_docs"));

    if (!Directory.Exists(folderPath))
        throw new DirectoryNotFoundException($"DATA_FOLDER_PATH not found: {folderPath}");

    var projectClient = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential());
    var dataset = projectClient.Datasets.UploadFolder(
        name: datasetName,
        version: datasetVersion,
        folderPath: folderPath,
        connectionName: connectionName,
        filePattern: new Regex(@"\.(txt|md|pdf)$", RegexOptions.IgnoreCase));

    Console.WriteLine($"Uploaded folder to Foundry dataset '{datasetName}' v{datasetVersion}: {dataset}.");
    return Task.CompletedTask;
}

static async Task IndexLocalDocumentsAsync()
{
    var searchEndpoint = Environment.GetEnvironmentVariable("AZURE_SEARCH_ENDPOINT")
        ?? throw new InvalidOperationException("Set AZURE_SEARCH_ENDPOINT.");
    var indexName = Environment.GetEnvironmentVariable("AZURE_SEARCH_INDEX_NAME") ?? "rag-documents";
    var openAiEndpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
        ?? throw new InvalidOperationException("Set AZURE_OPENAI_ENDPOINT for embeddings.");
    var embeddingDeployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_EMBEDDING_DEPLOYMENT")
        ?? throw new InvalidOperationException("Set AZURE_OPENAI_EMBEDDING_DEPLOYMENT.");

    var folderPath = Environment.GetEnvironmentVariable("DATA_FOLDER_PATH")
        ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "data", "sample_docs"));

    if (!Directory.Exists(folderPath))
        throw new DirectoryNotFoundException($"DATA_FOLDER_PATH not found: {folderPath}");

    var credential = new DefaultAzureCredential();
    var openAiClient = new AzureOpenAIClient(new Uri(openAiEndpoint), credential);
    var embeddingClient = openAiClient.GetEmbeddingClient(embeddingDeployment);
    var searchClient = new SearchClient(new Uri(searchEndpoint), indexName, credential);

    var textFiles = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.AllDirectories)
        .Where(p => p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        .ToList();

    if (textFiles.Count == 0)
    {
        Console.WriteLine($"No .txt or .md files under {folderPath}.");
        return;
    }

    var batch = IndexDocumentsBatch.Create<SearchDocument>();
    foreach (var path in textFiles)
    {
        var content = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        var title = Path.GetFileNameWithoutExtension(path);
        var id = StableIdFromPath(path, folderPath);

        var embedding = await embeddingClient.GenerateEmbeddingAsync(content).ConfigureAwait(false);
        var vector = embedding.Value.ToFloats().ToArray();

        var doc = new SearchDocument
        {
            ["id"] = id,
            ["title"] = title,
            ["content"] = content,
            ["filepath"] = Path.GetRelativePath(folderPath, path),
            ["contentVector"] = vector,
        };
        batch.Actions.Add(IndexDocumentsAction.MergeOrUpload(doc));
        Console.WriteLine($"Prepared: {id}");
    }

    await searchClient.IndexDocumentsAsync(batch).ConfigureAwait(false);
    Console.WriteLine($"Indexed {textFiles.Count} document(s) into '{indexName}'.");
}

static string StableIdFromPath(string filePath, string rootFolder)
{
    var rel = Path.GetRelativePath(rootFolder, filePath);
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rel));
    return Convert.ToHexString(hash).ToLowerInvariant();
}
