using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using WslCon.Services;

namespace WslCon.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter)) execute(parameter);
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>UI services a view model needs (dialogs and opening viewer windows).</summary>
public interface IUiService
{
    Task<bool> ConfirmAsync(string title, string message);

    Task<string?> PromptAsync(string title, string label, string initialValue);

    void ShowText(TextViewModel viewModel);

    /// <summary>Shows the run-container dialog; returns the validated options or null when cancelled.</summary>
    Task<ContainerRunOptions?> ShowRunDialogAsync(RunContainerViewModel viewModel);

    /// <summary>Hands the terminal to an interactive process and restores the UI afterwards; returns its exit code.</summary>
    Task<int> RunInTerminalAsync(string banner, Func<Task<int>> action);

    /// <summary>
    /// Runs a command in an embedded terminal window. Returns a task for the process exit code, or null when no
    /// pseudo-terminal is available (callers then fall back to <see cref="RunInTerminalAsync"/>).
    /// </summary>
    Task<Task<int>?> OpenTerminalAsync(string title, InteractiveCommand command);
}

/// <summary>Shared state for list screens: status text, busy flag and auto-refresh.</summary>
public abstract class ListViewModelBase : ObservableObject
{
    private string status = "";
    private bool isBusy;
    private bool autoRefresh = true;
    private bool refreshing;

    public string Status { get => status; set => Set(ref status, value); }

    public bool IsBusy
    {
        get => isBusy;
        protected set
        {
            if (Set(ref isBusy, value)) RaiseCommandStates();
        }
    }

    public bool AutoRefresh { get => autoRefresh; set => Set(ref autoRefresh, value); }

    public IUiService? Ui { get; set; }

    public async Task RefreshAsync(bool reportStatus = true)
    {
        if (refreshing) return;
        refreshing = true;
        try
        {
            var summary = await LoadAsync();
            if (reportStatus) Status = $"{summary} - updated {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            Status = "Error: " + ex.Message;
        }
        finally
        {
            refreshing = false;
            RaiseCommandStates();
        }
    }

    /// <summary>Called by the auto-refresh timer; skipped while an action is running.</summary>
    public void Tick()
    {
        if (AutoRefresh && !IsBusy) _ = RefreshAsync();
    }

    /// <summary>Loads the data and returns a short summary for the status line.</summary>
    protected abstract Task<string> LoadAsync();

    protected abstract void RaiseCommandStates();

    /// <summary>Runs <paramref name="action"/> with busy/status handling; returns false if it failed.</summary>
    protected async Task<bool> RunActionAsync(string description, Func<Task> action)
    {
        IsBusy = true;
        Status = description + "...";
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Status = $"{description} failed: {ex.Message}";
            IsBusy = false;
            await RefreshAsync(reportStatus: false);
            return false;
        }

        IsBusy = false;
        await RefreshAsync(reportStatus: false);
        Status = $"{description}: done";
        return true;
    }

    protected Task<bool> ConfirmAsync(string title, string message) =>
        Ui?.ConfirmAsync(title, message) ?? Task.FromResult(true);

    internal static string Fit(string text, int width)
    {
        text = text.ReplaceLineEndings(" ");
        return text.Length > width ? text[..(width - 1)] + "~" : text.PadRight(width);
    }
}

internal static class JsonText
{
    /// <summary>Re-indents JSON for display; returns the input unchanged if it does not parse.</summary>
    public static IReadOnlyList<string> PrettyLines(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var text = JsonSerializer.Serialize(doc.RootElement, Indented);
            return SplitLines(text);
        }
        catch (JsonException)
        {
            return SplitLines(json);
        }
    }

    /// <summary>Flattens JSON into "Path.To.Key: value" lines.</summary>
    public static IEnumerable<string> Flatten(string json, string prefix = "")
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return SplitLines(json);
        }

        using (doc)
        {
            var lines = new List<string>();
            Walk(doc.RootElement, prefix, lines);
            return lines;
        }
    }

    public static IReadOnlyList<string> SplitLines(string text) =>
        text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');

    private static void Walk(JsonElement element, string path, List<string> lines)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in element.EnumerateObject())
                    Walk(p.Value, path.Length == 0 ? p.Name : $"{path}.{p.Name}", lines);
                break;
            case JsonValueKind.Array:
                var i = 0;
                foreach (var item in element.EnumerateArray()) Walk(item, $"{path}[{i++}]", lines);
                if (i == 0) lines.Add($"{path}: []");
                break;
            case JsonValueKind.String:
                lines.Add($"{path}: {element.GetString()}");
                break;
            default:
                lines.Add($"{path}: {element.GetRawText()}");
                break;
        }
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
}
