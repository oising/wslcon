using Nexer.Ui;
using Nexer.Ui.Controls;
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
}
