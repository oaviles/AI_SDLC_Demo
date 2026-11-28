$ErrorActionPreference = "Stop"
$deploymentScript = Join-Path $PSScriptRoot "..\deploy-foundry-agent.ps1"

# Functions substitute native commands so no Azure login or deployment occurs.
function az {
    $global:AndersTestCalls.Add("az $($args -join ' ')")
    $global:LASTEXITCODE = if ($args[0] -eq "account") {
        $global:AndersTestScenario.AccountExit
    } else {
        $global:AndersTestScenario.LoginExit
    }
}

function dotnet {
    $global:AndersTestCalls.Add("dotnet")
    $global:LASTEXITCODE = $global:AndersTestScenario.DeployExit
}

$scenarios = @(
    @{ AccountExit = 0; LoginExit = 0; DeployExit = 0; Failure = $null; Calls = "az account show,dotnet" },
    @{ AccountExit = 1; LoginExit = 0; DeployExit = 0; Failure = $null; Calls = "az account show,az login,dotnet" },
    @{ AccountExit = 1; LoginExit = 7; DeployExit = 0; Failure = "Azure CLI login failed (exit code 7)."; Calls = "az account show,az login" },
    @{ AccountExit = 0; LoginExit = 0; DeployExit = 9; Failure = "Agent deployment failed (exit code 9)."; Calls = "az account show,dotnet" }
)

try {
    foreach ($scenario in $scenarios) {
        $global:AndersTestScenario = $scenario
        $global:AndersTestCalls = [System.Collections.Generic.List[string]]::new()
        $failure = $null
        try {
            & $deploymentScript `
                -FoundryProjectEndpoint "https://example.services.ai.azure.com/api/projects/demo" `
                -FoundryModelDeploymentName "gpt-4.1"
        } catch {
            $failure = $_.Exception.Message
        }

        if ($failure -ne $scenario.Failure) {
            throw "Expected failure '$($scenario.Failure)', received '$failure'."
        }
        if (($global:AndersTestCalls -join ",") -ne $scenario.Calls) {
            throw "Unexpected command sequence: $($global:AndersTestCalls -join ',')."
        }
    }
    $global:LASTEXITCODE = 0
    Write-Host "Passed 4 deployment-script scenarios (no Azure access)."
} finally {
    Remove-Variable AndersTestScenario, AndersTestCalls -Scope Global -ErrorAction SilentlyContinue
}
