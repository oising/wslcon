using Nexer.Ui.Controls;
using Nexer.Ui.Testing;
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
}
