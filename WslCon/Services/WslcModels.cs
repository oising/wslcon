namespace WslCon.Services;

public sealed record ContainerInfo(
    string Id,
    string Names,
    string Image,
    string Command,
    string State,
    string Status,
    string CreatedAt,
    string Ports)
{
    public bool IsRunning => State.Equals("running", StringComparison.OrdinalIgnoreCase);

    public string DisplayName => string.IsNullOrEmpty(Names) ? Id : Names;
}

/// <summary>One row of <c>wslc stats --format json</c> (a single snapshot; values are display strings).</summary>
public sealed record ContainerStats(
    string Id,
    string Name,
    string CpuPercent,
    string MemUsage,
    string MemPercent,
    string NetIO,
    string BlockIO,
    string Pids)
{
    /// <summary>The used part of "used / limit" (e.g. "17.78MiB").</summary>
    public string MemUsed
    {
        get
        {
            var slash = MemUsage.IndexOf('/');
            return (slash < 0 ? MemUsage : MemUsage[..slash]).Trim();
        }
    }

    /// <summary>True if this snapshot belongs to the container (ids may be truncated on either side).</summary>
    public bool Matches(ContainerInfo container) =>
        Id.Length > 0 && container.Id.Length > 0
            ? Id.StartsWith(container.Id, StringComparison.OrdinalIgnoreCase) || container.Id.StartsWith(Id, StringComparison.OrdinalIgnoreCase)
            : Name.Length > 0 && Name == container.Names;
}

public sealed record ImageInfo(
    string Id,
    string Repository,
    string Tag,
    string Size,
    string CreatedSince,
    string Containers)
{
    /// <summary>The reference passed to wslc (repo:tag, or the id for dangling images).</summary>
    public string Reference =>
        Repository is "" or "<none>" ? Id : Tag is "" or "<none>" ? Repository : $"{Repository}:{Tag}";
}

public sealed record NetworkInfo(
    string Id,
    string Name,
    string Driver,
    string Scope,
    string Internal,
    string IPv6,
    string CreatedAt)
{
    /// <summary>Networks created by wslc itself; these cannot be removed.</summary>
    public bool IsBuiltIn => Name is "bridge" or "host" or "none";
}

public sealed record VolumeInfo(
    string Name,
    string Driver,
    string Scope,
    string Mountpoint);

public sealed record WslcResult(int ExitCode, string StandardOutput, string StandardError, IReadOnlyList<string> CombinedLines);

public sealed class WslcException(string message, int exitCode) : Exception(message)
{
    public int ExitCode { get; } = exitCode;
}
