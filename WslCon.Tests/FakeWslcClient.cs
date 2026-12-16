using WslCon.Services;

namespace WslCon.Tests;

/// <summary>In-memory wslc used by the UI tests; records every mutating call.</summary>
internal sealed class FakeWslcClient : IWslcClient
{
    public List<ContainerInfo> Containers { get; } =
    [
        new("aaa111", "web", "nginx:latest", "nginx", "running", "Up 5 minutes", "", "127.0.0.1:8080->80/tcp"),
        new("bbb222", "db", "postgres:16", "postgres", "exited", "Exited (0) 1 hour ago", "", ""),
    ];

    public List<ImageInfo> Images { get; } =
    [
        new("img1", "nginx", "latest", "60MB", "2 weeks ago", "1"),
        new("img2", "postgres", "16", "150MB", "3 weeks ago", "1"),
    ];

    public List<string> Calls { get; } = [];

    public Task? StopPending { get; set; }

    public Task? PullPending { get; set; }

    public List<string> LogLines { get; } = ["hello", "world"];

    public List<NetworkInfo> Networks { get; } =
    [
        new("net1", "bridge", "bridge", "local", "false", "false", ""),
        new("net2", "appnet", "bridge", "local", "false", "false", ""),
    ];

    public List<VolumeInfo> Volumes { get; } =
    [
        new("data", "guest", "local", "/var/lib/docker/volumes/data/_data"),
    ];

    public Task<IReadOnlyList<NetworkInfo>> ListNetworksAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NetworkInfo>>([.. Networks]);

    public Task CreateNetworkAsync(string name, CancellationToken cancellationToken = default)
    {
        Calls.Add($"network create {name}");
        Networks.Add(new NetworkInfo("net" + (Networks.Count + 1), name, "bridge", "local", "false", "false", ""));
        return Task.CompletedTask;
    }

    public Task RemoveNetworkAsync(string network, CancellationToken cancellationToken = default)
    {
        Calls.Add($"network rm {network}");
        Networks.RemoveAll(n => n.Name == network);
        return Task.CompletedTask;
    }

    public Task<string> InspectNetworkAsync(string network, CancellationToken cancellationToken = default) =>
        Task.FromResult($$$"""[{"Name":"{{{network}}}","Driver":"bridge"}]""");

    public Task PruneNetworksAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("network prune");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VolumeInfo>> ListVolumesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<VolumeInfo>>([.. Volumes]);

    public Task CreateVolumeAsync(string name, CancellationToken cancellationToken = default)
    {
        Calls.Add($"volume create '{name}'");
        Volumes.Add(new VolumeInfo(name.Length == 0 ? "generated123" : name, "guest", "local", ""));
        return Task.CompletedTask;
    }

    public Task RemoveVolumeAsync(string volume, CancellationToken cancellationToken = default)
    {
        Calls.Add($"volume rm {volume}");
        Volumes.RemoveAll(v => v.Name == volume);
        return Task.CompletedTask;
    }

    public Task<string> InspectVolumeAsync(string volume, CancellationToken cancellationToken = default) =>
        Task.FromResult($$$"""[{"Name":"{{{volume}}}","Driver":"guest"}]""");

