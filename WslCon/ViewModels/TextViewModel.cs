using System.Collections.ObjectModel;
using WslCon.Services;

namespace WslCon.ViewModels;

/// <summary>A read-only, refreshable list of text lines (logs, inspect output, system info).</summary>
public sealed class TextViewModel : ObservableObject
{
    private readonly Func<CancellationToken, Task<IReadOnlyList<string>>> loader;
    private string title;
    private string status = "";
    private bool follow;
    private int selectedIndex = -1;
    private bool loading;

    public TextViewModel()
        : this("Text", _ => Task.FromResult<IReadOnlyList<string>>([]))
    {
    }

    public TextViewModel(string title, Func<CancellationToken, Task<IReadOnlyList<string>>> loader, bool canFollow = false)
    {
        this.title = title;
        this.loader = loader;
        CanFollow = canFollow;
        follow = canFollow;
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
    }

    public static TextViewModel SystemInfo(IWslcClient client) =>
        new("System information", async ct =>
        {
            var lines = new List<string> { "[info]" };
            lines.AddRange(JsonText.Flatten(await client.InfoJsonAsync(ct)));
            lines.Add("");
            lines.Add("[version]");
            lines.AddRange(JsonText.Flatten(await client.VersionJsonAsync(ct)));
            return lines;
        });

    public string Title { get => title; set => Set(ref title, value); }

    public ObservableCollection<string> Lines { get; } = [];

    public string Status { get => status; set => Set(ref status, value); }

    public bool CanFollow { get; }

    /// <summary>Keep polling and keep the last line selected.</summary>
    public bool Follow { get => follow; set => Set(ref follow, value); }

    public int SelectedIndex { get => selectedIndex; set => Set(ref selectedIndex, value); }

    public RelayCommand RefreshCommand { get; }

    public void Tick()
    {
        if (CanFollow && Follow) _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (loading) return;
        loading = true;
        try
        {
            var lines = await loader(CancellationToken.None);
            Update(lines);
            Status = $"{Lines.Count} line{(Lines.Count == 1 ? "" : "s")} - updated {DateTime.Now:HH:mm:ss}";
            if (Follow || SelectedIndex < 0) SelectedIndex = Follow ? Lines.Count - 1 : (Lines.Count > 0 ? 0 : -1);
        }
        catch (Exception ex)
        {
            Status = "Error: " + ex.Message;
        }
        finally
        {
            loading = false;
        }
    }

    private void Update(IReadOnlyList<string> lines)
    {
        // Appending keeps the list's scroll position when new log lines arrive.
        var isPrefix = Lines.Count <= lines.Count && Lines.Select((l, i) => l == lines[i]).All(b => b);
        if (!isPrefix)
        {
            Lines.Clear();
            SelectedIndex = -1;
        }

        for (var i = Lines.Count; i < lines.Count; i++) Lines.Add(lines[i]);
    }
}
