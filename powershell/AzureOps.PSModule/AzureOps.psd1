#
# Module manifest for AzureOps.PSModule
# Author: Tebogo Maruping
# Description: PowerShell module for Azure cloud operations automation
#

@{
    # Module identity
    ModuleVersion     = '1.0.0'
    GUID              = 'a1b2c3d4-e5f6-7890-abcd-ef1234567890'
    Author            = 'Tebogo Maruping'
    CompanyName       = 'Tebogo Maruping'
    Copyright         = 'Copyright (c) 2024 Tebogo Maruping. MIT License.'
    Description       = 'PowerShell module for Azure cloud operations — resource tagging, cost reporting, VM management, AKS operations, and Key Vault helpers. Built for DevOps engineers and platform teams.'

    # PowerShell requirements
    PowerShellVersion = '7.2'
    CompatiblePSEditions = @('Core')

    # Required modules
    RequiredModules = @(
        @{ ModuleName = 'Az.Accounts';    ModuleVersion = '3.0.0' }
        @{ ModuleName = 'Az.Compute';     ModuleVersion = '7.0.0' }
        @{ ModuleName = 'Az.Resources';   ModuleVersion = '7.0.0' }
        @{ ModuleName = 'Az.KeyVault';    ModuleVersion = '5.0.0' }
        @{ ModuleName = 'Az.Aks';         ModuleVersion = '6.0.0' }
        @{ ModuleName = 'Az.Monitor';     ModuleVersion = '5.0.0' }
        @{ ModuleName = 'Az.CostManagement'; ModuleVersion = '0.3.0' }
    )

    # Module root
    RootModule        = 'AzureOps.psm1'

    # Exported functions
    FunctionsToExport = @(
        # Tagging
        'Set-AzResourceTags'
        'Get-AzUntaggedResources'
        'Invoke-AzTaggingPolicy'

        # VM Management
        'Start-AzVMSchedule'
        'Stop-AzVMSchedule'
        'Get-AzVMHealthReport'
        'Invoke-AzVMPatchAssessment'

        # AKS Operations
        'Get-AzAKSNodePoolStatus'
        'Set-AzAKSNodeCount'
        'Invoke-AzAKSCredentialRotation'

        # Key Vault
        'Get-AzKeyVaultSecretExpiry'
        'Invoke-AzKeyVaultSecretRotation'
        'Export-AzKeyVaultSecrets'

        # Cost Management
        'Get-AzCostReport'
        'Get-AzOrphanedResources'
        'Invoke-AzCostOptimisation'
    )

    # NuGet / PowerShell Gallery metadata
    PrivateData = @{
        PSData = @{
            Tags         = @('Azure', 'DevOps', 'Cloud', 'IaC', 'Automation', 'Tagging', 'AKS', 'KeyVault', 'Cost')
            ProjectUri   = 'https://github.com/tebzolo/nuget-portfolio'
            LicenseUri   = 'https://github.com/tebzolo/nuget-portfolio/blob/main/LICENSE'
            ReleaseNotes = 'v1.0.0 — Initial release. Tagging, VM management, AKS operations, Key Vault helpers, cost reporting.'
        }
    }
}
