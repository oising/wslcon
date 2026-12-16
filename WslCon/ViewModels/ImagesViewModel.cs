using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

public sealed class ImageRow(ImageInfo info) : ObservableObject
{
    public static readonly string Header = Format("REPOSITORY", "TAG", "IMAGE ID", "SIZE", "CREATED", "CTRS");

    private ImageInfo info = info;

    public ImageInfo Info
    {
        get => info;
        set
        {
            if (Set(ref info, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => Format(info.Repository, info.Tag, info.Id, info.Size, info.CreatedSince, info.Containers);

    private static string Format(string repo, string tag, string id, string size, string created, string containers) =>
        $"{ListViewModelBase.Fit(repo, 25)} {ListViewModelBase.Fit(tag, 13)} {ListViewModelBase.Fit(id, 12)} " +
        $"{ListViewModelBase.Fit(size, 7)} {ListViewModelBase.Fit(created, 11)} {ListViewModelBase.Fit(containers, 4)}";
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
        RemoveCommand = new RelayCommand(_ => _ = RemoveAsync(force: false), _ => !IsBusy && selected is not null);
        ForceRemoveCommand = new RelayCommand(_ => _ = RemoveAsync(force: true), _ => !IsBusy && selected is not null);
        InspectCommand = new RelayCommand(_ => ShowInspect(), _ => selected is not null);
        RunCommand = new RelayCommand(_ => _ = RunAsync(), _ => !IsBusy);
        TagCommand = new RelayCommand(_ => _ = TagAsync(), _ => !IsBusy && selected is not null);
        PruneCommand = new RelayCommand(_ => _ = PruneAsync(), _ => !IsBusy);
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

    public RelayCommand ForceRemoveCommand { get; }

    public RelayCommand RunCommand { get; }

    public RelayCommand TagCommand { get; }

    public RelayCommand PruneCommand { get; }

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
        foreach (var c in new[] { PullCommand, RemoveCommand, ForceRemoveCommand, InspectCommand, RunCommand, TagCommand, PruneCommand })
            c.RaiseCanExecuteChanged();
    }

    private async Task PullAsync()
    {
        var image = Ui is null ? null : await Ui.PromptAsync("Pull image", "Image (e.g. alpine:latest):", "");
        image = image?.Trim();
        if (string.IsNullOrEmpty(image)) return;
        await RunActionAsync($"Pull {image}", () => client.PullAsync(image));
    }

    private async Task RemoveAsync(bool force)
    {
        var info = selected!.Info;
        var reference = info.Reference;
        var question = force
            ? $"Force-remove image '{reference}'?\nThis removes it even if containers use it."
            : $"Remove image '{reference}'?";
        if (!await ConfirmAsync(force ? "Force-remove image" : "Remove image", question)) return;

        var inUse = false;
        await RunActionAsync($"{(force ? "Force-remove" : "Remove")} {reference}", async () =>
        {
            try
            {
                await client.RemoveImageAsync(reference, force);
            }
            catch (WslcException ex) when (!force && ex.IsInUse)
            {
                inUse = true;
                throw;
            }
        });
        if (!inUse) return;
        if (!await ConfirmAsync("Image in use", $"'{reference}' is used by a container.\nForce-remove it anyway?")) return;
        await RunActionAsync($"Force-remove {reference}", () => client.RemoveImageAsync(reference, force: true));
    }

    private async Task RunAsync()
    {
        if (Ui is null) return;
        var options = await Ui.ShowRunDialogAsync(new RunContainerViewModel(selected?.Info.Reference ?? ""));
        if (options is null) return;

        if (options.Detach)
        {
            var id = "";
            if (await RunActionAsync($"Run {options.Image}", async () => id = await client.RunAsync(options)))
                Status = $"Started {(id.Length > 12 ? id[..12] : id)} from {options.Image}";
            return;
        }

        var opened = false;
        IsBusy = true;
        try
        {
            var embedded = await Ui.OpenTerminalAsync($"Run: {options.Image}", client.GetRunCommand(options));
            if (embedded is not null)
            {
                opened = true;
                IsBusy = false;
                Status = $"Running {options.Image} (Shift+F10 for the menu)";
                var exitCode = await embedded;
                await RefreshAsync(reportStatus: false);
                Status = $"Run {options.Image} exited with code {exitCode}";
                return;
            }

            var code = await Ui.RunInTerminalAsync(
                $"wslc run -it {options.Image} (WslCon resumes when the container exits)",
                () => client.RunInteractiveAsync(options));
            await RefreshAsync(reportStatus: false);
            Status = $"Run {options.Image} exited with code {code}";
        }
        catch (Exception ex)
        {
            Status = $"Run {options.Image} failed: {ex.Message}";
        }
        finally
        {
            if (!opened) IsBusy = false;
        }
    }

    private async Task TagAsync()
    {
        var info = selected!.Info;
        var target = Ui is null ? null : await Ui.PromptAsync("Tag image", $"New reference for {info.Reference} (name[:tag]):", info.Reference);
        target = target?.Trim();
        if (string.IsNullOrEmpty(target)) return;
        if (target.Any(char.IsWhiteSpace) || target == info.Reference)
        {
            Status = $"Tag: invalid or unchanged reference '{target}'";
            return;
        }

        await RunActionAsync($"Tag {info.Reference} as {target}", () => client.TagImageAsync(info.Reference, target));
    }

    private async Task PruneAsync()
    {
        if (!await ConfirmAsync("Prune images", "Remove all dangling (untagged) images?")) return;
        await RunActionAsync("Prune images", () => client.PruneImagesAsync());
    }

    private void ShowInspect()
    {
        var info = selected!.Info;
        Ui?.ShowText(new TextViewModel(
            $"Inspect: {info.Reference}",
            async ct => JsonText.PrettyLines(await client.InspectAsync(info.Reference, ct))));
    }
}
