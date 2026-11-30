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