    public Task PruneVolumesAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("volume prune");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ContainerInfo>> ListContainersAsync(bool all, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContainerInfo>>(all ? [.. Containers] : [.. Containers.Where(c => c.IsRunning)]);

    public List<ContainerStats> Stats { get; } =
    [
        new("aaa111", "web", "1.25%", "17.78MiB / 31.04GiB", "0.06%", "1kB / 0B", "0B / 0B", "3"),
    ];

    /// <summary>When set, <see cref="StatsAsync"/> throws it (simulates an unsupported or failing <c>wslc stats</c>).</summary>
    public Exception? StatsError { get; set; }

    public Task<IReadOnlyList<ContainerStats>> StatsAsync(CancellationToken cancellationToken = default) =>
        StatsError is { } error
            ? Task.FromException<IReadOnlyList<ContainerStats>>(error)
            : Task.FromResult<IReadOnlyList<ContainerStats>>([.. Stats]);

    public Task<IReadOnlyList<ImageInfo>> ListImagesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ImageInfo>>([.. Images]);

    public Task StartAsync(string containerId, CancellationToken cancellationToken = default) => SetState(containerId, "start", "running");

    public async Task StopAsync(string containerId, CancellationToken cancellationToken = default)
    {
        if (StopPending is { } pending) await pending;
        await SetState(containerId, "stop", "exited");
    }

    public Task RestartAsync(string containerId, CancellationToken cancellationToken = default) => SetState(containerId, "restart", "running");

    public Task KillAsync(string containerId, CancellationToken cancellationToken = default) => SetState(containerId, "kill", "exited");

    public Task RemoveContainerAsync(string containerId, bool force, CancellationToken cancellationToken = default)
    {
        Calls.Add($"remove {containerId} force={force}");
        Containers.RemoveAll(c => c.Id == containerId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> LogsAsync(string containerId, int tail, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([.. LogLines]);

    public Task<string> InspectAsync(string objectId, CancellationToken cancellationToken = default) =>
        Task.FromResult($$$"""[{"Id":"{{{objectId}}}","State":{"Status":"running"}}]""");

    public async Task PullAsync(string image, CancellationToken cancellationToken = default)
    {
        Calls.Add($"pull {image}");
        if (PullPending is { } pending) await pending;
        Images.Add(new ImageInfo("img3", image.Split(':')[0], "latest", "5MB", "now", "0"));
    }

    public Task RemoveImageAsync(string image, bool force, CancellationToken cancellationToken = default)
    {
        Calls.Add(force ? $"rmi --force {image}" : $"rmi {image}");
        if (!force && RefuseInUseImages && Images.Any(i => i.Reference == image && i.Containers is not ("" or "0")))
        {
            throw new WslcException($"conflict: unable to delete {image} (must be forced) - image is being used by stopped container x", 1);
        }

        Images.RemoveAll(i => i.Reference == image);
        return Task.CompletedTask;
    }

    /// <summary>When true, a non-forced rmi of an image with containers fails like wslc does.</summary>
    public bool RefuseInUseImages { get; set; }

    public Task<string> RunAsync(ContainerRunOptions options, CancellationToken cancellationToken = default)
    {
        Calls.Add(string.Join(' ', WslcClient.BuildRunArguments(options)));
        Containers.Add(new ContainerInfo("new1234567890abc", options.Name, options.Image, "", "running", "Up 1 second", "", ""));
        return Task.FromResult("new1234567890abc");
    }

    public Task<int> RunInteractiveAsync(ContainerRunOptions options, CancellationToken cancellationToken = default)
    {
        Calls.Add(string.Join(' ', WslcClient.BuildRunArguments(options with { Detach = false }, interactive: true)));
        return Task.FromResult(0);
    }

    public Task<int> ExecInteractiveAsync(string containerId, IReadOnlyList<string> command, CancellationToken cancellationToken = default)
    {
        Calls.Add($"exec -it {containerId} {string.Join(' ', command)}");
        return Task.FromResult(0);
    }

    public Task<int> AttachInteractiveAsync(string containerId, CancellationToken cancellationToken = default)
    {
        Calls.Add($"attach {containerId}");
        return Task.FromResult(0);
    }

    public InteractiveCommand GetExecCommand(string containerId, IReadOnlyList<string> command) =>
        new("wslc", WslcClient.BuildExecArguments(containerId, command));

    public InteractiveCommand GetAttachCommand(string containerId) => new("wslc", ["attach", containerId]);

    public InteractiveCommand GetRunCommand(ContainerRunOptions options) =>
        new("wslc", WslcClient.BuildRunArguments(options with { Detach = false }, interactive: true));

    public Task TagImageAsync(string source, string target, CancellationToken cancellationToken = default)
    {
        Calls.Add($"tag {source} {target}");
        var image = Images.First(i => i.Reference == source);
        var colon = target.LastIndexOf(':');
        Images.Add(image with { Repository = colon > 0 ? target[..colon] : target, Tag = colon > 0 ? target[(colon + 1)..] : "latest" });
        return Task.CompletedTask;
    }

    public Task PruneImagesAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("image prune");
        Images.RemoveAll(i => i.Repository == "<none>");
        return Task.CompletedTask;
    }

    public Task<string> InfoJsonAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult("""{"Client":{"Version":"3.0.5.0"},"Server":{"Sessions":[{"ID":1,"Name":"s1"}]}}""");

    public Task<string> VersionJsonAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult("""{"Client":{"Version":"3.0.5.0"}}""");

    private Task SetState(string id, string verb, string state)
    {
        Calls.Add($"{verb} {id}");
        var i = Containers.FindIndex(c => c.Id == id);
        Containers[i] = Containers[i] with { State = state, Status = state == "running" ? "Up 1 second" : "Exited (0) now" };
        return Task.CompletedTask;
    }
}
