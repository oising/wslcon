using System.IO.Pipelines;
using Nexer.Terminal;
using Nexer.Terminal.Pty;
using Nexer.Ui.Controls;
using Nexer.Ui.Testing;
using WslCon.Hosting;
using WslCon.Services;
using WslCon.Views;

namespace WslCon.Tests;

public class AppTests
{
    private static (App App, FakeWslcClient Client, UiDriver Driver) Start()
    {
        var client = new FakeWslcClient();
        var app = new App(client) { ConfirmExit = false };
        app.OpenContainers();
        return (app, client, new UiDriver(app, 80, 25));
    }

    [Fact]
    public void ThemeMenuItemsAreMutuallyExclusive()
    {
        var (app, _, d) = Start();
        var classicLabel = app.Theme.GetColor("tlabel");

        d.Press("Alt+V");
        d.Press("T");
        d.Press("D");

        Assert.Equal(AppTheme.Dark, app.CurrentTheme);
        Assert.False(app.ClassicThemeItem.Checked);
        Assert.False(app.LightThemeItem.Checked);
        Assert.True(app.DarkThemeItem.Checked);
        Assert.NotEqual(classicLabel, app.Theme.GetColor("tlabel"));

        d.Press("Alt+V");
        d.Press("T");
        d.Press("D");

        Assert.Equal(AppTheme.Dark, app.CurrentTheme);
        Assert.True(app.DarkThemeItem.Checked);

        d.Press("Alt+V");
        d.Press("T");
        d.Press("C");

        Assert.Equal(AppTheme.Classic, app.CurrentTheme);
        Assert.True(app.ClassicThemeItem.Checked);
        Assert.False(app.DarkThemeItem.Checked);
        Assert.Equal(classicLabel, app.Theme.GetColor("tlabel"));
    }

    [Fact]
    public void ContainersWindowListsContainersFromWslc()
    {
        var (_, _, d) = Start();

        var text = d.Text();
        Assert.Contains("web", text, StringComparison.Ordinal);
        Assert.Contains("postgres:16", text, StringComparison.Ordinal);
        Assert.Contains("2 containers, 1 running", text, StringComparison.Ordinal);
        Assert.StartsWith("  File  View  Window  Help", d.Row(0), StringComparison.Ordinal);
    }

    [Fact]
    public void ActionButtonsFollowTheSelectedContainerState()
    {
        var (app, client, d) = Start();
        var w = (ContainersWindow)app.ActiveWindow!;

        Assert.Equal("aaa111", w.ViewModel.Selected?.Info.Id);
        Assert.False(w.StartButton.IsEffectivelyEnabled);
        Assert.True(w.StopButton.IsEffectivelyEnabled);

        d.Press("Alt+T");
        Assert.Equal(["stop aaa111"], client.Calls);
        Assert.Contains("Stop web: done", d.Text(), StringComparison.Ordinal);
        Assert.True(w.StartButton.IsEffectivelyEnabled);
        Assert.False(w.StopButton.IsEffectivelyEnabled);
    }

    [Fact]
    public void RemoveAsksForConfirmationAndForcesRunningContainers()
    {
        var (app, client, d) = Start();

        d.Press("Alt+M");
        Assert.IsType<MessageBox>(app.ActiveWindow);
        Assert.Contains("Force-remove it?", d.Text(), StringComparison.Ordinal);
        d.Press("Y");

        Assert.Equal(["remove aaa111 force=True"], client.Calls);
        var w = Assert.IsType<ContainersWindow>(app.ActiveWindow);
        Assert.Single(w.ViewModel.Containers);
    }

    [Fact]
    public void DecliningRemoveDoesNothing()
    {
        var (app, client, d) = Start();

        d.Press("Alt+M");
        d.Press("N");

        Assert.Empty(client.Calls);
        Assert.IsType<ContainersWindow>(app.ActiveWindow);
    }

    [Fact]
    public void ShowAllToggleHidesStoppedContainers()
    {
        var (app, _, d) = Start();
        var w = (ContainersWindow)app.ActiveWindow!;

        d.Press("Alt+A");

        Assert.False(w.ViewModel.ShowAll);
        Assert.Single(w.ViewModel.Containers);
        Assert.DoesNotContain("postgres:16", d.Text(), StringComparison.Ordinal);
    }

