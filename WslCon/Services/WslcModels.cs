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

/// <summary>Arguments for <c>wslc run</c>; see <see cref="WslcClient.BuildRunArguments"/>.</summary>
public sealed record ContainerRunOptions(string Image)
{
    public string Name { get; init; } = "";

    /// <summary><c>--publish</c> values, e.g. <c>8080:80</c>.</summary>
    public IReadOnlyList<string> Ports { get; init; } = [];

    /// <summary><c>--volume</c> values, e.g. <c>data:/data</c>.</summary>
    public IReadOnlyList<string> Volumes { get; init; } = [];

    /// <summary><c>--env</c> values (<c>KEY=VALUE</c>).</summary>
    public IReadOnlyList<string> Environment { get; init; } = [];

    public string Network { get; init; } = "";

    public bool Detach { get; init; } = true;

    /// <summary>Optional command and arguments that replace the image's default command.</summary>
    public IReadOnlyList<string> Command { get; init; } = [];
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

    /// <summary>True when wslc refused to remove an image because a container uses it.</summary>
    public bool IsInUse =>
        Message.Contains("must be forced", StringComparison.OrdinalIgnoreCase) ||
        Message.Contains("being used", StringComparison.OrdinalIgnoreCase) ||
        Message.Contains("in use", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Splits arguments on whitespace; quotes group text and a backslash can escape a matching quote.</summary>
public static class CommandLine
{
    public static IReadOnlyList<string> Split(string text)
    {
        var args = new List<string>();
        var current = new System.Text.StringBuilder();
        char quote = '\0';
        var inArg = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\')
            {
                var start = i;
                while (i + 1 < text.Length && text[i + 1] == '\\') i++;
                var count = i - start + 1;
                if (i + 1 < text.Length && text[i + 1] is '"' or '\'' &&
                    (quote == '\0' || quote == text[i + 1]) && count % 2 != 0)
                {
                    current.Append('\\', count - 1);
                    current.Append(text[++i]);
                }
                else
                {
                    current.Append('\\', count);
                }

                inArg = true;
                continue;
            }

            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else current.Append(c);
            }
            else if (c is '"' or '\'')
            {
                quote = c;
                inArg = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (inArg) args.Add(current.ToString());
                current.Clear();
                inArg = false;
            }
            else
            {
                current.Append(c);
                inArg = true;
            }
        }

        if (inArg) args.Add(current.ToString());
        return args;
    }
}
