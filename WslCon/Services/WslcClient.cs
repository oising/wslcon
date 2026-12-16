using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace WslCon.Services;

/// <summary>Runs the <c>wslc</c> executable and parses its JSON output.</summary>
public sealed class WslcClient(string executable = "wslc", string? session = null) : IWslcClient
{
    public async Task<IReadOnlyList<ContainerInfo>> ListContainersAsync(bool all, CancellationToken cancellationToken = default)
    {
        string[] args = all ? ["list", "--all", "--no-trunc", "--format", "json"] : ["list", "--no-trunc", "--format", "json"];
        var result = await RunCheckedAsync(args, cancellationToken).ConfigureAwait(false);
        return ParseContainers(result.StandardOutput);
    }

    public async Task<IReadOnlyList<ContainerStats>> StatsAsync(CancellationToken cancellationToken = default)
    {
        // wslc stats always prints a single snapshot (there is no streaming mode / --no-stream flag).
        var result = await RunCheckedAsync(["stats", "--no-trunc", "--format", "json"], cancellationToken).ConfigureAwait(false);
        return ParseStats(result.StandardOutput);
    }

    public async Task<IReadOnlyList<ImageInfo>> ListImagesAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunCheckedAsync(["images", "--format", "json"], cancellationToken).ConfigureAwait(false);
        return ParseImages(result.StandardOutput);
    }

    public Task StartAsync(string containerId, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["start", containerId], cancellationToken);

    public Task StopAsync(string containerId, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["stop", containerId], cancellationToken);

    public Task RestartAsync(string containerId, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["restart", containerId], cancellationToken);

    public Task KillAsync(string containerId, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["kill", containerId], cancellationToken);

    public Task RemoveContainerAsync(string containerId, bool force, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(force ? ["remove", "--force", containerId] : ["remove", containerId], cancellationToken);

    public async Task<IReadOnlyList<string>> LogsAsync(string containerId, int tail, CancellationToken cancellationToken = default)
    {
        var tailText = tail.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var result = await RunCheckedAsync(["logs", "--tail", tailText, containerId], cancellationToken).ConfigureAwait(false);
        return result.CombinedLines;
    }

    public async Task<string> InspectAsync(string objectId, CancellationToken cancellationToken = default) =>
        (await RunCheckedAsync(["inspect", objectId], cancellationToken).ConfigureAwait(false)).StandardOutput;

    public Task PullAsync(string image, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["pull", "--quiet", image], cancellationToken);

    public Task RemoveImageAsync(string image, bool force, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(force ? ["rmi", "--force", image] : ["rmi", image], cancellationToken);

    public async Task<string> RunAsync(ContainerRunOptions options, CancellationToken cancellationToken = default)
    {
        var result = await RunCheckedAsync([.. BuildRunArguments(options)], cancellationToken).ConfigureAwait(false);
        return FirstNonEmpty(result.StandardOutput) ?? "";
    }

    public Task<int> RunInteractiveAsync(ContainerRunOptions options, CancellationToken cancellationToken = default) =>
        RunAttachedAsync(BuildRunArguments(options with { Detach = false }, interactive: true), cancellationToken);

    public Task<int> ExecInteractiveAsync(string containerId, IReadOnlyList<string> command, CancellationToken cancellationToken = default) =>
        RunAttachedAsync(BuildExecArguments(containerId, command), cancellationToken);

    public Task<int> AttachInteractiveAsync(string containerId, CancellationToken cancellationToken = default) =>
        RunAttachedAsync(["attach", containerId], cancellationToken);

    public InteractiveCommand GetExecCommand(string containerId, IReadOnlyList<string> command) =>
        new(executable, WithSession(BuildExecArguments(containerId, command)));

    public InteractiveCommand GetAttachCommand(string containerId) =>
        new(executable, WithSession(["attach", containerId]));

    public InteractiveCommand GetRunCommand(ContainerRunOptions options) =>
        new(executable, WithSession(BuildRunArguments(options with { Detach = false }, interactive: true)));

    /// <summary>The <c>wslc exec -it</c> argument list.</summary>
    public static IReadOnlyList<string> BuildExecArguments(string containerId, IReadOnlyList<string> command) =>
        ["exec", "--interactive", "--tty", containerId, .. command];

    public Task TagImageAsync(string source, string target, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["tag", source, target], cancellationToken);

    public Task PruneImagesAsync(CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["image", "prune", "--force"], cancellationToken);

    /// <summary>The <c>wslc run</c> argument list for <paramref name="options"/>.</summary>
    public static IReadOnlyList<string> BuildRunArguments(ContainerRunOptions options, bool interactive = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> args = ["run"];
        if (options.Detach) args.Add("--detach");
        else if (interactive) args.AddRange(["--interactive", "--tty"]);
        if (options.Name.Length > 0) args.AddRange(["--name", options.Name]);
        foreach (var port in options.Ports) args.AddRange(["--publish", port]);
        foreach (var volume in options.Volumes) args.AddRange(["--volume", volume]);
        foreach (var env in options.Environment) args.AddRange(["--env", env]);
        if (options.Network.Length > 0) args.AddRange(["--network", options.Network]);
        args.Add(options.Image);
        args.AddRange(options.Command);
        return args;
    }

    public async Task<IReadOnlyList<NetworkInfo>> ListNetworksAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunCheckedAsync(["network", "list", "--no-trunc", "--format", "json"], cancellationToken).ConfigureAwait(false);
        return ParseNetworks(result.StandardOutput);
    }

    public Task CreateNetworkAsync(string name, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["network", "create", name], cancellationToken);

    public Task RemoveNetworkAsync(string network, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["network", "remove", network], cancellationToken);

    public async Task<string> InspectNetworkAsync(string network, CancellationToken cancellationToken = default) =>
        (await RunCheckedAsync(["network", "inspect", network], cancellationToken).ConfigureAwait(false)).StandardOutput;

    public Task PruneNetworksAsync(CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["network", "prune", "--force"], cancellationToken);

    public async Task<IReadOnlyList<VolumeInfo>> ListVolumesAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunCheckedAsync(["volume", "list", "--format", "json"], cancellationToken).ConfigureAwait(false);
        return ParseVolumes(result.StandardOutput);
    }

    public Task CreateVolumeAsync(string name, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(name.Length == 0 ? ["volume", "create"] : ["volume", "create", name], cancellationToken);

    public Task RemoveVolumeAsync(string volume, CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["volume", "remove", volume], cancellationToken);

    public async Task<string> InspectVolumeAsync(string volume, CancellationToken cancellationToken = default) =>
        (await RunCheckedAsync(["volume", "inspect", volume], cancellationToken).ConfigureAwait(false)).StandardOutput;

    public Task PruneVolumesAsync(CancellationToken cancellationToken = default) =>
        RunCheckedAsync(["volume", "prune", "--force"], cancellationToken);

    public async Task<string> InfoJsonAsync(CancellationToken cancellationToken = default) =>
        (await RunCheckedAsync(["info", "--format", "json"], cancellationToken).ConfigureAwait(false)).StandardOutput;

    public async Task<string> VersionJsonAsync(CancellationToken cancellationToken = default) =>
        (await RunCheckedAsync(["version", "--format", "json"], cancellationToken).ConfigureAwait(false)).StandardOutput;

    public async Task<WslcResult> InvokeAsync(IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        AddArguments(psi, arguments);

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        var combined = new List<string>();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (combined) { stdout.AppendLine(e.Data); combined.Add(e.Data); }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (combined) { stderr.AppendLine(e.Data); combined.Add(e.Data); }
        };

        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new WslcException($"Cannot run '{executable}': {ex.Message}", -1);
        }

        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }

        lock (combined)
        {
            return new WslcResult(process.ExitCode, stdout.ToString(), stderr.ToString(), [.. combined]);
        }
    }

    /// <summary>
    /// Runs wslc with the process's own console (no redirection) so it can drive an interactive TTY. The caller must
    /// have released the terminal first (see <c>ITerminalHandover</c>).
    /// </summary>
    private async Task<int> RunAttachedAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo(executable) { UseShellExecute = false };
        AddArguments(psi, arguments);
        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new WslcException($"Cannot run '{executable}': {ex.Message}", -1);
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }

        return process.ExitCode;
    }

    private void AddArguments(ProcessStartInfo psi, IEnumerable<string> arguments)
    {
        foreach (var argument in WithSession(arguments)) psi.ArgumentList.Add(argument);
    }

    private IReadOnlyList<string> WithSession(IEnumerable<string> arguments) =>
        session is null ? [.. arguments] : ["--session", session, .. arguments];

    private async Task<WslcResult> RunCheckedAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var result = await InvokeAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            var message = FirstNonEmpty(result.StandardError, result.StandardOutput)
                ?? $"wslc {arguments[0]} failed with exit code {result.ExitCode}";
            throw new WslcException(message, result.ExitCode);
        }

        return result;
    }

    private static string? FirstNonEmpty(params string[] texts) =>
        texts.SelectMany(t => t.Split('\n')).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);

    public static IReadOnlyList<ContainerInfo> ParseContainers(string json) =>
        ParseObjects(json, e => new ContainerInfo(
            Str(e, "ID"), Str(e, "Names"), Str(e, "Image"), Str(e, "Command").Trim('"'), Str(e, "State"),
            Str(e, "Status"), Str(e, "CreatedAt"), Str(e, "Ports")));

    public static IReadOnlyList<ContainerStats> ParseStats(string json) =>
        ParseObjects(json, e => new ContainerStats(
            Str(e, "ID"), Str(e, "Name"), Str(e, "CPUPerc"), Str(e, "MemUsage"), Str(e, "MemPerc"),
            Str(e, "NetIO"), Str(e, "BlockIO"), Str(e, "PIDs")));

    public static IReadOnlyList<ImageInfo> ParseImages(string json) =>
        ParseObjects(json, e => new ImageInfo(
            Str(e, "ID"), Str(e, "Repository"), Str(e, "Tag"), Str(e, "Size"), Str(e, "CreatedSince"), Str(e, "Containers")));

    public static IReadOnlyList<NetworkInfo> ParseNetworks(string json) =>
        ParseObjects(json, e => new NetworkInfo(
            Str(e, "ID"), Str(e, "Name"), Str(e, "Driver"), Str(e, "Scope"), Str(e, "Internal"), Str(e, "IPv6"), Str(e, "CreatedAt")));

    public static IReadOnlyList<VolumeInfo> ParseVolumes(string json) =>
        ParseObjects(json, e => new VolumeInfo(Str(e, "Name"), Str(e, "Driver"), Str(e, "Scope"), Str(e, "Mountpoint")));

    /// <summary>Accepts newline-delimited JSON objects or a single JSON array.</summary>
    private static List<T> ParseObjects<T>(string json, Func<JsonElement, T> map)
    {
        var items = new List<T>();
        var trimmed = json.Trim();
        if (trimmed.Length == 0) return items;
        if (trimmed[0] == '[')
        {
            using var doc = JsonDocument.Parse(trimmed);
            items.AddRange(doc.RootElement.EnumerateArray().Select(map));
            return items;
        }

        foreach (var line in trimmed.Split('\n'))
        {
            var l = line.Trim();
            if (l.Length == 0 || l[0] != '{') continue;
            using var doc = JsonDocument.Parse(l);
            items.Add(map(doc.RootElement));
        }

        return items;
    }

    private static string Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? "",
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                _ => value.GetRawText(),
            }
            : "";
}
