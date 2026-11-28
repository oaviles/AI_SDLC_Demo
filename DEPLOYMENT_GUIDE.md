# Azure AI Foundry Agent Deployment Guide

This guide shows how to deploy `AndersAgent` to an existing Microsoft Foundry project using either:

1. PowerShell script: `deploy-foundry-agent.ps1`
2. Bash script: `deploy-foundry-agent.sh`

## Prerequisites

1. Azure subscription with access to your Azure AI Foundry project.
2. `.NET 10 SDK` installed.
3. `Azure CLI` installed.
4. Signed in to Azure CLI:

```powershell
az login

az login --use-device-code
```

5. A valid Azure AI Foundry project endpoint, for example:

```text
https://<resource>.services.ai.azure.com/api/projects/<project-name>
```

6. A model deployment name available in that project, for example: `gpt-4.1`.

## Option 1: Deploy with PowerShell

Script file:

```text
deploy-foundry-agent.ps1
```

### A. Deploy using environment variables

```powershell
$env:FOUNDRY_PROJECT_ENDPOINT = "https://<resource>.services.ai.azure.com/api/projects/<project-name>"
$env:FOUNDRY_MODEL_DEPLOYMENT_NAME = "gpt-4.1"
$env:FOUNDRY_AGENT_NAME = "AndersAgent"
$env:FOUNDRY_AGENT_INSTRUCTIONS = "You are an analytical AI agent specialized in reading, understanding, and extracting insights from provided information."

./deploy-foundry-agent.ps1
```

### B. Deploy using script parameters

```powershell
./deploy-foundry-agent.ps1 `
  -FoundryProjectEndpoint "https://<resource>.services.ai.azure.com/api/projects/<project-name>" `
  -FoundryModelDeploymentName "gpt-4.1" `
  -FoundryAgentName "AndersAgent" `
  -FoundryAgentInstructions "You are an analytical AI agent specialized in reading, understanding, and extracting insights from provided information."
```

## Option 2: Deploy with Bash

Script file:

```text
deploy-foundry-agent.sh
```

### A. Deploy from Git Bash / WSL / Cloud Shell

```bash
export FOUNDRY_PROJECT_ENDPOINT="https://<resource>.services.ai.azure.com/api/projects/<project-name>"
export FOUNDRY_MODEL_DEPLOYMENT_NAME="gpt-4.1"
export FOUNDRY_AGENT_NAME="AndersAgent"
export FOUNDRY_AGENT_INSTRUCTIONS="You are an analytical AI agent specialized in reading, understanding, and extracting insights from provided information."

./deploy-foundry-agent.sh
```

### B. Run Bash script from PowerShell using Git Bash (Windows)

```powershell
$env:FOUNDRY_PROJECT_ENDPOINT = "https://<resource>.services.ai.azure.com/api/projects/<project-name>"
$env:FOUNDRY_MODEL_DEPLOYMENT_NAME = "gpt-4.1"

& "C:\Program Files\Git\bin\bash.exe" ./deploy-foundry-agent.sh
```

## Expected successful output

You should see output similar to:

```text
Deploying agent 'AndersAgent' to Azure AI Foundry...
Creating agent 'AndersAgent' on Azure AI Foundry...
Agent 'AndersAgent' deployed successfully.
The agent was left in Azure AI Foundry and was not deleted.
```

## Verify the deployed agent from code

Run from the repository root using the same target configuration. Direct application
commands use `Foundry__*` overrides; the deployment scripts map `FOUNDRY_*` variables
only within their execution context:

```powershell
$env:Foundry__ProjectEndpoint = $env:FOUNDRY_PROJECT_ENDPOINT
$env:Foundry__AgentName = "AndersAgent"
dotnet run -- verify
```

If verification succeeds, the SDK confirms the agent can be retrieved from the
configured project. Verification does not create, modify, delete, or invoke an
agent, and does not require a model setting. The reported name comes from the
retrieved agent; no locally configured model is presented as remotely verified.
Failures result in a nonzero process exit.

This is an existence/access check, not a response-quality or full health check.
Separately invoke the deployed agent in the same project's Foundry playground
to demonstrate a live response. Default `dotnet run` creates an agent and is
not a read-only post-deploy check.

## GitHub Actions

`.github/workflows/deploy-agent.yml` validates PRs with restore, Release build,
and offline tests. No Azure credentials are required for this job.
The deployment job runs only for manual `workflow_dispatch`, after validation succeeds.

Configure the existing repository inputs:

| Input | Storage | Purpose |
|---|---|---|
| `AZURE_CREDENTIALS` | Secret | Service-principal JSON for `azure/login@v2` |
| `FOUNDRY_PROJECT_ENDPOINT` | Secret | Existing Foundry project endpoint |
| `FOUNDRY_MODEL_DEPLOYMENT_NAME` | Variable | Existing model deployment name |

The script defaults to `AndersAgent` and the existing analytical instructions.
The current workflow uses credential-based login, not OIDC. Reuse the scoped RBAC
guidance in `SERVICE_PRINCIPAL_PERMISSIONS_GUIDE.md`; do not broaden roles automatically.
The pipeline does not provision a project, model, or other Azure resources.

Choose the reviewed branch/ref when dispatching the workflow, inspect the actual
run result, then perform read-only verification and a separate live invocation.
If deployment fails during the demo, stop and create a follow-up issue with the
run URL and sanitized error evidence; never include credential values.

## Troubleshooting

1. `Missing required command: dotnet` in Bash:
Use Git Bash on Windows (`C:\Program Files\Git\bin\bash.exe`) or add .NET to the Bash PATH.

2. Agent not visible in portal but verification succeeds:
Check you are in the same Foundry project and tenant/account as your deployment endpoint.

3. Authentication errors:
Run `az login` again and confirm subscription context with:

```powershell
az account show
```

## Notes

1. `dotnet run -- deploy` creates the agent and does not delete it.
2. `dotnet run` (interactive mode) creates an agent and leaves it in Foundry when exiting.
3. Both deployment scripts stop on native command failures; PowerShell explicitly
checks `az` and `dotnet` exit codes.
4. The console loads the copied `appsettings.json` beside the executable, then
environment overrides. Replace the endpoint placeholder with a valid HTTPS URL;
credentials, query strings, and fragments are not accepted in the endpoint.
