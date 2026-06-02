using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text;

namespace TerraformHelper;

/// <summary>
/// Executes Terraform CLI commands programmatically from .NET.
/// Supports init, validate, plan, apply, destroy, and output commands
/// with full stdout/stderr capture and exit code handling.
/// </summary>
public class TerraformRunner
{
    private readonly string _workingDirectory;
    private readonly string _terraformPath;
    private readonly ILogger<TerraformRunner>? _logger;
    private readonly Dictionary<string, string> _environmentVariables;

    public TerraformRunner(
        string workingDirectory,
        string terraformPath = "terraform",
        ILogger<TerraformRunner>? logger = null,
        Dictionary<string, string>? environmentVariables = null)
    {
        _workingDirectory    = workingDirectory;
        _terraformPath       = terraformPath;
        _logger              = logger;
        _environmentVariables = environmentVariables ?? new Dictionary<string, string>();

        if (!Directory.Exists(_workingDirectory))
            throw new DirectoryNotFoundException($"Terraform working directory not found: {_workingDirectory}");
    }

    /// <summary>Runs terraform init to initialise the working directory.</summary>
    public async Task<TerraformResult> InitAsync(bool upgrade = false, bool reconfigure = false, CancellationToken ct = default)
    {
        var args = new List<string> { "init", "-no-color" };
        if (upgrade)     args.Add("-upgrade");
        if (reconfigure) args.Add("-reconfigure");

        _logger?.LogInformation("Running terraform init in {Directory}", _workingDirectory);
        return await RunAsync(args, ct);
    }

    /// <summary>Runs terraform validate to check configuration syntax.</summary>
    public async Task<TerraformResult> ValidateAsync(CancellationToken ct = default)
    {
        _logger?.LogInformation("Running terraform validate");
        return await RunAsync(["validate", "-no-color"], ct);
    }

    /// <summary>
    /// Runs terraform plan and saves the plan to a file.
    /// Returns the result including the plan output for human review.
    /// </summary>
    public async Task<TerraformPlanResult> PlanAsync(
        string planFilePath = "tfplan",
        Dictionary<string, string>? varOverrides = null,
        string? varFile = null,
        bool destroy = false,
        CancellationToken ct = default)
    {
        var args = new List<string> { "plan", "-no-color", $"-out={planFilePath}" };

        if (destroy)   args.Add("-destroy");
        if (varFile != null) args.AddRange(["-var-file", varFile]);

        if (varOverrides != null)
            foreach (var (key, value) in varOverrides)
                args.AddRange(["-var", $"{key}={value}"]);

        _logger?.LogInformation("Running terraform plan → {PlanFile}", planFilePath);
        var result = await RunAsync(args, ct);

        return new TerraformPlanResult
        {
            ExitCode    = result.ExitCode,
            Output      = result.Output,
            Error       = result.Error,
            Success     = result.Success,
            PlanFilePath = planFilePath,
            HasChanges  = !result.Output.Contains("No changes."),
            IsDestroyPlan = destroy
        };
    }

    /// <summary>
    /// Runs terraform apply using a previously generated plan file.
    /// Auto-approve skips the interactive confirmation prompt.
    /// </summary>
    public async Task<TerraformResult> ApplyAsync(
        string? planFilePath = "tfplan",
        bool autoApprove = false,
        CancellationToken ct = default)
    {
        var args = new List<string> { "apply", "-no-color" };
        if (autoApprove) args.Add("-auto-approve");
        if (planFilePath != null) args.Add(planFilePath);

        _logger?.LogInformation("Running terraform apply{AutoApprove}",
            autoApprove ? " (auto-approve)" : " (interactive)");
        return await RunAsync(args, ct);
    }

    /// <summary>Runs terraform destroy to remove all managed resources.</summary>
    public async Task<TerraformResult> DestroyAsync(bool autoApprove = false, CancellationToken ct = default)
    {
        var args = new List<string> { "destroy", "-no-color" };
        if (autoApprove) args.Add("-auto-approve");

        _logger?.LogWarning("Running terraform DESTROY in {Directory} — this will remove all resources!", _workingDirectory);
        return await RunAsync(args, ct);
    }

    /// <summary>Gets a specific output value from the Terraform state.</summary>
    public async Task<string?> GetOutputAsync(string outputName, CancellationToken ct = default)
    {
        var result = await RunAsync(["output", "-no-color", "-raw", outputName], ct);
        return result.Success ? result.Output.Trim() : null;
    }

    /// <summary>Gets all outputs as a JSON string.</summary>
    public async Task<string> GetOutputsJsonAsync(CancellationToken ct = default)
    {
        var result = await RunAsync(["output", "-json"], ct);
        if (!result.Success) throw new InvalidOperationException($"terraform output failed: {result.Error}");
        return result.Output;
    }

    /// <summary>Shows the current Terraform version.</summary>
    public async Task<string> GetVersionAsync(CancellationToken ct = default)
    {
        var result = await RunAsync(["version"], ct);
        return result.Output.Split('\n')[0].Trim();
    }

    /// <summary>Core process runner — executes terraform with given arguments.</summary>
    private async Task<TerraformResult> RunAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var argString = string.Join(" ", args);
        var stdout    = new StringBuilder();
        var stderr    = new StringBuilder();

        var psi = new ProcessStartInfo
        {
            FileName               = _terraformPath,
            Arguments              = argString,
            WorkingDirectory       = _workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        };

        // Inject environment variables (ARM credentials, backend config, etc.)
        foreach (var (key, value) in _environmentVariables)
            psi.Environment[key] = value;

        using var process = new Process { StartInfo = psi };

        process.OutputDataReceived += (_, e) => { if (e.Data != null) { stdout.AppendLine(e.Data); _logger?.LogDebug("[TF] {Line}", e.Data); } };
        process.ErrorDataReceived  += (_, e) => { if (e.Data != null) { stderr.AppendLine(e.Data); _logger?.LogDebug("[TF ERR] {Line}", e.Data); } };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        await process.WaitForExitAsync(ct);

        var result = new TerraformResult
        {
            ExitCode = process.ExitCode,
            Output   = stdout.ToString(),
            Error    = stderr.ToString(),
            Success  = process.ExitCode == 0,
            Command  = $"terraform {argString}"
        };

        if (!result.Success)
            _logger?.LogError("terraform {Args} failed (exit {Code}):\n{Error}", argString, result.ExitCode, result.Error);
        else
            _logger?.LogInformation("terraform {Args} succeeded (exit {Code})", argString, result.ExitCode);

        return result;
    }
}

public record TerraformResult
{
    public int ExitCode { get; init; }
    public string Output  { get; init; } = string.Empty;
    public string Error   { get; init; } = string.Empty;
    public bool Success   { get; init; }
    public string Command { get; init; } = string.Empty;
}

public record TerraformPlanResult : TerraformResult
{
    public string PlanFilePath  { get; init; } = "tfplan";
    public bool HasChanges      { get; init; }
    public bool IsDestroyPlan   { get; init; }
}
