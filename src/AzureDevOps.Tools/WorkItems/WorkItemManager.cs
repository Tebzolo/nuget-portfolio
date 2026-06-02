using Microsoft.Extensions.Logging;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;
using Microsoft.VisualStudio.Services.WebApi.Patch;
using Microsoft.VisualStudio.Services.WebApi.Patch.Json;

namespace AzureDevOps.Tools.WorkItems;

/// <summary>
/// Manages Azure DevOps work items — create, update, query,
/// and link work items programmatically from CI/CD pipelines.
/// </summary>
public class WorkItemManager
{
    private readonly VssConnection _connection;
    private readonly string _project;
    private readonly ILogger<WorkItemManager>? _logger;

    public WorkItemManager(string organizationUrl, string project, string personalAccessToken,
        ILogger<WorkItemManager>? logger = null)
    {
        _project = project;
        _logger  = logger;
        _connection = new VssConnection(
            new Uri(organizationUrl),
            new VssBasicCredential(string.Empty, personalAccessToken));
    }

    /// <summary>
    /// Creates a new work item (Bug, Task, User Story, Feature, Epic).
    /// </summary>
    public async Task<WorkItem> CreateWorkItemAsync(
        string title,
        WorkItemType type,
        string? description = null,
        string? assignedTo  = null,
        int? priority       = null,
        string[]? tags      = null,
        CancellationToken ct = default)
    {
        var client    = await _connection.GetClientAsync<WorkItemTrackingHttpClient>(ct);
        var patchDoc  = new JsonPatchDocument
        {
            new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.Title",       Value = title },
            new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.Description", Value = description ?? string.Empty },
        };

        if (assignedTo != null)
            patchDoc.Add(new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.AssignedTo", Value = assignedTo });

        if (priority.HasValue)
            patchDoc.Add(new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/Microsoft.VSTS.Common.Priority", Value = priority.Value });

        if (tags?.Any() == true)
            patchDoc.Add(new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.Tags", Value = string.Join("; ", tags) });

        var workItem = await client.CreateWorkItemAsync(patchDoc, _project, type.ToString(), cancellationToken: ct);
        _logger?.LogInformation("Created {Type} #{Id}: {Title}", type, workItem.Id, title);
        return workItem;
    }

    /// <summary>
    /// Updates the state of a work item (Active, Resolved, Closed, etc.)
    /// </summary>
    public async Task<WorkItem> UpdateStateAsync(int workItemId, string newState, string? comment = null, CancellationToken ct = default)
    {
        var client   = await _connection.GetClientAsync<WorkItemTrackingHttpClient>(ct);
        var patchDoc = new JsonPatchDocument
        {
            new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.State", Value = newState }
        };

        if (comment != null)
            patchDoc.Add(new JsonPatchOperation { Operation = Operation.Add, Path = "/fields/System.History", Value = comment });

        var workItem = await client.UpdateWorkItemAsync(patchDoc, workItemId, cancellationToken: ct);
        _logger?.LogInformation("Work item #{Id} state → {State}", workItemId, newState);
        return workItem;
    }

    /// <summary>
    /// Runs a WIQL query and returns matching work items.
    /// </summary>
    public async Task<IList<WorkItem>> QueryAsync(string wiqlQuery, CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<WorkItemTrackingHttpClient>(ct);
        var wiql   = new Wiql { Query = wiqlQuery };
        var result = await client.QueryByWiqlAsync(wiql, _project, cancellationToken: ct);

        if (!result.WorkItems.Any()) return new List<WorkItem>();

        var ids = result.WorkItems.Select(w => w.Id).ToArray();
        return await client.GetWorkItemsAsync(ids, cancellationToken: ct);
    }

    /// <summary>
    /// Links two work items (Parent/Child, Related, Duplicate, etc.)
    /// </summary>
    public async Task LinkWorkItemsAsync(int sourceId, int targetId, LinkType linkType, CancellationToken ct = default)
    {
        var client   = await _connection.GetClientAsync<WorkItemTrackingHttpClient>(ct);
        var patchDoc = new JsonPatchDocument
        {
            new JsonPatchOperation
            {
                Operation = Operation.Add,
                Path      = "/relations/-",
                Value     = new WorkItemRelation
                {
                    Rel = GetRelationRef(linkType),
                    Url = $"https://dev.azure.com/_apis/wit/workItems/{targetId}"
                }
            }
        };

        await client.UpdateWorkItemAsync(patchDoc, sourceId, cancellationToken: ct);
        _logger?.LogInformation("Linked work item #{Source} → #{Target} ({Type})", sourceId, targetId, linkType);
    }

    private static string GetRelationRef(LinkType type) => type switch
    {
        LinkType.Parent   => "System.LinkTypes.Hierarchy-Reverse",
        LinkType.Child    => "System.LinkTypes.Hierarchy-Forward",
        LinkType.Related  => "System.LinkTypes.Related",
        LinkType.Duplicate => "System.LinkTypes.Duplicate-Forward",
        _ => "System.LinkTypes.Related"
    };
}

public enum WorkItemType { Bug, Task, UserStory, Feature, Epic, Issue, TestCase }
public enum LinkType { Parent, Child, Related, Duplicate }