    [Fact]
    public void AutoRefreshPicksUpExternalChanges()
    {
        var (_, client, d) = Start();
        client.Containers.Add(new ContainerInfo("ccc333", "cache", "redis:7", "redis", "running", "Up", "", ""));

        d.Advance(App.RefreshInterval);

        Assert.Contains("redis:7", d.Text(), StringComparison.Ordinal);
        Assert.Contains("3 containers, 2 running", d.Text(), StringComparison.Ordinal);
    }

    [Fact]
    public void EnterOpensLogsWhichFollowNewOutput()
    {
        var (app, client, d) = Start();

        d.Press("Enter");
        var logs = Assert.IsType<TextViewWindow>(app.ActiveWindow);
        Assert.Equal("Logs: web", logs.Title);
        Assert.Contains("hello", d.Text(), StringComparison.Ordinal);
        Assert.True(logs.ViewModel.Follow);

        client.LogLines.Add("new line");
        d.Advance(App.FollowInterval);

        Assert.Equal(3, logs.ViewModel.Lines.Count);
        Assert.Equal(2, logs.LineList.SelectedIndex);
        Assert.Contains("new line", d.Text(), StringComparison.Ordinal);
    }

    [Fact]
    public void InspectShowsIndentedJson()
    {
        var (app, _, d) = Start();

        d.Press("Alt+I");

        var w = Assert.IsType<TextViewWindow>(app.ActiveWindow);
        Assert.Equal("Inspect: web", w.Title);
        Assert.Contains("\"Id\": \"aaa111\"", d.Text(), StringComparison.Ordinal);
        Assert.False(w.FollowBox.Visible);
    }

    [Fact]
    public void ImagesWindowPullsAndRemovesImages()
    {
        var (app, client, d) = Start();

        d.Press("Ctrl+I");
        var w = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        Assert.Contains("postgres", d.Text(), StringComparison.Ordinal);

        d.Press("Alt+P");
        Assert.IsType<InputBox>(app.ActiveWindow);
        d.Type("alpine:3");
        d.Press("Enter");
        Assert.Equal(["pull alpine:3"], client.Calls);
        Assert.Equal(3, w.ViewModel.Images.Count);

        d.Press("Alt+M");
        d.Press("Y");
        Assert.Equal("rmi nginx:latest", client.Calls[^1]);
        Assert.Equal(2, w.ViewModel.Images.Count);
    }

    [Fact]
    public void ViewMenuReusesExistingWindowsAndShowsSystemInfo()
    {
        var (app, _, d) = Start();

        d.Press("Ctrl+I");
        d.Press("Ctrl+K");
        Assert.IsType<ContainersWindow>(app.ActiveWindow);
        Assert.Single(app.Windows.OfType<ContainersWindow>());

        d.Press("Alt+V");
        d.Press("S");
        var info = Assert.IsType<TextViewWindow>(app.ActiveWindow);
        Assert.Equal("System information", info.Title);
        Assert.Contains("Server.Sessions[0].Name: s1", d.Text(), StringComparison.Ordinal);
    }

    [Fact]
    public void NetworksWindowCreatesRemovesAndProtectsBuiltIns()
    {
        var (app, client, d) = Start();

        d.Press("Ctrl+N");
        var w = Assert.IsType<NetworksWindow>(app.ActiveWindow);
        Assert.Contains("appnet", d.Text(), StringComparison.Ordinal);
        Assert.Equal("bridge", w.ViewModel.Selected?.Info.Name);
        Assert.False(w.RemoveButton.IsEffectivelyEnabled);

        d.Press("Alt+C");
        Assert.IsType<InputBox>(app.ActiveWindow);
        d.Type("backend");
        d.Press("Enter");
        Assert.Equal(["network create backend"], client.Calls);
        Assert.Contains("backend", d.Text(), StringComparison.Ordinal);

        w.NetworkList.SelectedIndex = 1;
        d.Pump();
        Assert.True(w.RemoveButton.IsEffectivelyEnabled);
        d.Press("Alt+M");
        d.Press("Y");
        Assert.Equal("network rm appnet", client.Calls[^1]);
        Assert.Equal(2, w.ViewModel.Networks.Count);

        d.Press("Alt+P");
        d.Press("Y");
        Assert.Equal("network prune", client.Calls[^1]);
    }

