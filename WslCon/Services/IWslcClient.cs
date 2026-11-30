namespace WslCon.Services;

/// <summary>Operations the UI needs from the wslc container CLI.</summary>
public interface IWslcClient
{
    Task<IReadOnlyList<ContainerInfo>> ListContainersAsync(bool all, CancellationToken cancellationToken = default);

    /// <summary>One resource-usage snapshot for the running containers.</summary>
    Task<IReadOnlyList<ContainerStats>> StatsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ImageInfo>> ListImagesAsync(CancellationToken cancellationToken = default);

    Task StartAsync(string containerId, CancellationToken cancellationToken = default);

    Task StopAsync(string containerId, CancellationToken cancellationToken = default);

    Task RestartAsync(string containerId, CancellationToken cancellationToken = default);

    Task KillAsync(string containerId, CancellationToken cancellationToken = default);

    Task RemoveContainerAsync(string containerId, bool force, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> LogsAsync(string containerId, int tail, CancellationToken cancellationToken = default);

    Task<string> InspectAsync(string objectId, CancellationToken cancellationToken = default);

    Task PullAsync(string image, CancellationToken cancellationToken = default);

    Task RemoveImageAsync(string image, bool force, CancellationToken cancellationToken = default);

    /// <summary>Runs <c>wslc run</c> with captured output (use detached options); returns the container id.</summary>
    Task<string> RunAsync(ContainerRunOptions options, CancellationToken cancellationToken = default);

    /// <summary>Runs <c>wslc run -it</c> attached to the process console; returns the exit code.</summary>
    Task<int> RunInteractiveAsync(ContainerRunOptions options, CancellationToken cancellationToken = default);

    /// <summary>Runs <c>wslc exec -it</c> attached to the process console; returns the exit code.</summary>
    Task<int> ExecInteractiveAsync(string containerId, IReadOnlyList<string> command, CancellationToken cancellationToken = default);

    Task TagImageAsync(string source, string target, CancellationToken cancellationToken = default);

    /// <summary>Removes dangling images (<c>wslc image prune --force</c>).</summary>
    Task PruneImagesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NetworkInfo>> ListNetworksAsync(CancellationToken cancellationToken = default);

    Task CreateNetworkAsync(string name, CancellationToken cancellationToken = default);

    Task RemoveNetworkAsync(string network, CancellationToken cancellationToken = default);

    Task<string> InspectNetworkAsync(string network, CancellationToken cancellationToken = default);

    Task PruneNetworksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VolumeInfo>> ListVolumesAsync(CancellationToken cancellationToken = default);

    Task CreateVolumeAsync(string name, CancellationToken cancellationToken = default);

    Task RemoveVolumeAsync(string volume, CancellationToken cancellationToken = default);

    Task<string> InspectVolumeAsync(string volume, CancellationToken cancellationToken = default);

    Task PruneVolumesAsync(CancellationToken cancellationToken = default);

    Task<string> InfoJsonAsync(CancellationToken cancellationToken = default);

    Task<string> VersionJsonAsync(CancellationToken cancellationToken = default);
}

/// <summary>A client that has no containers or images; used by parameterless window constructors.</summary>
public sealed class NullWslcClient : IWslcClient
{
    public static readonly NullWslcClient Instance = new();

    public Task<IReadOnlyList<ContainerInfo>> ListContainersAsync(bool all, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContainerInfo>>([]);

    public Task<IReadOnlyList<ContainerStats>> StatsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContainerStats>>([]);

    public Task<IReadOnlyList<ImageInfo>> ListImagesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ImageInfo>>([]);

    public Task StartAsync(string containerId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task StopAsync(string containerId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RestartAsync(string containerId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task KillAsync(string containerId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoveContainerAsync(string containerId, bool force, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<IReadOnlyList<string>> LogsAsync(string containerId, int tail, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<string> InspectAsync(string objectId, CancellationToken cancellationToken = default) => Task.FromResult("{}");

    public Task PullAsync(string image, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoveImageAsync(string image, bool force, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<string> RunAsync(ContainerRunOptions options, CancellationToken cancellationToken = default) => Task.FromResult("");

    public Task<int> RunInteractiveAsync(ContainerRunOptions options, CancellationToken cancellationToken = default) => Task.FromResult(0);

    public Task<int> ExecInteractiveAsync(string containerId, IReadOnlyList<string> command, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task TagImageAsync(string source, string target, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task PruneImagesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<IReadOnlyList<NetworkInfo>> ListNetworksAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NetworkInfo>>([]);

    public Task CreateNetworkAsync(string name, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoveNetworkAsync(string network, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<string> InspectNetworkAsync(string network, CancellationToken cancellationToken = default) => Task.FromResult("{}");

    public Task PruneNetworksAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<IReadOnlyList<VolumeInfo>> ListVolumesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<VolumeInfo>>([]);

    public Task CreateVolumeAsync(string name, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoveVolumeAsync(string volume, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<string> InspectVolumeAsync(string volume, CancellationToken cancellationToken = default) => Task.FromResult("{}");

    public Task PruneVolumesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<string> InfoJsonAsync(CancellationToken cancellationToken = default) => Task.FromResult("{}");

    public Task<string> VersionJsonAsync(CancellationToken cancellationToken = default) => Task.FromResult("{}");
}
