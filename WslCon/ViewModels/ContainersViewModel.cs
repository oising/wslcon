using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public sealed class ContainerRow(ContainerInfo info) : ObservableObject
{
    public static readonly string Header = Format("NAME", "IMAGE", "STATE", "STATUS", "CONTAINER ID");

    private ContainerInfo info = info;

    public ContainerInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => Format(info.DisplayName, info.Image, info.State, info.Status, info.Id.Length > 12 ? info.Id[..12] : info.Id);

    private static string Format(string name, string image, string state, string status, string id) =>
        $"{ListViewModelBase.Fit(name, 18)} {ListViewModelBase.Fit(image, 22)} {ListViewModelBase.Fit(state, 9)} " +
        $"{ListViewModelBase.Fit(status, 12)} {ListViewModelBase.Fit(id, 12)}";
}

public sealed class ContainersViewModel : ListViewModelBase
{
    private readonly IWslcClient client;
    private ContainerRow? selected;
    private bool showAll = true;

    public ContainersViewModel()
        : this(NullWslcClient.Instance)
    {
    }

    public ContainersViewModel(IWslcClient client)
    {
        this.client = client;
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        StartCommand = new RelayCommand(_ => _ = Act("Start", client.StartAsync), _ => CanAct(running: false));
        StopCommand = new RelayCommand(_ => _ = Act("Stop", client.StopAsync), _ => CanAct(running: true));
        RestartCommand = new RelayCommand(_ => _ = Act("Restart", client.RestartAsync), _ => CanAct(running: true));
        KillCommand = new RelayCommand(_ => _ = Act("Kill", client.KillAsync), _ => CanAct(running: true));
        RemoveCommand = new RelayCommand(_ => _ = RemoveAsync(), _ => CanAct(running: null));
        LogsCommand = new RelayCommand(_ => ShowLogs(), _ => selected is not null);
        InspectCommand = new RelayCommand(_ => ShowInspect(), _ => selected is not null);
    }

    public string Header => ContainerRow.Header;

    public ObservableCollection<ContainerRow> Containers { get; } = [];

    public ContainerRow? Selected
    {
        get => selected;
        set
        {
            if (Set(ref selected, value)) RaiseCommandStates();
        }
    }

    /// <summary>Include stopped containers (<c>wslc list --all</c>).</summary>
    public bool ShowAll
    {
        get => showAll;
        set
        {
            if (Set(ref showAll, value)) _ = RefreshAsync();
        }
    }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand StartCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand RestartCommand { get; }

    public RelayCommand KillCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public RelayCommand LogsCommand { get; }

    public RelayCommand InspectCommand { get; }

    protected override async Task<string> LoadAsync()
    {
        var list = await client.ListContainersAsync(ShowAll);
        Apply(list);
        var running = list.Count(c => c.IsRunning);
        return $"{list.Count} container{(list.Count == 1 ? "" : "s")}, {running} running";
    }

    private void Apply(IReadOnlyList<ContainerInfo> list)
    {
        if (list.Select(c => c.Id).SequenceEqual(Containers.Select(r => r.Info.Id)))
        {
            for (var i = 0; i < list.Count; i++) Containers[i].Info = list[i];
            return;
        }

        var selectedId = selected?.Info.Id;
        Containers.Clear();
        foreach (var info in list) Containers.Add(new ContainerRow(info));
        Selected = Containers.FirstOrDefault(r => r.Info.Id == selectedId) ?? Containers.FirstOrDefault();
    }

    protected override void RaiseCommandStates()
    {
        foreach (var c in new[] { StartCommand, StopCommand, RestartCommand, KillCommand, RemoveCommand, LogsCommand, InspectCommand })
            c.RaiseCanExecuteChanged();
    }

    private bool CanAct(bool? running) =>
        !IsBusy && selected is not null && (running is null || selected.Info.IsRunning == running);

    private Task Act(string verb, Func<string, CancellationToken, Task> action)
    {
        var info = selected!.Info;
        return RunActionAsync($"{verb} {info.DisplayName}", () => action(info.Id, CancellationToken.None));
    }

    private async Task RemoveAsync()
    {
        var info = selected!.Info;
        var message = info.IsRunning
            ? $"Container '{info.DisplayName}' is running.\nForce-remove it?"
            : $"Remove container '{info.DisplayName}'?";
        if (!await ConfirmAsync("Remove container", message)) return;
        await RunActionAsync($"Remove {info.DisplayName}", () => client.RemoveContainerAsync(info.Id, force: info.IsRunning));
    }

    private void ShowLogs()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Logs: {info.DisplayName}",
            ct => client.LogsAsync(info.Id, 1000, ct),
            canFollow: true));
    }

    private void ShowInspect()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Inspect: {info.DisplayName}",
            async ct => JsonText.PrettyLines(await client.InspectAsync(info.Id, ct))));
    }
}
