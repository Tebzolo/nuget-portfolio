# NuGet & PowerShell Package Portfolio 📦

![NuGet](https://img.shields.io/badge/NuGet-004880?style=flat-square&logo=nuget&logoColor=white)
![PowerShell](https://img.shields.io/badge/PowerShell-5391FE?style=flat-square&logo=powershell&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_8-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![Azure](https://img.shields.io/badge/Microsoft_Azure-0078D4?style=flat-square&logo=microsoft-azure&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green?style=flat-square)
![CI](https://img.shields.io/github/actions/workflow/status/tebzolo/nuget-portfolio/nuget-publish.yml?style=flat-square&label=CI%2FCD)

A portfolio of production-ready **NuGet packages** and **PowerShell modules** for Azure cloud operations, DevOps automation, and Infrastructure as Code tooling.

Built by **Tebogo Maruping** — Azure Solutions Architect Expert (AZ-305) | Azure DevOps Engineer Expert (AZ-400) | CISSP.

---

## 📦 Packages

### C# / .NET NuGet Packages

| Package | Version | Description |
|---------|---------|-------------|
| `CloudOps.Core` | 1.0.0 | Shared core — retry policies, Azure auth, resource tagging, logging helpers |
| `AzureDevOps.Tools` | 1.0.0 | Azure DevOps automation — pipelines, work items, build monitoring |
| `TerraformHelper` | 1.0.0 | Terraform CLI wrapper — init, plan, apply, workspace, outputs |

### PowerShell Modules (PSGallery)

| Module | Version | Description |
|--------|---------|-------------|
| `AzureOps.PSModule` | 1.0.0 | Azure operations — tagging, VM lifecycle, AKS, Key Vault, cost reporting |
| `TerraformOps.PSModule` | 1.0.0 | Terraform workflow automation for PowerShell |

---

## 🗂️ Repository Structure

```
nuget-portfolio/
├── src/
│   ├── CloudOps.Core/              # Shared base library
│   │   ├── Authentication/         # AzureCredentialFactory
│   │   ├── Resilience/             # AzureRetryPolicy (Polly)
│   │   └── Tagging/                # AzureTagBuilder
│   ├── AzureDevOps.Tools/          # Azure DevOps automation
│   │   ├── Pipelines/              # PipelineClient
│   │   └── WorkItems/              # WorkItemManager
│   └── TerraformHelper/            # Terraform CLI wrapper
│       ├── TerraformRunner.cs      # Core runner
│       └── WorkspaceManager.cs     # Workspace operations
├── powershell/
│   ├── AzureOps.PSModule/          # Azure PowerShell module
│   └── TerraformOps.PSModule/      # Terraform PowerShell module
├── tests/
│   ├── AzureDevOps.Tools.Tests/    # xUnit tests
│   └── TerraformHelper.Tests/      # xUnit tests
├── samples/                        # Usage examples
├── .github/workflows/
│   └── nuget-publish.yml           # Build → Test → Pack → Publish
└── NuGetPortfolio.sln
```

---

## 🚀 Installation

### NuGet Packages (.NET)
```bash
# Core library
dotnet add package CloudOps.Core

# Azure DevOps automation
dotnet add package AzureDevOps.Tools

# Terraform wrapper
dotnet add package TerraformHelper
```

### PowerShell Modules
```powershell
# Azure operations module
Install-Module -Name AzureOps.PSModule -Scope CurrentUser

# Terraform automation
Install-Module -Name TerraformOps.PSModule -Scope CurrentUser
```

---

## 📖 Usage Examples

### CloudOps.Core — Retry Policy
```csharp
using CloudOps.Core.Resilience;

var policy = AzureRetryPolicy.CreateExponentialBackoff(maxRetries: 3, logger: logger);
await policy.ExecuteAsync(async () =>
{
    // Azure API call that may be throttled
    var response = await httpClient.GetAsync("https://management.azure.com/...");
    response.EnsureSuccessStatusCode();
});
```

### CloudOps.Core — Resource Tagging
```csharp
using CloudOps.Core.Tagging;

var tags = new AzureTagBuilder()
    .WithEnvironment("production")
    .WithOwner("platform-team")
    .WithCostCentre("IT-001")
    .WithProject("LMS")
    .WithManagedBy("Terraform")
    .WithDataClassification(DataClassification.Confidential)
    .WithCreatedDate()
    .Build();

// tags = { "Environment": "production", "Owner": "platform-team", ... }
```

### AzureDevOps.Tools — Trigger a Pipeline
```csharp
using AzureDevOps.Tools.Pipelines;

var client = new PipelineClient(
    organizationUrl: "https://dev.azure.com/myorg",
    project: "MyProject",
    personalAccessToken: Environment.GetEnvironmentVariable("ADO_PAT")!);

// Trigger pipeline
var build = await client.TriggerPipelineAsync(
    pipelineId: 42,
    sourceBranch: "refs/heads/main",
    parameters: new Dictionary<string, string> { ["environment"] = "staging" });

// Wait for completion
var result = await client.WaitForBuildAsync(build.Id);
Console.WriteLine($"Build {result.Id} — {result.Result}");
```

### TerraformHelper — Run Terraform Plan
```csharp
using TerraformHelper;

var runner = new TerraformRunner(
    workingDirectory: "./environments/production",
    logger: loggerFactory.CreateLogger<TerraformRunner>());

await runner.InitAsync();
var plan = await runner.PlanAsync("tfplan.out");

if (plan.HasChanges)
{
    Console.WriteLine("Changes detected — awaiting approval...");
    // Gate: human review before apply
    await runner.ApplyAsync("tfplan.out");
}
```

### AzureOps PowerShell — Tag Resources
```powershell
Import-Module AzureOps.PSModule

# Tag all resources in a resource group
Get-AzResource -ResourceGroupName 'dev-rg' |
    Set-AzResourceTags -Environment dev -Owner 'platform-team' -CostCentre 'IT-001' -Project 'MyApp' -MergeExisting

# Find untagged resources
Get-AzUntaggedResources -RequiredTags 'Environment','Owner','CostCentre'
```

### AzureOps PowerShell — Cost Optimisation
```powershell
# Find orphaned resources wasting money
$orphans = Get-AzOrphanedResources
$orphans.UnattachedDisks    # Disks not attached to any VM
$orphans.UnusedPublicIPs    # Public IPs not assigned to anything
$orphans.EmptyResourceGroups # Empty resource groups still costing

# Stop dev VMs overnight
Stop-AzVMSchedule -ResourceGroupName 'dev-rg' -EnvironmentTag 'dev' -WhatIf
```

### TerraformOps PowerShell — Full Workflow
```powershell
Import-Module TerraformOps.PSModule

# Run full init → plan workflow (no auto-apply)
Invoke-TerraformWorkflow -WorkingDirectory './environments/dev' -Environment dev

# Run with auto-apply for automation
Invoke-TerraformWorkflow -WorkingDirectory './environments/staging' -Environment staging -AutoApply

# Get infrastructure outputs
$outputs = Get-TerraformOutputs -WorkingDirectory './environments/production'
Write-Host "AKS cluster: $($outputs.aks_cluster_name)"
```

---

## ⚙️ CI/CD Pipeline

The GitHub Actions pipeline automates the full package lifecycle:

```
Push to main / PR
        │
        ▼
dotnet restore + build     ← Dependency restore
        │
        ▼
dotnet test                ← Unit tests + code coverage
        │
        ▼
Vulnerability scan         ← Check for CVEs in dependencies
        │
        ▼
dotnet pack                ← Create .nupkg files
        │
        ▼
Upload artifacts           ← Store packages as pipeline artifacts
        │
        ▼  (on git tag v*.*.* only)
Push to NuGet.org          ← Publish C# packages
        │
        ▼
Publish-Module PSGallery   ← Publish PowerShell modules
```

---

## 🔒 Secrets Required

| Secret | Used For |
|--------|---------|
| `NUGET_API_KEY` | Publishing to NuGet.org |
| `PSGALLERY_API_KEY` | Publishing to PowerShell Gallery |
| `CODECOV_TOKEN` | Uploading code coverage reports |

---

## 🏅 About the Author

**Tebogo Maruping**
Senior Systems Engineer | Azure Cloud Architect | DevOps Specialist

- 🔗 [LinkedIn](https://www.linkedin.com/in/tebogo-maruping-%E2%84%A2-9831351a/)
- 🐙 [GitHub](https://github.com/tebzolo)

**Certifications:** `AZ-305` `AZ-400` `AZ-500` `SC-100` `AI-102` `AB-100` `CISSP`

---

## 📄 License

MIT License — free to use, fork, and adapt with attribution.
