using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public sealed class NetworkRow(NetworkInfo info) : ObservableObject
{
    public static readonly string Header = Format("NAME", "DRIVER", "SCOPE", "INTERNAL", "IPV6", "NETWORK ID");

    private NetworkInfo info = info;

    public NetworkInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display =>
        Format(info.Name, info.Driver, info.Scope, info.Internal, info.IPv6, info.Id.Length > 12 ? info.Id[..12] : info.Id);

    private static string Format(string name, string driver, string scope, string isInternal, string ipv6, string id) =>
        $"{ListViewModelBase.Fit(name, 28)} {ListViewModelBase.Fit(driver, 10)} {ListViewModelBase.Fit(scope, 7)} " +
        $"{ListViewModelBase.Fit(isInternal, 8)} {ListViewModelBase.Fit(ipv6, 5)} {ListViewModelBase.Fit(id, 12)}";
}

public sealed class NetworksViewModel : ListViewModelBase
{
    private readonly IWslcClient client;
    private NetworkRow? selected;

    public NetworksViewModel()
        : this(NullWslcClient.Instance)
    {
    }

    public NetworksViewModel(IWslcClient client)
    {
        this.client = client;
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        CreateCommand = new RelayCommand(_ => _ = CreateAsync(), _ => !IsBusy);
        RemoveCommand = new RelayCommand(_ => _ = RemoveAsync(), _ => !IsBusy && selected is { Info.IsBuiltIn: false });
        InspectCommand = new RelayCommand(_ => ShowInspect(), _ => selected is not null);
        PruneCommand = new RelayCommand(_ => _ = PruneAsync(), _ => !IsBusy);
    }

    public string Header => NetworkRow.Header;

    public ObservableCollection<NetworkRow> Networks { get; } = [];

    public NetworkRow? Selected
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
        var list = await client.ListNetworksAsync();
        Apply(list);
        return $"{list.Count} network{(list.Count == 1 ? "" : "s")}";
    }

    private void Apply(IReadOnlyList<NetworkInfo> list)
    {
        if (list.Select(n => n.Id).SequenceEqual(Networks.Select(r => r.Info.Id)))
        {
            for (var i = 0; i < list.Count; i++) Networks[i].Info = list[i];
            return;
        }

        var selectedId = selected?.Info.Id;
        Networks.Clear();
        foreach (var info in list) Networks.Add(new NetworkRow(info));
        Selected = Networks.FirstOrDefault(r => r.Info.Id == selectedId) ?? Networks.FirstOrDefault();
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
        var name = Ui is null ? null : await Ui.PromptAsync("Create network", "Network name:", "");
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        await RunActionAsync($"Create network {name}", () => client.CreateNetworkAsync(name));
    }

    private async Task RemoveAsync()
    {
        var info = selected!.Info;
        if (!await ConfirmAsync("Remove network", $"Remove network '{info.Name}'?")) return;
        await RunActionAsync($"Remove network {info.Name}", () => client.RemoveNetworkAsync(info.Name));
    }

    private async Task PruneAsync()
    {
        if (!await ConfirmAsync("Prune networks", "Remove all unused networks?")) return;
        await RunActionAsync("Prune networks", () => client.PruneNetworksAsync());
    }

    private void ShowInspect()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Inspect network: {info.Name}",
            async ct => JsonText.PrettyLines(await client.InspectNetworkAsync(info.Name, ct))));
    }
}