    [Fact]
    public void VolumesWindowCreatesNamedAndGeneratedVolumes()
    {
        var (app, client, d) = Start();

        d.Press("Ctrl+U");
        var w = Assert.IsType<VolumesWindow>(app.ActiveWindow);
        Assert.Contains("/var/lib/docker/volumes/data", d.Text(), StringComparison.Ordinal);

        d.Press("Alt+C");
        d.Press("Enter");
        Assert.Equal(["volume create ''"], client.Calls);

        d.Press("Alt+C");
        d.Press("Tab");
        d.Press("Tab");
        d.Press("Enter");                                      // Cancel
        Assert.IsType<VolumesWindow>(app.ActiveWindow);
        Assert.Single(client.Calls);
        Assert.Equal(2, w.ViewModel.Volumes.Count);

        d.Press("Alt+M");
        d.Press("Y");
        Assert.Equal("volume rm data", client.Calls[^1]);
        Assert.Single(w.ViewModel.Volumes);
    }

    [Fact]
    public void InspectVolumeShowsJson()
    {
        var (app, _, d) = Start();

        d.Press("Ctrl+U");
        d.Press("Enter");

        var w = Assert.IsType<TextViewWindow>(app.ActiveWindow);
        Assert.Equal("Inspect volume: data", w.Title);
        Assert.Contains("\"Driver\": \"guest\"", d.Text(), StringComparison.Ordinal);
    }

    [Fact]
    public void CtrlRRefreshesTheActiveWindow()
    {
        var (app, client, d) = Start();
        var w = (ContainersWindow)app.ActiveWindow!;
        w.ViewModel.AutoRefresh = false;
        client.Containers.RemoveAt(1);

        d.Press("Ctrl+R");

        Assert.Single(w.ViewModel.Containers);
    }

    [Fact]
    public void RunDialogIsPrefilledWithTheSelectedImageAndRunsDetached()
    {
        var (app, client, d) = Start();
        d.Press("Ctrl+I");

        d.Press("Alt+R");
        var dialog = Assert.IsType<RunContainerWindow>(app.ActiveWindow);
        Assert.Equal("nginx:latest", dialog.ViewModel.Image);
        d.Press("Tab");
        d.Type("web2");
        d.Press("Tab");
        d.Type("8080:80 127.0.0.1:443:443/tcp");
        d.Press("Tab");
        d.Type(@"C:\site:/usr/share/nginx/html:ro; data:/data");
        d.Press("Tab");
        d.Type("A=1;B=two words");
        d.Press("Tab");
        d.Type("appnet");
        d.Press("Tab");
        d.Type("nginx -g 'daemon off;'");
        d.Press("Alt+R");

        var images = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        Assert.Equal(
            [@"run --detach --name web2 --publish 8080:80 --publish 127.0.0.1:443:443/tcp --volume C:\site:/usr/share/nginx/html:ro " +
             "--volume data:/data --env A=1 --env B=two words --network appnet nginx:latest nginx -g daemon off;"],
            client.Calls);
        Assert.Equal("Started new123456789 from nginx:latest", images.ViewModel.Status);
    }

