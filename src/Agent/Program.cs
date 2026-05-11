using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using DotNetEnv;
using OpenAI.Responses;

static void TryLoadLocalEnv()
{
    var path = Path.Combine(Directory.GetCurrentDirectory(), ".env");
    if (File.Exists(path))
        Env.Load(path);
}

TryLoadLocalEnv();

var projectEndpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT")
    ?? throw new InvalidOperationException("Set FOUNDRY_PROJECT_ENDPOINT.");
var modelDeploymentName = Environment.GetEnvironmentVariable("FOUNDRY_MODEL_NAME")
    ?? throw new InvalidOperationException("Set FOUNDRY_MODEL_NAME (chat deployment name in your project).");
var agentName = Environment.GetEnvironmentVariable("FOUNDRY_AGENT_NAME") ?? "rag-agent";

var mcpUriStr = Environment.GetEnvironmentVariable("MCP_SERVER_URI");
var mcpLabel = Environment.GetEnvironmentVariable("MCP_SERVER_LABEL") ?? "tools";

var credential = new DefaultAzureCredential();
var projectClient = new AIProjectClient(new Uri(projectEndpoint), credential);

DeclarativeAgentDefinition agentDefinition = new(model: modelDeploymentName)
{
    Instructions =
        "You are an agentic RAG assistant. Use available tools when they help answer the user. " +
        "Ground answers in retrieved facts when using search or MCP-backed data.",
};

if (!string.IsNullOrWhiteSpace(mcpUriStr))
{
    var mcpUri = new Uri(mcpUriStr);
    agentDefinition.Tools.Add(ResponseTool.CreateMcpTool(
        serverLabel: mcpLabel,
        serverUri: mcpUri,
        toolCallApprovalPolicy: new McpToolCallApprovalPolicy(GlobalMcpToolCallApprovalPolicy.AlwaysRequireApproval)));
    Console.WriteLine($"MCP tool enabled: {mcpLabel} -> {mcpUri}");
}

ProjectsAgentVersionCreationOptions creationOptions = new(agentDefinition);
ProjectsAgentVersion agentVersion = await projectClient.AgentAdministrationClient
    .CreateAgentVersionAsync(agentName, creationOptions, null, CancellationToken.None)
    .ConfigureAwait(false);

Console.WriteLine($"Agent '{agentVersion.Name}' version '{agentVersion.Version}' created.");

var userMessage = Environment.GetEnvironmentVariable("AGENT_PROMPT")
    ?? "Summarize what you can do and which tools you have.";

ProjectResponsesClient responseClient = projectClient.ProjectOpenAIClient.GetProjectResponsesClientForAgent(agentVersion.Name);

CreateResponseOptions? nextResponseOptions = new()
{
    InputItems = { ResponseItem.CreateUserMessageItem(userMessage) },
};

ResponseResult? latestResponse = null;
while (nextResponseOptions is not null)
{
    latestResponse = await responseClient.CreateResponseAsync(nextResponseOptions).ConfigureAwait(false);
    nextResponseOptions = null;

    foreach (ResponseItem responseItem in latestResponse.OutputItems)
    {
        if (responseItem is McpToolCallApprovalRequestItem mcpToolCall)
        {
            nextResponseOptions = new CreateResponseOptions { PreviousResponseId = latestResponse.Id };
            var approve = string.Equals(mcpToolCall.ServerLabel, mcpLabel, StringComparison.Ordinal);
            Console.WriteLine(approve ? $"Approving MCP: {mcpToolCall.ServerLabel}" : $"Rejecting MCP: {mcpToolCall.ServerLabel}");
            nextResponseOptions.InputItems.Add(
                ResponseItem.CreateMcpApprovalResponseItem(approvalRequestId: mcpToolCall.Id, approved: approve));
        }
    }
}

Console.WriteLine(latestResponse?.GetOutputText() ?? "(no output)");

var deleteAfter = Environment.GetEnvironmentVariable("AGENT_DELETE_AFTER_RUN");
if (string.Equals(deleteAfter, "1", StringComparison.Ordinal) ||
    string.Equals(deleteAfter, "true", StringComparison.OrdinalIgnoreCase))
{
    await projectClient.AgentAdministrationClient
        .DeleteAgentVersionAsync(agentName: agentVersion.Name, agentVersion: agentVersion.Version)
        .ConfigureAwait(false);
    Console.WriteLine("Agent version deleted (AGENT_DELETE_AFTER_RUN).");
}
