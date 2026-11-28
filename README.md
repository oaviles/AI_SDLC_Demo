# Anders .NET Agent on Microsoft Foundry

A minimal C# console application that creates and runs an AI agent hosted in **Azure AI Foundry** using the [Microsoft Agent Framework](https://github.com/microsoft/agents).

## Features

| Feature | Details |
|---|---|
| Agent hosting | Azure AI Foundry (server-side agent) |
| Auth | `DefaultAzureCredential` (passwordless) |
| Multi-turn chat | Agent session retained across turns |
| Streaming | `RunStreamingAsync` for real-time output |
| Deployment mode | `dotnet run -- deploy` leaves the agent in Foundry |
| Verification mode | `dotnet run -- verify` checks an existing agent without creating or modifying it |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- An **Azure AI Foundry** project with a model deployment (e.g. `gpt-4.1`)
- Azure CLI (`az login`) **or** any credential supported by `DefaultAzureCredential`

## Quick Start

### 1. Configure your endpoint

Edit [appsettings.json](appsettings.json):

```json
{
  "Foundry": {
    "ProjectEndpoint": "https://<your-hub>.services.ai.azure.com/api/projects/<your-project>",
    "ModelDeployment": "gpt-4.1",
    "AgentName": "AndersAgent"
  }
}
```

You can find your **Project Endpoint** in the Azure AI Foundry portal under  
**Project → Overview → Project details → API endpoint**.

Alternatively, set environment variables to override `appsettings.json`:

```powershell
$env:Foundry__ProjectEndpoint = "https://..."
$env:Foundry__ModelDeployment = "gpt-4.1"
$env:Foundry__AgentName = "AndersAgent"
```

### 2. Authenticate

```powershell
az login

az login --use-device-code

```

`DefaultAzureCredential` will use your `az login` session locally and Managed Identity in Azure.

### 3. Run

```powershell
# Run from the repository root.
dotnet run
```

Deploy-only mode:

```powershell
dotnet run -- deploy
```

Read-only verification:

```powershell
dotnet run -- verify
```

Verification requires a valid HTTPS project endpoint and agent name (default
`AndersAgent`), but no model setting. It checks existence and access, not response
quality or model health. Missing agents, invalid configuration, and service errors
fail with a nonzero exit. Endpoint URLs must not contain credentials, query strings,
fragments, or unresolved placeholders.

Example session:

```
Creating agent 'AndersAgent' on Azure AI Foundry...
Agent created. Starting multi-turn conversation (type 'quit' to exit).

You: Hello, how can you help me?
Agent: I'm an analytical AI agent specialized in reading, understanding, and extracting insights from provided information. I can help you analyze data and information.

You: Can you summarize this text for me?
Agent: Of course! Please provide the text you'd like me to summarize.

You: quit
Session ended. Agent was not deleted.
```

## Project Structure

```
AI_SDLC_Demo/
├── ms_foundry_agent.csproj   # NuGet references
├── Program.cs                 # Agent creation, read-only verification, conversation loop
├── appsettings.json           # Foundry endpoint & model deployment name
├── tests/MsFoundryAgent.Tests/ # Offline routing and failure regression tests
├── .github/workflows/deploy-agent.yml # PR validation and manual deployment
└── README.md
```

## Key Packages

| Package | Purpose |
|---|---|
| `Azure.AI.Projects` | `AIProjectClient` — create/retrieve Foundry agents |
| `Azure.Identity` | `DefaultAzureCredential` — passwordless auth |
| `Microsoft.Agents.AI.AzureAI` | `FoundryAgent`, streaming, Foundry integration |
| `Microsoft.Extensions.AI` | `AIFunctionFactory` — function/tool registration |

## Extending the Agent

### Add a new tool

No tools are registered today. The following is an illustrative extension, not a
live stock-price integration:

```csharp
[Description("Get the stock price for a ticker symbol.")]
public static decimal GetStockPrice(
    [Description("Stock ticker symbol, e.g. 'MSFT'")] string ticker)
{
    // call your real API here
    return 420.42m;
}

// Register it when creating the agent:
tools: [AIFunctionFactory.Create(GetStockPrice)]
```

