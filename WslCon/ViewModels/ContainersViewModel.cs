using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public enum ContainerColumn { Name, Image, State, Status, Cpu, Mem, Ports, Id }

/// <summary>
/// Column widths for the containers table at a given character width. Spare width goes to NAME, IMAGE and PORTS;
/// when the width cannot fit every column's minimum, the least important columns are dropped.
/// </summary>
public sealed class ContainerColumns
{
    /// <summary>The table width the window had before responsive layout (78-column list minus the scroll bar).</summary>
    public const int DefaultWidth = 77;

    private sealed record Spec(ContainerColumn Column, string Title, int Min, int Weight);

    private static readonly Spec[] Specs =
    [
        new(ContainerColumn.Name, "NAME", 10, 3),
        new(ContainerColumn.Image, "IMAGE", 12, 4),
        new(ContainerColumn.State, "STATE", 7, 0),
        new(ContainerColumn.Status, "STATUS", 12, 0),
        new(ContainerColumn.Cpu, "CPU %", 7, 0),
        new(ContainerColumn.Mem, "MEM", 9, 0),
        new(ContainerColumn.Ports, "PORTS", 8, 3),
        new(ContainerColumn.Id, "CONTAINER ID", 12, 0),
    ];

    private static readonly ContainerColumn[] DropOrder =
        [ContainerColumn.Id, ContainerColumn.Ports, ContainerColumn.Status, ContainerColumn.Mem, ContainerColumn.Cpu];

    private ContainerColumns(int width, IReadOnlyList<(ContainerColumn Column, int Width)> columns)
    {
        Width = width;
        Columns = columns;
        Header = Format(c => Specs.First(s => s.Column == c).Title);
    }

    public int Width { get; }

    public IReadOnlyList<(ContainerColumn Column, int Width)> Columns { get; }

    public string Header { get; }

    public int WidthOf(ContainerColumn column) =>
        Columns.FirstOrDefault(c => c.Column == column) is { Width: > 0 } c ? c.Width : 0;

    public static ContainerColumns For(int width)
    {
        width = Math.Max(1, width);
        var active = Specs.ToList();
        int Needed() => active.Sum(s => s.Min) + active.Count - 1;
        foreach (var drop in DropOrder)
        {
            if (Needed() <= width) break;
            active.RemoveAll(s => s.Column == drop);
        }

        var widths = active.Select(s => s.Min).ToArray();
        var spare = width - Needed();
        if (spare > 0)
        {
            var totalWeight = active.Sum(s => s.Weight);
            var given = 0;
            for (var i = 0; i < active.Count; i++)
            {
                var extra = spare * active[i].Weight / totalWeight;
                widths[i] += extra;
                given += extra;
            }

            // Rounding leftovers go to the weighted columns in order.
            for (var i = 0; given < spare; i = (i + 1) % active.Count)
            {
                if (active[i].Weight == 0) continue;
                widths[i]++;
                given++;
            }
        }

        return new ContainerColumns(width, [.. active.Select((s, i) => (s.Column, widths[i]))]);
    }

    public string Format(ContainerInfo info, ContainerStats? stats) => Format(c => c switch
    {
        ContainerColumn.Name => info.DisplayName,
        ContainerColumn.Image => info.Image,
        ContainerColumn.State => info.State,
        ContainerColumn.Status => info.Status,
        ContainerColumn.Cpu => info.IsRunning && stats is { CpuPercent.Length: > 0 } ? stats.CpuPercent : "-",
        ContainerColumn.Mem => info.IsRunning && stats is not null && stats.MemUsed.Length > 0 ? stats.MemUsed : "-",
        ContainerColumn.Ports => info.Ports,
        ContainerColumn.Id => info.Id.Length > 12 ? info.Id[..12] : info.Id,
        _ => "",
    });

    private string Format(Func<ContainerColumn, string> text) =>
        string.Join(' ', Columns.Select(c => ListViewModelBase.Fit(text(c.Column), c.Width)));
}

public sealed class ContainerRow(ContainerInfo info, ContainerColumns columns) : ObservableObject
{
    private ContainerInfo info = info;
    private ContainerStats? stats;
    private ContainerColumns columns = columns;

