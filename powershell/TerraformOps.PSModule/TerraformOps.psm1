#Requires -Version 7.2

<#
.SYNOPSIS
    TerraformOps.PSModule — PowerShell automation for Terraform workflows.

.DESCRIPTION
    Wraps Terraform CLI operations with PowerShell-friendly functions:
    init, validate, plan, apply, workspace management, state operations,
    and CI/CD pipeline integration helpers.

.AUTHOR
    Tebogo Maruping
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

<#
.SYNOPSIS
    Runs a full Terraform workflow: init → validate → plan → (optional) apply.

.PARAMETER WorkingDirectory
    Path to the Terraform configuration directory.

.PARAMETER Environment
    Target environment workspace (dev, staging, production).

.PARAMETER AutoApply
    If specified, applies the plan without interactive confirmation.

.PARAMETER VarFile
    Path to a .tfvars file.

.EXAMPLE
    Invoke-TerraformWorkflow -WorkingDirectory './environments/dev' -Environment dev
    Invoke-TerraformWorkflow -WorkingDirectory './environments/production' -Environment production -AutoApply
#>
function Invoke-TerraformWorkflow {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)]
        [ValidateScript({ Test-Path $_ -PathType Container })]
        [string] $WorkingDirectory,

        [Parameter(Mandatory)]
        [ValidateSet('dev','staging','production')]
        [string] $Environment,

        [switch] $AutoApply,
        [switch] $Destroy,
        [string] $VarFile,
        [string] $PlanOutputFile = 'tfplan',
        [hashtable] $VarOverrides = @{}
    )

    $originalLocation = Get-Location
    try {
        Set-Location $WorkingDirectory
        Write-Host "`n[TerraformOps] Starting Terraform workflow for: $Environment" -ForegroundColor Cyan
        Write-Host "[TerraformOps] Working directory: $WorkingDirectory`n" -ForegroundColor Gray

        # ── Step 1: Init ──────────────────────────────────────
        Write-Host "[ 1/4 ] terraform init..." -ForegroundColor Yellow
        $init = Invoke-TerraformCommand 'init -no-color -upgrade'
        if ($init.ExitCode -ne 0) { throw "terraform init failed:`n$($init.Stderr)" }
        Write-Host "        ✓ Init successful" -ForegroundColor Green

        # ── Step 2: Workspace ─────────────────────────────────
        Write-Host "[ 2/4 ] Selecting workspace: $Environment..." -ForegroundColor Yellow
        Select-TerraformWorkspace -Name $Environment -CreateIfNotExists
        Write-Host "        ✓ Workspace: $Environment" -ForegroundColor Green

        # ── Step 3: Plan ──────────────────────────────────────
        Write-Host "[ 3/4 ] terraform plan..." -ForegroundColor Yellow
        $planArgs = "plan -no-color -out=$PlanOutputFile"
        if ($VarFile)  { $planArgs += " -var-file=`"$VarFile`"" }
        if ($Destroy)  { $planArgs += " -destroy" }
        foreach ($key in $VarOverrides.Keys) { $planArgs += " -var `"$key=$($VarOverrides[$key])`"" }

        $plan = Invoke-TerraformCommand $planArgs
        if ($plan.ExitCode -ne 0) { throw "terraform plan failed:`n$($plan.Stderr)" }

        $hasChanges = $plan.Stdout -notmatch 'No changes\.'
        if (-not $hasChanges) {
            Write-Host "        ✓ No changes detected — infrastructure is up to date." -ForegroundColor Green
            return
        }
        Write-Host "        ✓ Plan generated: $PlanOutputFile" -ForegroundColor Green

        # ── Step 4: Apply (optional) ──────────────────────────
        if ($AutoApply) {
            Write-Host "[ 4/4 ] terraform apply (auto-approve)..." -ForegroundColor Yellow
            if ($PSCmdlet.ShouldProcess($Environment, 'terraform apply')) {
                $apply = Invoke-TerraformCommand "apply -no-color -auto-approve $PlanOutputFile"
                if ($apply.ExitCode -ne 0) { throw "terraform apply failed:`n$($apply.Stderr)" }
                Write-Host "        ✓ Apply successful!" -ForegroundColor Green
            }
        } else {
            Write-Host "[ 4/4 ] Plan saved to '$PlanOutputFile'. Review and run:" -ForegroundColor Cyan
            Write-Host "        terraform apply $PlanOutputFile" -ForegroundColor White
        }

        Write-Host "`n[TerraformOps] Workflow complete for: $Environment`n" -ForegroundColor Cyan
    }
    finally {
        Set-Location $originalLocation
    }
}