    [Fact]
    public void RunDialogShowsValidationErrorsAndStaysOpen()
    {
        var (app, client, d) = Start();
        d.Press("Ctrl+I");
        d.Press("Alt+R");
        d.Press("Tab");
        d.Press("Tab");
        d.Type("80:abc");

        d.Press("Alt+R");

        Assert.IsType<RunContainerWindow>(app.ActiveWindow);
        Assert.Contains("Invalid port mapping '80:abc'", d.Text(), StringComparison.Ordinal);
        d.Press("Alt+C");
        Assert.IsType<ImagesWindow>(app.ActiveWindow);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public void RunWithoutDetachHandsTheTerminalToWslcRun()
    {
        var (app, client, d) = Start();
        var handover = new RecordingHandover();
        app.TerminalHandover = handover;
        d.Press("Ctrl+I");
        d.Press("Alt+R");

        d.Press("Alt+D");
        d.Press("Alt+R");

        Assert.Equal(["run --interactive --tty nginx:latest"], client.Calls);
        Assert.Single(handover.Banners);
        var w = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        Assert.Equal("Run nginx:latest exited with code 0", w.ViewModel.Status);
    }

    [Fact]
    public void ShellExecsIntoRunningContainersThroughTheTerminalHandover()
    {
        var (app, client, d) = Start();
        var handover = new RecordingHandover();
        app.TerminalHandover = handover;
        var w = (ContainersWindow)app.ActiveWindow!;
        Assert.True(w.ShellButton.IsEffectivelyEnabled);

        d.Press("Alt+E");
        Assert.IsType<InputBox>(app.ActiveWindow);
        d.Press("Enter");                                      // accept the default "sh"

        Assert.Equal(["exec -it aaa111 sh"], client.Calls);
        Assert.Contains("wslc exec -it web sh", Assert.Single(handover.Banners), StringComparison.Ordinal);
        Assert.Equal("Shell in web exited with code 0", w.ViewModel.Status);

        w.ContainerList.SelectedIndex = 1;                     // db is stopped
        d.Pump();
        Assert.False(w.ShellButton.IsEffectivelyEnabled);
    }

    [Fact]
    public void ShellWithoutARealTerminalReportsAnError()
    {
        var (app, client, d) = Start();

        d.Press("Alt+E");
        d.Press("Enter");

        var w = Assert.IsType<ContainersWindow>(app.ActiveWindow);
        Assert.Empty(client.Calls);
        Assert.StartsWith("Shell in web failed:", w.ViewModel.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void RemovingAnImageInUseOffersToForceRemove()
    {
        var (app, client, d) = Start();
        client.RefuseInUseImages = true;
        d.Press("Ctrl+I");
        var w = Assert.IsType<ImagesWindow>(app.ActiveWindow);

        d.Press("Alt+M");
        d.Press("Y");
        Assert.IsType<MessageBox>(app.ActiveWindow);
        Assert.Contains("is used by a container", d.Text(), StringComparison.Ordinal);
        d.Press("Y");

        Assert.Equal(["rmi nginx:latest", "rmi --force nginx:latest"], client.Calls);
        Assert.Single(w.ViewModel.Images);
    }

    [Fact]
    public void ImagesWindowShowsContainerCountsTagsAndPrunes()
    {
        var (app, client, d) = Start();
        client.Images.Add(new ImageInfo("img9", "<none>", "<none>", "1MB", "1 day ago", "0"));
        d.Press("Ctrl+I");
        var w = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        Assert.EndsWith("CTRS", w.ViewModel.Header, StringComparison.Ordinal);
        Assert.EndsWith(" 1   ", w.ViewModel.Images[0].Display, StringComparison.Ordinal);

        d.Press("Alt+T");
        Assert.IsType<InputBox>(app.ActiveWindow);
        d.Press("End");
        d.Type("-v2");
        d.Press("Enter");
        Assert.Equal(["tag nginx:latest nginx:latest-v2"], client.Calls);
        Assert.Equal(4, w.ViewModel.Images.Count);

        d.Press("Alt+U");
        d.Press("Y");
        Assert.Equal("image prune", client.Calls[^1]);
        Assert.Equal(3, w.ViewModel.Images.Count);
    }

    [Fact]
    public void ShellOpensAnEmbeddedTerminalWhenAPseudoTerminalIsAvailable()
    {
        var (app, client, d) = Start();
        var handover = new RecordingHandover();
        var child = new FakeChild();
        app.TerminalHandover = handover;
        app.TerminalSessionFactory = child.StartAsync;
        var w = (ContainersWindow)app.ActiveWindow!;

        d.Press("Alt+E");
        d.Press("Enter");

        var terminal = PumpUntil(d, () => app.ActiveWindow as TerminalWindow);
        Assert.Equal("Shell: web", terminal.Title);
        Assert.Equal("wslc", child.Info!.Command);
        Assert.Equal(["exec", "--interactive", "--tty", "aaa111", "sh"], child.Info.Arguments);
        Assert.Equal((terminal.Width - 2, terminal.Height - 2), (child.Info.Columns, child.Info.Rows));
        Assert.Empty(handover.Banners);
        Assert.Empty(client.Calls);
        Assert.StartsWith("Opened sh in web", w.ViewModel.Status, StringComparison.Ordinal);

        child.Write("hello from sh");
        PumpUntil(d, () => d.Text().Contains("hello from sh", StringComparison.Ordinal));

        child.Exit(0);
        PumpUntil(d, () => w.ViewModel.Status == "Shell in web exited with code 0");
        Assert.DoesNotContain(app.Windows, x => x is TerminalWindow);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void EmbeddedShellExitDoesNotClearAnotherContainersAction(int exitCode)
    {
        var (app, client, d) = Start();
        var child = new FakeChild();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.StopPending = pending.Task;
        app.TerminalSessionFactory = child.StartAsync;
        var containers = (ContainersWindow)app.ActiveWindow!;
        d.Press("Alt+E");
        d.Press("Enter");
        PumpUntil(d, () => app.ActiveWindow as TerminalWindow);

        containers.ViewModel.StopCommand.Execute(null);
        Assert.True(containers.ViewModel.IsBusy);
        child.Exit(exitCode);
        PumpUntil(d, () => containers.ViewModel.Status == $"Shell in web exited with code {exitCode}");

        Assert.True(containers.ViewModel.IsBusy);
        Assert.False(containers.ViewModel.StopCommand.CanExecute(null));
        Assert.False(containers.ViewModel.ShellCommand.CanExecute(null));
        pending.SetResult();
        PumpUntil(d, () => !containers.ViewModel.IsBusy);
    }

    [Fact]
    public void RunWithoutDetachKeepsAFailedEmbeddedTerminalOpen()
    {
        var (app, _, d) = Start();
        var child = new FakeChild();
        app.TerminalSessionFactory = child.StartAsync;
        d.Press("Ctrl+I");
        var images = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        d.Press("Alt+R");
        d.Press("Alt+D");
        d.Press("Alt+R");

        var terminal = PumpUntil(d, () => app.ActiveWindow as TerminalWindow);
        Assert.Equal(["run", "--interactive", "--tty", "nginx:latest"], child.Info!.Arguments);

        child.Exit(3);
        PumpUntil(d, () => images.ViewModel.Status == "Run nginx:latest exited with code 3");
        Assert.Contains(terminal, app.Windows);
        Assert.Equal("Run: nginx:latest [exited 3]", terminal.Title);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void EmbeddedRunExitDoesNotClearAnotherImagesAction(int exitCode)
    {
        var (app, client, d) = Start();
        var child = new FakeChild();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.PullPending = pending.Task;
        app.TerminalSessionFactory = child.StartAsync;
        d.Press("Ctrl+I");
        var images = Assert.IsType<ImagesWindow>(app.ActiveWindow);
        d.Press("Alt+R");
        d.Press("Alt+D");
        d.Press("Alt+R");
        PumpUntil(d, () => app.ActiveWindow as TerminalWindow);

        app.OpenImages();
        d.Press("Alt+P");
        d.Type("alpine");
        d.Press("Enter");
        Assert.True(images.ViewModel.IsBusy);
        child.Exit(exitCode);
        PumpUntil(d, () => images.ViewModel.Status == $"Run nginx:latest exited with code {exitCode}");

        Assert.True(images.ViewModel.IsBusy);
        Assert.False(images.ViewModel.PullCommand.CanExecute(null));
        Assert.False(images.ViewModel.RunCommand.CanExecute(null));
        pending.SetResult();
        PumpUntil(d, () => !images.ViewModel.IsBusy);
    }

    [Fact]
    public void ShellFallsBackToTheHandoverWhenThePseudoTerminalCannotStart()
    {
        var (app, client, d) = Start();
        var handover = new RecordingHandover();
        app.TerminalHandover = handover;
        app.TerminalSessionFactory = _ => throw new IOException("no conpty");

        d.Press("Alt+E");
        d.Press("Enter");

        Assert.Equal(["exec -it aaa111 sh"], client.Calls);
        Assert.Single(handover.Banners);
        Assert.DoesNotContain(app.Windows, x => x is TerminalWindow);
    }

    [Fact]
    public void AttachOpensTheRunningContainersExistingProcessInATerminal()
    {
        var (app, client, d) = Start();
        var child = new FakeChild();
        app.TerminalSessionFactory = child.StartAsync;
        var w = (ContainersWindow)app.ActiveWindow!;
        Assert.True(w.AttachButton.IsEffectivelyEnabled);

        d.Press("Alt+C");

        var terminal = PumpUntil(d, () => app.ActiveWindow as TerminalWindow);
        Assert.Equal("Attach: web", terminal.Title);
        Assert.Equal("wslc", child.Info!.Command);
        Assert.Equal(["attach", "aaa111"], child.Info.Arguments);
        Assert.Empty(client.Calls);
        Assert.False(w.ViewModel.IsBusy);
        child.Write("container output");
        PumpUntil(d, () => d.Text().Contains("container output", StringComparison.Ordinal));

        child.Exit(3);
        PumpUntil(d, () => w.ViewModel.Status == "Attach to web exited with code 3");
        Assert.Contains(terminal, app.Windows);
        Assert.Equal("Attach: web [exited 3]", terminal.Title);
        terminal.Close();
        w.ContainerList.SelectedIndex = 1;
        d.Pump();
        Assert.False(w.AttachButton.IsEffectivelyEnabled);
    }

    [Fact]
    public void AttachFallsBackToConsoleHandover()
    {
        var (app, client, d) = Start();
        var handover = new RecordingHandover();
        app.TerminalHandover = handover;
        app.TerminalSessionFactory = _ => throw new IOException("no conpty");

        d.Press("Alt+C");

        Assert.Equal(["attach aaa111"], client.Calls);
        Assert.Contains("wslc attach web", Assert.Single(handover.Banners), StringComparison.Ordinal);
        var w = Assert.IsType<ContainersWindow>(app.ActiveWindow);
        Assert.Equal("Attach to web exited with code 0", w.ViewModel.Status);
    }

    [Fact]
    public void AttachWithoutATerminalReportsAnError()
    {
        var (app, _, d) = Start();
        d.Press("Alt+C");
        var w = Assert.IsType<ContainersWindow>(app.ActiveWindow);
        Assert.StartsWith("Attach to web failed:", w.ViewModel.Status, StringComparison.Ordinal);
        Assert.False(w.ViewModel.IsBusy);
    }

    [Fact]
    public void AttachCommandPreservesExecutableAndSession()
    {
        var command = new WslcClient("custom-wslc", "my session").GetAttachCommand("abc123");
        Assert.Equal("custom-wslc", command.Executable);
        Assert.Equal(["--session", "my session", "attach", "abc123"], command.Arguments);
    }

    /// <summary>Polls on the test thread (which owns the app) until the reader thread's updates are drawn.</summary>
    private static T PumpUntil<T>(UiDriver d, Func<T?> probe)
    {
        for (int i = 0; i < 500; i++)
        {
            d.Pump();
            if (probe() is { } value && !Equals(value, false)) return value;
            Thread.Sleep(10);
        }

        throw new TimeoutException("Condition not met; screen:\n" + d.Text());
    }

    /// <summary>Stands in for a process on a pseudo-terminal: records how it was started, feeds output, exits.</summary>
    private sealed class FakeChild
    {
        private readonly Pipe output = new();
        private StreamConnection? connection;

        public PtyStartInfo? Info { get; private set; }

        public Task<TerminalSession> StartAsync(PtyStartInfo info)
        {
            Info = info;
            connection = new StreamConnection(output.Reader.AsStream(), Stream.Null);
            var session = new TerminalSession(connection, info.Columns, info.Rows);
            session.Start();
            return Task.FromResult(session);
        }

        public void Write(string text) =>
            output.Writer.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text)).AsTask().GetAwaiter().GetResult();

        public void Exit(int code)
        {
            connection!.Complete(code);
            output.Writer.Complete();
        }
    }

    private sealed class RecordingHandover : ITerminalHandover
    {
        public List<string> Banners { get; } = [];

        public Task<int> RunAsync(string banner, Func<Task<int>> action)
        {
            Banners.Add(banner);
            return action();
        }
    }
}