## Bash Deployment Script

The repository includes [deploy-foundry-agent.sh](deploy-foundry-agent.sh) for Git Bash, WSL, or Cloud Shell.

Required environment variables:

```bash
export FOUNDRY_PROJECT_ENDPOINT="https://<resource>.services.ai.azure.com/api/projects/<project-name>"
export FOUNDRY_MODEL_DEPLOYMENT_NAME="gpt-4.1"
```

Optional environment variables:

```bash
export FOUNDRY_AGENT_NAME="AndersAgent"
export FOUNDRY_AGENT_INSTRUCTIONS="You are an analytical AI agent specialized in reading, understanding, and extracting insights from provided information."
```

Run the deployment:

```bash
./deploy-foundry-agent.sh
```

The script:

1. Verifies `az` and `dotnet` are installed.
2. Ensures you're signed in with `az login`.
3. Maps the bash environment variables into the app's .NET configuration keys.
4. Calls `dotnet run -- deploy` to create the agent in Azure AI Foundry and leave it deployed.

## PowerShell Deployment Script

The repository includes [deploy-foundry-agent.ps1](deploy-foundry-agent.ps1) for native PowerShell deployment on Windows.

Using environment variables:

```powershell
$env:FOUNDRY_PROJECT_ENDPOINT = "https://<resource>.services.ai.azure.com/api/projects/<project-name>"
$env:FOUNDRY_MODEL_DEPLOYMENT_NAME = "gpt-4.1"
./deploy-foundry-agent.ps1
```

Using explicit parameters:

```powershell
./deploy-foundry-agent.ps1 `
  -FoundryProjectEndpoint "https://<resource>.services.ai.azure.com/api/projects/<project-name>" `
  -FoundryModelDeploymentName "gpt-4.1" `
  -FoundryAgentName "AndersAgent"
```

Optional parameters:

1. `-FoundryAgentName`
2. `-FoundryAgentInstructions`
3. `-ProjectFile` (defaults to `ms_foundry_agent.csproj` beside the script)

Both scripts stop on authentication/deployment failures. Configuration is loaded
from the executable's copied `appsettings.json`, then environment overrides.

## Build, Tests, and GitHub Actions

```powershell
dotnet build ms_foundry_agent_v2.sln --configuration Release
dotnet test ms_foundry_agent_v2.sln --configuration Release --no-build
pwsh -NoProfile -File .\tests\DeploymentScript.Tests.ps1
```

Tests run offline with substituted agent operations; they do not prove live SDK
or Azure connectivity. The application excludes nested test sources from compilation.

[deploy-agent.yml](.github/workflows/deploy-agent.yml) restores, builds, and tests
pull requests without Azure credentials. Manual `workflow_dispatch` runs the same
validation before the existing Bash deployment script. PRs never run deployment.

Deployment uses the `AZURE_CREDENTIALS` and `FOUNDRY_PROJECT_ENDPOINT` repository
secrets and `FOUNDRY_MODEL_DEPLOYMENT_NAME` variable. The current login uses a
service-principal secret, not OIDC. See [DEPLOYMENT_GUIDE.md](DEPLOYMENT_GUIDE.md)
and [SERVICE_PRINCIPAL_PERMISSIONS_GUIDE.md](SERVICE_PRINCIPAL_PERMISSIONS_GUIDE.md).

## Deploying to Azure

The existing scripts register the server-side agent in an existing Foundry project;
they do not provision Azure resources or host this console application. To host
the console application separately (not configured in this repository):

1. Build and publish:
   ```powershell
   dotnet publish -c Release -o ./publish
   ```
2. Containerise with a `Dockerfile` or use `azd` for a full IaC deploy.
3. Assign a **Managed Identity** to your Azure resource and grant it the  
  **Azure AI Developer** role on your AI Foundry project — no secrets needed.
