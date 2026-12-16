using Nexer.Ui;
using Nexer.Ui.Controls;
using WslCon.Services;
using WslCon.ViewModels;

namespace WslCon.Views;

/// <summary>Windows that respond to File > Refresh (Ctrl+R).</summary>
public interface IRefreshable
{
    Task RefreshAsync();
}

/// <summary>Implements view-model UI requests with Nexer dialogs, relative to an owning window.</summary>
public sealed class NexerUiService(Window owner) : IUiService
{
    private Application App => owner.Application ?? throw new InvalidOperationException("Window is not attached.");

    public async Task<bool> ConfirmAsync(string title, string message) =>
        await MessageBox.ShowAsync(App, title, message, MessageBoxButtons.YesNo) == MessageBoxResult.Yes;

    public Task<string?> PromptAsync(string title, string label, string initialValue) =>
        InputBox.ShowAsync(App, title, label, initialValue, MessageBoxButtons.OkCancel)!;

    public void ShowText(TextViewModel viewModel) => App.Windows.Add(new TextViewWindow(viewModel));

    public async Task<ContainerRunOptions?> ShowRunDialogAsync(RunContainerViewModel viewModel)
    {
        var dialog = new RunContainerWindow(viewModel);
        App.Windows.Add(dialog);
        return await dialog.ShowModalAsync<ContainerRunOptions>();
    }

    public async Task<int> RunInTerminalAsync(string banner, Func<Task<int>> action)
    {
        var app = App;
        var handover = (app as WslCon.App)?.TerminalHandover
            ?? throw new InvalidOperationException("interactive commands need a real terminal");
        try
        {
            return await handover.RunAsync(banner, action);
        }
        finally
        {
            app.Invalidate();
        }
    }
}