<#
.SYNOPSIS
    Selects a Terraform workspace, creating it if it doesn't exist.

.EXAMPLE
    Select-TerraformWorkspace -Name 'production'
#>
function Select-TerraformWorkspace {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $Name,
        [switch] $CreateIfNotExists
    )

    $list = Invoke-TerraformCommand 'workspace list'
    $workspaces = $list.Stdout -split "`n" | ForEach-Object { $_.Trim().TrimStart('*').Trim() } | Where-Object { $_ }

    if ($workspaces -notcontains $Name) {
        if ($CreateIfNotExists) {
            Invoke-TerraformCommand "workspace new $Name" | Out-Null
        } else {
            throw "Workspace '$Name' does not exist."
        }
    } else {
        Invoke-TerraformCommand "workspace select $Name" | Out-Null
    }
}

<#
.SYNOPSIS
    Gets Terraform output values as a PowerShell hashtable.

.EXAMPLE
    $outputs = Get-TerraformOutputs -WorkingDirectory './environments/dev'
    $outputs.resource_group_name
#>
function Get-TerraformOutputs {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $WorkingDirectory
    )

    $original = Get-Location
    try {
        Set-Location $WorkingDirectory
        $result = Invoke-TerraformCommand 'output -json'
        if ($result.ExitCode -ne 0) { throw "terraform output failed: $($result.Stderr)" }
        $json = $result.Stdout | ConvertFrom-Json -AsHashtable

        # Flatten — return just the values not the full output objects
        $outputs = @{}
        foreach ($key in $json.Keys) {
            $outputs[$key] = $json[$key].value
        }
        return $outputs
    }
    finally { Set-Location $original }
}

<#
.SYNOPSIS
    Validates all Terraform modules in a directory recursively.

.EXAMPLE
    Test-TerraformModules -RootDirectory './modules'
#>
function Test-TerraformModules {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $RootDirectory
    )

    $tfDirs = Get-ChildItem -Path $RootDirectory -Recurse -Filter '*.tf' |
        Select-Object -ExpandProperty DirectoryName -Unique

    $results = foreach ($dir in $tfDirs) {
        Set-Location $dir
        $init     = Invoke-TerraformCommand 'init -backend=false -no-color'
        $validate = Invoke-TerraformCommand 'validate -no-color'

        [PSCustomObject]@{
            Directory = $dir
            InitOK    = $init.ExitCode -eq 0
            ValidOK   = $validate.ExitCode -eq 0
            Error     = if ($validate.ExitCode -ne 0) { $validate.Stderr } else { $null }
        }
    }

    $results | Format-Table -AutoSize
    if ($results | Where-Object { -not $_.ValidOK }) {
        throw "One or more Terraform modules failed validation."
    }
}

# ── Internal helper ───────────────────────────────────────────
function Invoke-TerraformCommand {
    param([string] $Arguments)

    $pinfo             = [System.Diagnostics.ProcessStartInfo]::new('terraform', $Arguments)
    $pinfo.UseShellExecute        = $false
    $pinfo.RedirectStandardOutput = $true
    $pinfo.RedirectStandardError  = $true

    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $pinfo
    $process.Start() | Out-Null
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()

    [PSCustomObject]@{ ExitCode = $process.ExitCode; Stdout = $stdout; Stderr = $stderr }
}

Write-Verbose "TerraformOps.PSModule v1.0.0 loaded."
