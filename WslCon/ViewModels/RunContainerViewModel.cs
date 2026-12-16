using System.Text.RegularExpressions;
using WslCon.Services;

namespace WslCon.ViewModels;

/// <summary>The run-container dialog: free-text fields validated into <see cref="ContainerRunOptions"/>.</summary>
public sealed partial class RunContainerViewModel(string image) : ObservableObject
{
    private string image = image;
    private string name = "";
    private string ports = "";
    private string volumes = "";
    private string environment = "";
    private string network = "";
    private string command = "";
    private bool detach = true;
    private string error = "";

    public RunContainerViewModel()
        : this("")
    {
    }

    public string Image { get => image; set => Set(ref image, value); }

    public string Name { get => name; set => Set(ref name, value); }

    /// <summary>Port mappings separated by spaces, commas or semicolons.</summary>
    public string Ports { get => ports; set => Set(ref ports, value); }

    /// <summary>Volume mounts separated by semicolons (sources may contain spaces or drive letters).</summary>
    public string Volumes { get => volumes; set => Set(ref volumes, value); }

    /// <summary>KEY=VALUE pairs separated by semicolons.</summary>
    public string Environment { get => environment; set => Set(ref environment, value); }

    public string Network { get => network; set => Set(ref network, value); }

    public string Command { get => command; set => Set(ref command, value); }

    public bool Detach { get => detach; set => Set(ref detach, value); }

    /// <summary>The first validation error, shown in the dialog.</summary>
    public string Error { get => error; set => Set(ref error, value); }

    /// <summary>Validates the fields; returns the options, or null after setting <see cref="Error"/>.</summary>
    public ContainerRunOptions? Validate()
    {
        var problem = Check(out var options);
        Error = problem ?? "";
        return problem is null ? options : null;
    }

    private string? Check(out ContainerRunOptions? options)
    {
        options = null;
        var img = Image.Trim();
        if (img.Length == 0) return "Image is required.";
        if (img.Any(char.IsWhiteSpace)) return $"Invalid image '{img}'.";

        var n = Name.Trim();
        if (n.Length > 0 && !NamePattern().IsMatch(n)) return $"Invalid name '{n}' (letters, digits, _ . -).";

        var portList = Ports.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in portList)
        {
            if (!IsValidPort(p)) return $"Invalid port mapping '{p}' (use [ip:]host:container[/tcp|udp]).";
        }

        var volumeList = SplitSemicolons(Volumes);
        foreach (var v in volumeList)
        {
            if (!IsValidVolume(v)) return $"Invalid volume '{v}' (use source:/container/path[:ro]).";
        }

        var envList = SplitSemicolons(Environment);
        foreach (var e in envList)
        {
            if (!EnvPattern().IsMatch(e)) return $"Invalid environment variable '{e}' (use KEY=VALUE).";
        }

        var net = Network.Trim();
        if (net.Any(char.IsWhiteSpace)) return $"Invalid network '{net}'.";

        options = new ContainerRunOptions(img)
        {
            Name = n,
            Ports = portList,
            Volumes = volumeList,
            Environment = envList,
            Network = net,
            Detach = Detach,
            Command = CommandLine.Split(Command),
        };
        return null;
    }

    private static string[] SplitSemicolons(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static bool IsValidPort(string mapping)
    {
        var match = PortPattern().Match(mapping);
        if (!match.Success) return false;
        var prefix = mapping.Split(':')[0];
        if (prefix.Contains('.') && prefix.Split('.').Any(octet => !byte.TryParse(octet, out _))) return false;
        var ranges = new[] { match.Groups["host"].Captures, match.Groups["ctr"].Captures }
            .Select(captures => captures.Select(c =>
                int.TryParse(c.Value, out var port) ? port : 0).ToArray());
        return ranges.All(range => range.All(port => port is >= 1 and <= 65535) &&
            (range.Length < 2 || range[0] <= range[1]));
    }

    internal static bool IsValidVolume(string volume)
    {
        // A Windows drive letter ("C:\data") is part of the source, not the separator.
        var start = volume.Length > 2 && char.IsAsciiLetter(volume[0]) && volume[1] == ':' && volume[2] is '\\' or '/' ? 2 : 0;
        var separator = volume.IndexOf(":/", start, StringComparison.Ordinal);
        if (separator < 0 && start == 2 && volume[2] == '/') separator = 1;
        if (separator <= 0) return false;
        var target = volume[(separator + 1)..];
        var options = target.IndexOf(':', StringComparison.Ordinal);
        return options < 0 || target[(options + 1)..] is "ro" or "rw";
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_.-]*$")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*=")]
    private static partial Regex EnvPattern();

    [GeneratedRegex(@"^(?:\d{1,3}(?:\.\d{1,3}){3}:)?(?:(?<host>\d+)(?:-(?<host>\d+))?:)?(?<ctr>\d+)(?:-(?<ctr>\d+))?(?:/(?:tcp|udp|sctp))?$")]
    private static partial Regex PortPattern();
}
