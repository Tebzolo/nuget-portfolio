using Microsoft.Extensions.Logging;
using Microsoft.TeamFoundation.Build.WebApi;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;

namespace AzureDevOps.Tools.Pipelines;

/// <summary>
/// Manages Azure DevOps pipelines — trigger builds, monitor status,
/// get logs, and manage pipeline runs programmatically.
/// </summary>
public class PipelineClient
{
    private readonly VssConnection _connection;
    private readonly string _project;
    private readonly ILogger<PipelineClient>? _logger;

    public PipelineClient(string organizationUrl, string project, string personalAccessToken,
        ILogger<PipelineClient>? logger = null)
    {
        _project = project;
        _logger = logger;
        _connection = new VssConnection(
            new Uri(organizationUrl),
            new VssBasicCredential(string.Empty, personalAccessToken));
    }

    /// <summary>
    /// Triggers a pipeline run with optional template parameters and source branch.
    /// </summary>
    public async Task<Build> TriggerPipelineAsync(
        int pipelineId,
        string? sourceBranch = null,
        Dictionary<string, string>? parameters = null,
        CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<BuildHttpClient>(ct);

        var buildRequest = new Build
        {
            Definition = new DefinitionReference { Id = pipelineId },
            Project    = new TeamProjectReference { Name = _project },
            SourceBranch = sourceBranch ?? "refs/heads/main",
            Parameters = parameters != null
                ? System.Text.Json.JsonSerializer.Serialize(parameters)
                : null
        };

        _logger?.LogInformation("Triggering pipeline {PipelineId} on branch {Branch}",
            pipelineId, buildRequest.SourceBranch);

        var build = await client.QueueBuildAsync(buildRequest, _project, cancellationToken: ct);

        _logger?.LogInformation("Pipeline triggered — Build ID: {BuildId}, Status: {Status}",
            build.Id, build.Status);

        return build;
    }

    /// <summary>
    /// Waits for a build to complete, polling every N seconds.
    /// Returns the final build result.
    /// </summary>
    public async Task<Build> WaitForBuildAsync(
        int buildId,
        int pollIntervalSeconds = 15,
        int timeoutMinutes = 60,
        CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<BuildHttpClient>(ct);
        var deadline = DateTime.UtcNow.AddMinutes(timeoutMinutes);

        while (DateTime.UtcNow < deadline)
        {
            var build = await client.GetBuildAsync(_project, buildId, cancellationToken: ct);

            _logger?.LogInformation("Build {BuildId} — Status: {Status}, Result: {Result}",
                buildId, build.Status, build.Result);

            if (build.Status == BuildStatus.Completed)
                return build;

            await Task.Delay(TimeSpan.FromSeconds(pollIntervalSeconds), ct);
        }

        throw new TimeoutException($"Build {buildId} did not complete within {timeoutMinutes} minutes.");
    }

    /// <summary>
    /// Gets all recent builds for a pipeline definition.
    /// </summary>
    public async Task<IList<Build>> GetRecentBuildsAsync(
        int pipelineId,
        int top = 10,
        CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<BuildHttpClient>(ct);
        return await client.GetBuildsAsync(
            _project,
            definitions: new[] { pipelineId },
            top: top,
            cancellationToken: ct);
    }

    /// <summary>
    /// Cancels a running build.
    /// </summary>
    public async Task CancelBuildAsync(int buildId, CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<BuildHttpClient>(ct);
        var build = await client.GetBuildAsync(_project, buildId, cancellationToken: ct);
        build.Status = BuildStatus.Cancelling;
        await client.UpdateBuildAsync(build, _project, buildId, cancellationToken: ct);
        _logger?.LogWarning("Build {BuildId} cancellation requested.", buildId);
    }

    /// <summary>
    /// Gets the build timeline (stages, jobs, steps) for a specific build.
    /// </summary>
    public async Task<Timeline?> GetBuildTimelineAsync(int buildId, CancellationToken ct = default)
    {
        var client = await _connection.GetClientAsync<BuildHttpClient>(ct);
        return await client.GetBuildTimelineAsync(_project, buildId, cancellationToken: ct);
    }
}
