using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Logging;

namespace CloudOps.Core.Authentication;

/// <summary>
/// Provides Azure credential resolution with fallback chain support.
/// Supports Managed Identity, Service Principal, Azure CLI, and environment variables.
/// </summary>
public class AzureCredentialFactory
{
    private readonly ILogger<AzureCredentialFactory>? _logger;

    public AzureCredentialFactory(ILogger<AzureCredentialFactory>? logger = null)
    {
        _logger = logger;
    }

    /// <summary>
    /// Creates a DefaultAzureCredential with the recommended fallback chain:
    /// Managed Identity → Service Principal → Azure CLI → Visual Studio
    /// Best for production workloads running on Azure compute.
    /// </summary>
    public TokenCredential CreateDefault(bool excludeVisualStudio = false)
    {
        _logger?.LogInformation("Creating DefaultAzureCredential with managed identity priority.");

        var options = new DefaultAzureCredentialOptions
        {
            ExcludeVisualStudioCredential    = excludeVisualStudio,
            ExcludeInteractiveBrowserCredential = true,
            ManagedIdentityClientId          = Environment.GetEnvironmentVariable("AZURE_CLIENT_ID"),
        };

        return new DefaultAzureCredential(options);
    }

    /// <summary>
    /// Creates a Service Principal credential from environment variables.
    /// Requires: AZURE_CLIENT_ID, AZURE_CLIENT_SECRET, AZURE_TENANT_ID
    /// Best for CI/CD pipelines and automated deployments.
    /// </summary>
    public TokenCredential CreateServicePrincipal()
    {
        var clientId     = GetRequiredEnvVar("AZURE_CLIENT_ID");
        var clientSecret = GetRequiredEnvVar("AZURE_CLIENT_SECRET");
        var tenantId     = GetRequiredEnvVar("AZURE_TENANT_ID");

        _logger?.LogInformation("Creating ClientSecretCredential for client {ClientId}", clientId);
        return new ClientSecretCredential(tenantId, clientId, clientSecret);
    }

    /// <summary>
    /// Creates a Managed Identity credential.
    /// Optionally specify a user-assigned managed identity client ID.
    /// </summary>
    public TokenCredential CreateManagedIdentity(string? clientId = null)
    {
        _logger?.LogInformation("Creating ManagedIdentityCredential{ClientInfo}",
            clientId != null ? $" for client {clientId}" : " (system-assigned)");

        return clientId != null
            ? new ManagedIdentityCredential(clientId)
            : new ManagedIdentityCredential();
    }

    /// <summary>
    /// Creates an Azure CLI credential — useful for local development.
    /// Requires: az login to have been run in the terminal.
    /// </summary>
    public TokenCredential CreateAzureCli()
    {
        _logger?.LogInformation("Creating AzureCliCredential for local development.");
        return new AzureCliCredential();
    }

    private static string GetRequiredEnvVar(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException(
            $"Required environment variable '{name}' is not set. " +
            "Ensure AZURE_CLIENT_ID, AZURE_CLIENT_SECRET, and AZURE_TENANT_ID are configured.");
}
