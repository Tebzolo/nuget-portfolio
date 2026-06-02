namespace CloudOps.Core.Tagging;

/// <summary>
/// Standard Azure resource tag builder enforcing organisational tagging policies.
/// Ensures all resources have mandatory tags for cost allocation and governance.
/// </summary>
public class AzureTagBuilder
{
    private readonly Dictionary<string, string> _tags = new();

    /// <summary>Mandatory: Environment name (dev, staging, production)</summary>
    public AzureTagBuilder WithEnvironment(string environment)
    {
        ValidateTag("Environment", environment, ["dev", "staging", "production", "dr"]);
        _tags["Environment"] = environment;
        return this;
    }

    /// <summary>Mandatory: Team or person responsible for the resource</summary>
    public AzureTagBuilder WithOwner(string owner)
    {
        if (string.IsNullOrWhiteSpace(owner))
            throw new ArgumentException("Owner tag cannot be empty.", nameof(owner));
        _tags["Owner"] = owner;
        return this;
    }

    /// <summary>Mandatory: Cost centre for billing allocation</summary>
    public AzureTagBuilder WithCostCentre(string costCentre)
    {
        _tags["CostCentre"] = costCentre;
        return this;
    }

    /// <summary>Mandatory: Project or workload name</summary>
    public AzureTagBuilder WithProject(string project)
    {
        _tags["Project"] = project;
        return this;
    }

    /// <summary>Optional: IaC tool used to manage this resource</summary>
    public AzureTagBuilder WithManagedBy(string tool = "Terraform")
    {
        _tags["ManagedBy"] = tool;
        return this;
    }

    /// <summary>Optional: Application or service name</summary>
    public AzureTagBuilder WithApplication(string application)
    {
        _tags["Application"] = application;
        return this;
    }

    /// <summary>Optional: Data classification level</summary>
    public AzureTagBuilder WithDataClassification(DataClassification classification)
    {
        _tags["DataClassification"] = classification.ToString();
        return this;
    }

    /// <summary>Adds the creation date automatically</summary>
    public AzureTagBuilder WithCreatedDate()
    {
        _tags["CreatedDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd");
        return this;
    }

    /// <summary>Add any custom tag</summary>
    public AzureTagBuilder WithTag(string key, string value)
    {
        if (key.Length > 512) throw new ArgumentException("Tag key cannot exceed 512 characters.");
        if (value.Length > 256) throw new ArgumentException("Tag value cannot exceed 256 characters.");
        _tags[key] = value;
        return this;
    }

    /// <summary>
    /// Builds and validates the tag dictionary.
    /// Throws if mandatory tags (Environment, Owner, CostCentre, Project) are missing.
    /// </summary>
    public Dictionary<string, string> Build(bool requireMandatoryTags = true)
    {
        if (requireMandatoryTags)
        {
            var mandatory = new[] { "Environment", "Owner", "CostCentre", "Project" };
            var missing = mandatory.Where(t => !_tags.ContainsKey(t)).ToList();
            if (missing.Any())
                throw new InvalidOperationException(
                    $"Missing mandatory tags: {string.Join(", ", missing)}. " +
                    "All Azure resources must have Environment, Owner, CostCentre, and Project tags.");
        }

        return new Dictionary<string, string>(_tags);
    }

    /// <summary>Validates a tag value against an allowed list</summary>
    private static void ValidateTag(string tagName, string value, string[] allowed)
    {
        if (!allowed.Contains(value.ToLower()))
            throw new ArgumentException(
                $"Invalid {tagName} value '{value}'. Allowed values: {string.Join(", ", allowed)}");
    }
}

/// <summary>Data classification levels for Azure resources</summary>
public enum DataClassification
{
    Public,
    Internal,
    Confidential,
    Restricted,
    TopSecret
}
