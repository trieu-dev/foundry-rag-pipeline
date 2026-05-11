# Foundry RAG pipeline (.NET)

Agentic RAG sample for **Azure AI Search** plus **Microsoft Foundry** (Azure AI Foundry project), implemented in **C#** on **.NET 10**. The layout mirrors a Python-style repo (`data/`, `notebooks/`, `infra/`) while the runnable code lives under `src/` as three small console apps. Open **`FoundryRagPipeline.slnx`** in your IDE (or run `dotnet build` from the repo root). The solution currently includes **IndexSetup** only; **`KnowledgeBase`** and **`Agent`** are added in follow-up PRs—see **`docs/stacked-prs.md`**.

## Layout

| Path | Role |
|------|------|
| `src/IndexSetup` | Creates (or updates) a vector-capable **Azure AI Search** index; optionally registers that index as a **Foundry project index** so the project treats it as a knowledge source. |
| `src/KnowledgeBase` | **`KB_MODE=index`** (default): reads `.txt` / `.md` from `data/sample_docs`, calls **Azure OpenAI** embeddings, uploads documents to the search index. **`KB_MODE=dataset`**: uploads a folder into a **Foundry dataset** via the project `Datasets` API. |
| `src/Agent` | Creates a **declarative Foundry agent** with optional **remote MCP** tool wiring, then runs a single **Responses** turn (with MCP approval handling when configured). |
| `infra/main.bicep` | Minimal **Azure AI Search** service for dev/test. Foundry projects are typically created in the portal or separate automation. |
| `notebooks/` | Reserved for experiments (Polyglot, Python, etc.). |
| `requirements.txt` | Placeholder for optional Python notebook dependencies; NuGet is authoritative for the apps. |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (templates on this machine targeted `net10.0`).
- Azure subscription.
- **Azure AI Search** service and RBAC (recommended) or key-based access compatible with your credential flow.
- **Azure OpenAI** resource with an **embedding** deployment (for `KnowledgeBase` index mode) and a **chat** deployment in your **Foundry** project (for `Agent`).
- **Foundry project** with `FOUNDRY_PROJECT_ENDPOINT` from the project overview (see [Azure AI Projects client for .NET](https://learn.microsoft.com/dotnet/api/overview/azure/ai.projects-readme)).

Authentication uses `DefaultAzureCredential` everywhere: sign in with the Azure CLI (`az login`) or Visual Studio / VS Code credentials, and ensure your user or workload identity has **Search Index Contributor** (or equivalent) on the search service and access to the Foundry project.

## Configuration

Copy `.env.example` to `.env` in the repo root (or set the same variables in your environment). The apps load `.env` from the **current working directory** when present (`DotNetEnv`).

Minimal flow:

1. Set `AZURE_SEARCH_*`, `AZURE_OPENAI_*`, and `FOUNDRY_*` variables from `.env.example`.
2. Run **IndexSetup** once to create the index schema.
3. Run **KnowledgeBase** to ingest sample documents.
4. Run **Agent** to register the sample agent and execute a prompt.

Commands (from repo root):

```powershell
dotnet run --project src/IndexSetup
dotnet run --project src/KnowledgeBase
dotnet run --project src/Agent
```

### Vector dimensions

`AZURE_SEARCH_VECTOR_DIMENSIONS` must match your embedding model (for example **1536** for many `text-embedding-3-small` configurations). Recreate or update the index if you change embedding models.

### Foundry project index (optional)

If `FOUNDRY_PROJECT_ENDPOINT`, `AI_SEARCH_CONNECTION_NAME`, and `PROJECT_INDEX_NAME` are set, **IndexSetup** also calls `AIProjectClient.Indexes.CreateOrUpdate` with an `AzureAISearchIndex` so the corpus appears under the project’s index/knowledge configuration. The connection name must match a **connected Azure AI Search** resource in the Foundry **Management Center**.

### MCP tools (optional)

Set `MCP_SERVER_URI` (and optionally `MCP_SERVER_LABEL`) to attach a remote MCP server to the agent, following the pattern in [Sample19_MCP.md](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/ai/Azure.AI.Extensions.OpenAI/samples/Sample19_MCP.md). The sample approves tool calls that match `MCP_SERVER_LABEL`. OpenAI **experimental** surface warnings are suppressed as `OPENAI001` in the Agent project file because the underlying APIs are marked preview.

## Infra

Example deployment of search only:

```powershell
az deployment group create --resource-group <rg> --template-file infra/main.bicep
```

Use the `searchEndpoint` output for `AZURE_SEARCH_ENDPOINT`. Prefer **Azure RBAC** (`Search Service Contributor` / data plane roles) instead of admin keys for the console apps.

## SDK notes

- [Azure.Search.Documents](https://www.nuget.org/packages/Azure.Search.Documents) for index and document operations.
- [Azure.AI.Projects](https://www.nuget.org/packages/Azure.AI.Projects) (beta) for Foundry project data plane: agents, datasets, project indexes.
- [Azure.AI.OpenAI](https://www.nuget.org/packages/Azure.AI.OpenAI) for embeddings in `KnowledgeBase`.

API versions and preview status change frequently; pin package versions intentionally when you approach production.

## Mapping from the Python-style layout

| Original idea | This repo |
|---------------|-----------|
| `src/index_setup.py` | `src/IndexSetup` |
| `src/knowledge_base.py` | `src/KnowledgeBase` |
| `src/agent.py` | `src/Agent` |

## License

Add your preferred license for your organization.
