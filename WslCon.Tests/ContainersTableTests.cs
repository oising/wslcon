using Nexer.Ui.Testing;
using WslCon.Services;
using WslCon.ViewModels;
using WslCon.Views;

namespace WslCon.Tests;

public class ContainersTableTests
{
    private static readonly ContainerInfo Running =
        new("aaa111bbb222ccc333", "web", "nginx:latest", "nginx", "running", "Up 5 minutes", "", "127.0.0.1:8080->80/tcp");

    private static readonly ContainerInfo Stopped =
        new("bbb222", "db", "postgres:16", "postgres", "exited", "Exited (0)", "", "");

    [Theory]
    [InlineData(40)]
    [InlineData(77)]
    [InlineData(118)]
    [InlineData(200)]
    public void ColumnsFillTheAvailableWidth(int width)
    {
        var columns = ContainerColumns.For(width);

        Assert.Equal(width, columns.Columns.Sum(c => c.Width) + columns.Columns.Count - 1);
        Assert.Equal(width, columns.Header.Length);
        Assert.Equal(width, columns.Format(Running, null).Length);
    }

    [Fact]
    public void SpareWidthGoesToNameImageAndPorts()
    {
        var narrow = ContainerColumns.For(100);
        var wide = ContainerColumns.For(160);

        foreach (var c in new[] { ContainerColumn.Name, ContainerColumn.Image, ContainerColumn.Ports })
            Assert.True(wide.WidthOf(c) > narrow.WidthOf(c), c.ToString());
        foreach (var c in new[] { ContainerColumn.State, ContainerColumn.Status, ContainerColumn.Cpu, ContainerColumn.Mem, ContainerColumn.Id })
            Assert.Equal(narrow.WidthOf(c), wide.WidthOf(c));
    }

    [Fact]
    public void NarrowWidthsDropLeastImportantColumnsFirst()
    {
        var standard = ContainerColumns.For(ContainerColumns.DefaultWidth);
        Assert.Equal(0, standard.WidthOf(ContainerColumn.Id));
        Assert.True(standard.WidthOf(ContainerColumn.Ports) >= 8);
        Assert.True(standard.WidthOf(ContainerColumn.Cpu) > 0);

        var tiny = ContainerColumns.For(40);
        Assert.Equal([ContainerColumn.Name, ContainerColumn.Image, ContainerColumn.State, ContainerColumn.Cpu], tiny.Columns.Select(c => c.Column));

        Assert.True(ContainerColumns.For(120).WidthOf(ContainerColumn.Id) == 12);
    }

    [Fact]
    public void RowsShowStatsForRunningContainersAndDashOtherwise()
    {
        var columns = ContainerColumns.For(120);
        var stats = new ContainerStats("aaa111bbb222", "web", "2.50%", "64MiB / 1GiB", "6%", "", "", "1");

        var running = columns.Format(Running, stats);
        var stopped = columns.Format(Stopped, stats);

        Assert.Contains("2.50%", running, StringComparison.Ordinal);
        Assert.Contains("64MiB ", running, StringComparison.Ordinal);
        Assert.Contains("127.0.0.1:8080", running, StringComparison.Ordinal);
        Assert.DoesNotContain("2.50%", stopped, StringComparison.Ordinal);
        Assert.Contains(" -  ", stopped, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatsFailureDoesNotBreakListing()
    {
        var client = new FakeWslcClient { StatsError = new WslcException("stats not supported", 1) };
        var vm = new ContainersViewModel(client) { TableWidth = 120 };

        await vm.RefreshAsync();

        Assert.Equal(2, vm.Containers.Count);
        Assert.False(vm.StatsAvailable);
        Assert.Contains("2 containers, 1 running (stats unavailable)", vm.Status, StringComparison.Ordinal);
        Assert.Null(vm.Containers[0].Stats);

        client.StatsError = null;
        await vm.RefreshAsync();

        Assert.True(vm.StatsAvailable);
        Assert.Equal("1.25%", vm.Containers[0].Stats?.CpuPercent);
        Assert.Null(vm.Containers[1].Stats);
    }

    [Fact]
    public void ContainersWindowShowsStatsAndPorts()
    {
        var app = new App(new FakeWslcClient()) { ConfirmExit = false };
        app.OpenContainers();
        var d = new UiDriver(app, 80, 25);

        var text = d.Text();
        Assert.Contains("CPU %", text, StringComparison.Ordinal);
        Assert.Contains("1.25%", text, StringComparison.Ordinal);
        Assert.Contains("17.78MiB", text, StringComparison.Ordinal);
        Assert.Contains("PORTS", text, StringComparison.Ordinal);
        Assert.Contains("127.0.0", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderAndRowsReformatWhenTheWindowResizes()
    {
        var app = new App(new FakeWslcClient()) { ConfirmExit = false };
        app.OpenContainers();
        var d = new UiDriver(app, 140, 30);
        var w = (ContainersWindow)app.ActiveWindow!;
        Assert.Equal(77, w.ViewModel.TableWidth);
        Assert.DoesNotContain("CONTAINER ID", d.Text(), StringComparison.Ordinal);

        w.Width = 138;
        w.Center();
        d.Pump();

        Assert.Equal(w.ContainerList.Width - 1, w.ViewModel.TableWidth);
        Assert.True(w.ViewModel.TableWidth > 77);
        var text = d.Text();
        Assert.Contains("CONTAINER ID", text, StringComparison.Ordinal);
        Assert.Contains("127.0.0.1:8080->80/tcp", text, StringComparison.Ordinal);
        Assert.Equal(w.ViewModel.TableWidth, w.ViewModel.Containers[0].Display.Length);
    }
}
