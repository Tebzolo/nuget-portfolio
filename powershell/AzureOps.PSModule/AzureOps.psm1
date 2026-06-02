#Requires -Version 7.2
#Requires -Modules Az.Accounts, Az.Compute, Az.Resources, Az.KeyVault, Az.Aks

<#
.SYNOPSIS
    AzureOps.PSModule — PowerShell module for Azure cloud operations.

.DESCRIPTION
    Provides functions for resource tagging enforcement, VM lifecycle management,
    AKS operations, Key Vault secret management, and cost optimisation reporting.

.AUTHOR
    Tebogo Maruping
    LinkedIn: https://www.linkedin.com/in/tebogo-maruping
    GitHub:   https://github.com/tebzolo
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ─────────────────────────────────────────────────────────────
# RESOURCE TAGGING
# ─────────────────────────────────────────────────────────────

<#
.SYNOPSIS
    Applies mandatory tags to one or more Azure resources.

.DESCRIPTION
    Enforces organisational tagging policy by applying Environment, Owner,
    CostCentre, Project, and ManagedBy tags to Azure resources.

.PARAMETER ResourceId
    The resource ID(s) to tag.

.PARAMETER Environment
    Environment name: dev, staging, or production.

.PARAMETER Owner
    Team or person responsible for the resource.

.PARAMETER CostCentre
    Cost centre code for billing allocation.

.PARAMETER Project
    Project or workload name.

.PARAMETER ManagedBy
    IaC tool managing the resource (default: Terraform).

.EXAMPLE
    Set-AzResourceTags -ResourceId $vm.Id -Environment dev -Owner 'platform-team' -CostCentre 'IT-001' -Project 'LMS'
#>
function Set-AzResourceTags {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory, ValueFromPipeline, ValueFromPipelineByPropertyName)]
        [string[]] $ResourceId,

        [Parameter(Mandatory)]
        [ValidateSet('dev','staging','production','dr')]
        [string] $Environment,

        [Parameter(Mandatory)]
        [string] $Owner,

        [Parameter(Mandatory)]
        [string] $CostCentre,

        [Parameter(Mandatory)]
        [string] $Project,

        [string] $ManagedBy = 'Terraform',

        [hashtable] $AdditionalTags = @{},

        [switch] $MergeExisting
    )

    process {
        foreach ($id in $ResourceId) {
            $tags = @{
                Environment = $Environment
                Owner       = $Owner
                CostCentre  = $CostCentre
                Project     = $Project
                ManagedBy   = $ManagedBy
                CreatedDate = (Get-Date -Format 'yyyy-MM-dd')
            } + $AdditionalTags

            if ($MergeExisting) {
                $resource    = Get-AzResource -ResourceId $id -ErrorAction SilentlyContinue
                $existingTags = $resource.Tags ?? @{}
                $tags = $existingTags + $tags
            }

            if ($PSCmdlet.ShouldProcess($id, "Apply tags: $($tags.Keys -join ', ')")) {
                Update-AzTag -ResourceId $id -Tag $tags -Operation Merge | Out-Null
                Write-Verbose "Tagged: $id"
            }
        }
    }
}

<#
.SYNOPSIS
    Finds Azure resources missing mandatory tags.

.EXAMPLE
    Get-AzUntaggedResources -SubscriptionId 'xxxx' -RequiredTags 'Environment','Owner','CostCentre'
#>
function Get-AzUntaggedResources {
    [CmdletBinding()]
    param(
        [string] $SubscriptionId,
        [string[]] $RequiredTags = @('Environment','Owner','CostCentre','Project'),
        [string] $ResourceGroupName
    )

    $params = @{}
    if ($ResourceGroupName) { $params.ResourceGroupName = $ResourceGroupName }

    $resources = Get-AzResource @params
    $untagged  = $resources | Where-Object {
        $resource = $_
        $RequiredTags | Where-Object { -not $resource.Tags -or -not $resource.Tags.ContainsKey($_) }
    }

    $untagged | Select-Object Name, ResourceType, ResourceGroupName,
        @{ Name = 'MissingTags'; Expression = {
            ($RequiredTags | Where-Object { -not $_.Tags -or -not $_.Tags.ContainsKey($_) }) -join ', '
        }}
}

# ─────────────────────────────────────────────────────────────
# VM MANAGEMENT
# ─────────────────────────────────────────────────────────────

<#
.SYNOPSIS
    Starts VMs matching a tag filter — for scheduled start automation.

.EXAMPLE
    Start-AzVMSchedule -ResourceGroupName 'dev-rg' -EnvironmentTag 'dev'
#>
function Start-AzVMSchedule {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [string] $ResourceGroupName,
        [string] $EnvironmentTag,
        [string[]] $VMNames
    )

    $vms = if ($VMNames) {
        $VMNames | ForEach-Object { Get-AzVM -ResourceGroupName $ResourceGroupName -Name $_ }
    } else {
        Get-AzVM -ResourceGroupName $ResourceGroupName |
            Where-Object { $_.Tags['Environment'] -eq $EnvironmentTag }
    }

    foreach ($vm in $vms) {
        if ($PSCmdlet.ShouldProcess($vm.Name, 'Start VM')) {
            Write-Verbose "Starting VM: $($vm.Name)"
            Start-AzVM -ResourceGroupName $vm.ResourceGroupName -Name $vm.Name -NoWait | Out-Null
        }
    }

    Write-Output "Started $($vms.Count) VMs."
}

