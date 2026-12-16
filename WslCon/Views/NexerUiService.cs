using Nexer.Terminal;
using Nexer.Terminal.Pty;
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

    public async Task<Task<int>?> OpenTerminalAsync(string title, InteractiveCommand command)
    {
        var app = App;
        if ((app as WslCon.App)?.TerminalSessionFactory is not { } factory) return null;

        // Fill the desktop between the menu bar and the status bar, up to a comfortable width.
        int width = Math.Clamp(app.ScreenWidth, 20, 122);
        int height = Math.Max(8, app.ScreenHeight - 2);
        TerminalSession session;
        try
        {
            session = await factory(new PtyStartInfo
            {
                Command = command.Executable,
                Arguments = command.Arguments,
                Columns = width - 2,
                Rows = height - 2,
            });
        }
        catch (Exception)
        {
            return null;
        }

        var window = new TerminalWindow(session, title) { Width = width, Height = height };
        void DisposeSessionOnExit(object? sender, EventArgs e) => session.Dispose();
        app.Exiting += DisposeSessionOnExit;
        window.Closed += (_, _) =>
        {
            app.Exiting -= DisposeSessionOnExit;
            session.Dispose();
        };
        window.Terminal.Exited += (_, code) =>
        {
            if (code == 0) window.Close();
        };
        app.Windows.Add(window);
        if (session.HasExited && session.ExitCode == 0) window.Close();
        return session.Completion;
    }
}
