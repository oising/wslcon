using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public sealed class ImageRow(ImageInfo info) : ObservableObject
{
    public static readonly string Header = Format("REPOSITORY", "TAG", "IMAGE ID", "SIZE", "CREATED");

    private ImageInfo info = info;

    public ImageInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => Format(info.Repository, info.Tag, info.Id, info.Size, info.CreatedSince);

    private static string Format(string repo, string tag, string id, string size, string created) =>
        $"{ListViewModelBase.Fit(repo, 30)} {ListViewModelBase.Fit(tag, 13)} {ListViewModelBase.Fit(id, 12)} " +
        $"{ListViewModelBase.Fit(size, 7)} {ListViewModelBase.Fit(created, 11)}";
}

public sealed class ImagesViewModel : ListViewModelBase
{
    private readonly IWslcClient client;
    private ImageRow? selected;

    public ImagesViewModel()
        : this(NullWslcClient.Instance)
    {
    }

    public ImagesViewModel(IWslcClient client)
    {
        this.client = client;
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        PullCommand = new RelayCommand(_ => _ = PullAsync(), _ => !IsBusy);
        RemoveCommand = new RelayCommand(_ => _ = RemoveAsync(), _ => !IsBusy && selected is not null);
        InspectCommand = new RelayCommand(_ => ShowInspect(), _ => selected is not null);
    }

    public string Header => ImageRow.Header;

    public ObservableCollection<ImageRow> Images { get; } = [];

    public ImageRow? Selected
    {
        get => selected;
        set
        {
            if (Set(ref selected, value)) RaiseCommandStates();
        }
    }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand PullCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public RelayCommand InspectCommand { get; }

    protected override async Task<string> LoadAsync()
    {
        var list = await client.ListImagesAsync();
        Apply(list);
        return $"{list.Count} image{(list.Count == 1 ? "" : "s")}";
    }

    private void Apply(IReadOnlyList<ImageInfo> list)
    {
        if (list.Select(i => i.Reference).SequenceEqual(Images.Select(r => r.Info.Reference)))
        {
            for (var i = 0; i < list.Count; i++) Images[i].Info = list[i];
            return;
        }

        var selectedRef = selected?.Info.Reference;
        Images.Clear();
        foreach (var info in list) Images.Add(new ImageRow(info));
        Selected = Images.FirstOrDefault(r => r.Info.Reference == selectedRef) ?? Images.FirstOrDefault();
    }

    protected override void RaiseCommandStates()
    {
        PullCommand.RaiseCanExecuteChanged();
        RemoveCommand.RaiseCanExecuteChanged();
        InspectCommand.RaiseCanExecuteChanged();
    }

    private async Task PullAsync()
    {
        var image = Ui is null ? null : await Ui.PromptAsync("Pull image", "Image (e.g. alpine:latest):", "");
        image = image?.Trim();
        if (string.IsNullOrEmpty(image)) return;
        await RunActionAsync($"Pull {image}", () => client.PullAsync(image));
    }

    private async Task RemoveAsync()
    {
        var info = selected!.Info;
        if (!await ConfirmAsync("Remove image", $"Remove image '{info.Reference}'?")) return;
        await RunActionAsync($"Remove {info.Reference}", () => client.RemoveImageAsync(info.Reference, force: false));
    }

    private void ShowInspect()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Inspect: {info.Reference}",
            async ct => JsonText.PrettyLines(await client.InspectAsync(info.Reference, ct))));
    }
}