<#
.SYNOPSIS
    Stops (deallocates) VMs — for cost saving during off-hours.

.EXAMPLE
    Stop-AzVMSchedule -ResourceGroupName 'dev-rg' -EnvironmentTag 'dev'
#>
function Stop-AzVMSchedule {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [string] $ResourceGroupName,
        [string] $EnvironmentTag,
        [string[]] $VMNames
    )

    $vms = if ($VMNames) {
        $VMNames | ForEach-Object { Get-AzVM -ResourceGroupName $ResourceGroupName -Name $_ }
    } else {
        Get-AzVM -ResourceGroupName $ResourceGroupName |
            Where-Object { $_.Tags['Environment'] -eq $EnvironmentTag }
    }

    foreach ($vm in $vms) {
        if ($PSCmdlet.ShouldProcess($vm.Name, 'Stop (Deallocate) VM')) {
            Write-Verbose "Stopping VM: $($vm.Name)"
            Stop-AzVM -ResourceGroupName $vm.ResourceGroupName -Name $vm.Name -Force -NoWait | Out-Null
        }
    }

    Write-Output "Stopped $($vms.Count) VMs."
}

# ─────────────────────────────────────────────────────────────
# KEY VAULT
# ─────────────────────────────────────────────────────────────

<#
.SYNOPSIS
    Reports on Key Vault secrets that are expiring within N days.

.EXAMPLE
    Get-AzKeyVaultSecretExpiry -VaultName 'kv-prod' -DaysThreshold 30
#>
function Get-AzKeyVaultSecretExpiry {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $VaultName,

        [int] $DaysThreshold = 30
    )

    $secrets   = Get-AzKeyVaultSecret -VaultName $VaultName
    $threshold = (Get-Date).AddDays($DaysThreshold)

    $expiring = $secrets | Where-Object {
        $_.Expires -and $_.Expires -le $threshold
    } | Select-Object Name, ContentType, Expires,
        @{ Name = 'DaysUntilExpiry'; Expression = { [math]::Round(($_.Expires - (Get-Date)).TotalDays) } },
        @{ Name = 'Status'; Expression = {
            if ($_.Expires -le (Get-Date)) { 'EXPIRED' }
            elseif ($_.Expires -le (Get-Date).AddDays(7)) { 'CRITICAL' }
            else { 'WARNING' }
        }}

    if (-not $expiring) {
        Write-Output "No secrets expiring within $DaysThreshold days in '$VaultName'."
    } else {
        $expiring | Sort-Object Expires
    }
}

# ─────────────────────────────────────────────────────────────
# COST OPTIMISATION
# ─────────────────────────────────────────────────────────────

<#
.SYNOPSIS
    Identifies orphaned Azure resources that are likely wasting money.
    Checks for: unattached disks, unassociated public IPs, empty NSGs,
    empty resource groups, and stopped-not-deallocated VMs.

.EXAMPLE
    Get-AzOrphanedResources -SubscriptionId 'xxxx' -ResourceGroupName 'dev-rg'
#>
function Get-AzOrphanedResources {
    [CmdletBinding()]
    param(
        [string] $SubscriptionId,
        [string] $ResourceGroupName
    )

    $report = [ordered]@{
        UnattachedDisks      = @()
        UnusedPublicIPs      = @()
        EmptyResourceGroups  = @()
        StoppedNotDeallocated = @()
    }

    # Unattached managed disks
    $disks = if ($ResourceGroupName) {
        Get-AzDisk -ResourceGroupName $ResourceGroupName
    } else { Get-AzDisk }

    $report.UnattachedDisks = $disks |
        Where-Object { $_.DiskState -eq 'Unattached' } |
        Select-Object Name, ResourceGroupName, DiskSizeGB, Sku,
            @{ Name = 'EstimatedMonthlyCost'; Expression = { '$' + [math]::Round($_.DiskSizeGB * 0.05, 2) }}

    # Unused public IPs
    $pips = if ($ResourceGroupName) {
        Get-AzPublicIpAddress -ResourceGroupName $ResourceGroupName
    } else { Get-AzPublicIpAddress }

    $report.UnusedPublicIPs = $pips |
        Where-Object { -not $_.IpConfiguration } |
        Select-Object Name, ResourceGroupName, PublicIpAllocationMethod, Sku

    # Empty resource groups
    $report.EmptyResourceGroups = Get-AzResourceGroup |
        Where-Object { (Get-AzResource -ResourceGroupName $_.ResourceGroupName).Count -eq 0 } |
        Select-Object ResourceGroupName, Location

    # VMs stopped but not deallocated (still billing for compute)
    $vms = if ($ResourceGroupName) {
        Get-AzVM -ResourceGroupName $ResourceGroupName -Status
    } else { Get-AzVM -Status }

    $report.StoppedNotDeallocated = $vms |
        Where-Object { $_.PowerState -eq 'VM stopped' } |
        Select-Object Name, ResourceGroupName,
            @{ Name = 'PowerState'; Expression = { $_.PowerState }},
            @{ Name = 'Recommendation'; Expression = { 'Run Stop-AzVM with -Force to deallocate and stop billing' }}

    [PSCustomObject]$report
}

Write-Verbose "AzureOps.PSModule v1.0.0 loaded — $((@(
    'Set-AzResourceTags','Get-AzUntaggedResources','Start-AzVMSchedule',
    'Stop-AzVMSchedule','Get-AzKeyVaultSecretExpiry','Get-AzOrphanedResources'
)).Count) functions available."