    public ContainerInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    /// <summary>Latest resource usage; null for stopped containers or when stats are unavailable.</summary>
    public ContainerStats? Stats
    {
        get => stats;
        set
        {
            if (Set(ref stats, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public ContainerColumns Columns
    {
        get => columns;
        set
        {
            if (Set(ref columns, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => columns.Format(info, stats);
}
public sealed class ContainersViewModel : ListViewModelBase
{
    private readonly IWslcClient client;
    private ContainerRow? selected;
    private bool showAll = true;
    private bool statsAvailable = true;
    private ContainerColumns columns = ContainerColumns.For(ContainerColumns.DefaultWidth);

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
        ShellCommand = new RelayCommand(_ => _ = ShellAsync(), _ => CanAct(running: true));
        AttachCommand = new RelayCommand(_ => _ = AttachAsync(), _ => CanAct(running: true));
    }

    public string Header => columns.Header;

    public ContainerColumns Columns => columns;

    /// <summary>Character width available to the table; rows and header re-format when it changes.</summary>
    public int TableWidth
    {
        get => columns.Width;
        set
        {
            value = Math.Max(1, value);
            if (value == columns.Width) return;
            columns = ContainerColumns.For(value);
            foreach (var row in Containers) row.Columns = columns;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Columns));
            OnPropertyChanged(nameof(Header));
        }
    }

    /// <summary>False when the last <c>wslc stats</c> call failed (the list itself is still shown).</summary>
    public bool StatsAvailable { get => statsAvailable; private set => Set(ref statsAvailable, value); }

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

    /// <summary>Opens an interactive shell (<c>wslc exec -it</c>) in the selected running container.</summary>
    public RelayCommand ShellCommand { get; }

    /// <summary>Attaches to the selected running container's main process.</summary>
    public RelayCommand AttachCommand { get; }

    protected override async Task<string> LoadAsync()
    {
        // Stats run alongside the listing and never fail it.
        var statsTask = TryGetStatsAsync();
        var list = await client.ListContainersAsync(ShowAll);
        var stats = await statsTask;
        StatsAvailable = stats is not null;
        Apply(list, stats ?? []);
        var running = list.Count(c => c.IsRunning);
        var summary = $"{list.Count} container{(list.Count == 1 ? "" : "s")}, {running} running";
        return StatsAvailable ? summary : summary + " (stats unavailable)";
    }

    private async Task<IReadOnlyList<ContainerStats>?> TryGetStatsAsync()
    {
        try
        {
            return await client.StatsAsync();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void Apply(IReadOnlyList<ContainerInfo> list, IReadOnlyList<ContainerStats> stats)
    {
        ContainerStats? StatsFor(ContainerInfo info) => info.IsRunning ? stats.FirstOrDefault(s => s.Matches(info)) : null;

        if (list.Select(c => c.Id).SequenceEqual(Containers.Select(r => r.Info.Id)))
        {
            for (var i = 0; i < list.Count; i++)
            {
                Containers[i].Info = list[i];
                Containers[i].Stats = StatsFor(list[i]);
            }

            return;
        }

        var selectedId = selected?.Info.Id;
        Containers.Clear();
        foreach (var info in list) Containers.Add(new ContainerRow(info, columns) { Stats = StatsFor(info) });
        Selected = Containers.FirstOrDefault(r => r.Info.Id == selectedId) ?? Containers.FirstOrDefault();
    }

    protected override void RaiseCommandStates()
    {
        foreach (var c in new[] { StartCommand, StopCommand, RestartCommand, KillCommand, RemoveCommand, LogsCommand, InspectCommand, ShellCommand, AttachCommand })
            c.RaiseCanExecuteChanged();
    }

    private async Task AttachAsync()
    {
        if (Ui is null) return;
        var info = selected!.Info;
        var opened = false;
        IsBusy = true;
        try
        {
            var embedded = await Ui.OpenTerminalAsync($"Attach: {info.DisplayName}", client.GetAttachCommand(info.Id));
            int code;
            if (embedded is not null)
            {
                opened = true;
                IsBusy = false;
                Status = $"Attached to {info.DisplayName} (Shift+F10 for the menu)";
                code = await embedded;
            }
            else
            {
                code = await Ui.RunInTerminalAsync(
                    $"wslc attach {info.DisplayName} (detach or exit to return to WslCon)",
                    () => client.AttachInteractiveAsync(info.Id));
            }

            Status = $"Attach to {info.DisplayName} exited with code {code}";
        }
        catch (Exception ex)
        {
            Status = $"Attach to {info.DisplayName} failed: {ex.Message}";
        }
        finally
        {
            if (!opened) IsBusy = false;
        }
    }

    private async Task ShellAsync()
    {
        if (Ui is null) return;
        var info = selected!.Info;
        var text = await Ui.PromptAsync($"Shell: {info.DisplayName}", "Command to run (e.g. sh, bash):", "sh");
        if (text is null) return;
        var command = CommandLine.Split(text);
        if (command.Count == 0)
        {
            Status = "Shell: no command given";
            return;
        }

        var opened = false;
        IsBusy = true;
        try
        {
            var embedded = await Ui.OpenTerminalAsync($"Shell: {info.DisplayName}", client.GetExecCommand(info.Id, command));
            if (embedded is not null)
            {
                opened = true;
                IsBusy = false;
                Status = $"Opened {text.Trim()} in {info.DisplayName} (Shift+F10 for the menu)";
                Status = $"Shell in {info.DisplayName} exited with code {await embedded}";
                return;
            }

            var code = await Ui.RunInTerminalAsync(
                $"wslc exec -it {info.DisplayName} {text.Trim()} (exit the shell to return to WslCon)",
                () => client.ExecInteractiveAsync(info.Id, command));
            Status = $"Shell in {info.DisplayName} exited with code {code}";
        }
        catch (Exception ex)
        {
            Status = $"Shell in {info.DisplayName} failed: {ex.Message}";
        }
        finally
        {
            if (!opened) IsBusy = false;
        }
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
