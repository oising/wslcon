using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public sealed class VolumeRow(VolumeInfo info) : ObservableObject
{
    public static readonly string Header = Format("VOLUME NAME", "DRIVER", "SCOPE", "MOUNTPOINT");

    private VolumeInfo info = info;

    public VolumeInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => Format(info.Name, info.Driver, info.Scope, info.Mountpoint);

    private static string Format(string name, string driver, string scope, string mountpoint) =>
        $"{ListViewModelBase.Fit(name, 28)} {ListViewModelBase.Fit(driver, 8)} {ListViewModelBase.Fit(scope, 6)} " +
        $"{ListViewModelBase.Fit(mountpoint, 32)}";
}

public sealed class VolumesViewModel : ListViewModelBase
{
    private readonly IWslcClient client;
    private VolumeRow? selected;

    public VolumesViewModel()
        : this(NullWslcClient.Instance)
    {
    }

    public VolumesViewModel(IWslcClient client)
    {
        this.client = client;
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        CreateCommand = new RelayCommand(_ => _ = CreateAsync(), _ => !IsBusy);
        RemoveCommand = new RelayCommand(_ => _ = RemoveAsync(), _ => !IsBusy && selected is not null);
        InspectCommand = new RelayCommand(_ => ShowInspect(), _ => selected is not null);
        PruneCommand = new RelayCommand(_ => _ = PruneAsync(), _ => !IsBusy);
    }

    public string Header => VolumeRow.Header;

    public ObservableCollection<VolumeRow> Volumes { get; } = [];

    public VolumeRow? Selected
    {
        get => selected;
        set
        {
            if (Set(ref selected, value)) RaiseCommandStates();
        }
    }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand CreateCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public RelayCommand InspectCommand { get; }

    public RelayCommand PruneCommand { get; }

    protected override async Task<string> LoadAsync()
    {
        var list = await client.ListVolumesAsync();
        Apply(list);
        return $"{list.Count} volume{(list.Count == 1 ? "" : "s")}";
    }

    private void Apply(IReadOnlyList<VolumeInfo> list)
    {
        if (list.Select(v => v.Name).SequenceEqual(Volumes.Select(r => r.Info.Name)))
        {
            for (var i = 0; i < list.Count; i++) Volumes[i].Info = list[i];
            return;
        }

        var selectedName = selected?.Info.Name;
        Volumes.Clear();
        foreach (var info in list) Volumes.Add(new VolumeRow(info));
        Selected = Volumes.FirstOrDefault(r => r.Info.Name == selectedName) ?? Volumes.FirstOrDefault();
    }

    protected override void RaiseCommandStates()
    {
        CreateCommand.RaiseCanExecuteChanged();
        RemoveCommand.RaiseCanExecuteChanged();
        InspectCommand.RaiseCanExecuteChanged();
        PruneCommand.RaiseCanExecuteChanged();
    }

    private async Task CreateAsync()
    {
        if (Ui is null) return;
        var name = await Ui.PromptAsync("Create volume", "Volume name (blank = generated):", "");
        if (name is null) return;
        name = name.Trim();
        await RunActionAsync(name.Length == 0 ? "Create volume" : $"Create volume {name}", () => client.CreateVolumeAsync(name));
    }

    private async Task RemoveAsync()
    {
        var info = selected!.Info;
        if (!await ConfirmAsync("Remove volume", $"Remove volume '{info.Name}'?\nIts data will be deleted.")) return;
        await RunActionAsync($"Remove volume {info.Name}", () => client.RemoveVolumeAsync(info.Name));
    }

    private async Task PruneAsync()
    {
        if (!await ConfirmAsync("Prune volumes", "Remove all unused anonymous volumes?")) return;
        await RunActionAsync("Prune volumes", () => client.PruneVolumesAsync());
    }

    private void ShowInspect()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Inspect volume: {info.Name}",
            async ct => JsonText.PrettyLines(await client.InspectVolumeAsync(info.Name, ct))));
    }
}
