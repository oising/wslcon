using WslCon.Services;
using WslCon.ViewModels;

namespace WslCon.Tests;

public class WslcClientParsingTests
{
    [Fact]
    public void ParsesNewlineDelimitedContainerJson()
    {
        const string json = """
            {"Command":"\"sleep 600\"","ID":"16a22b14a247","Image":"alpine","Names":"probe","Platform":{"os":"linux"},"State":"running","Status":"Up 2 seconds"}
            {"Command":"\"sh\"","ID":"9f","Image":"busybox","Names":"","State":"exited","Status":"Exited (0)"}
            """;

        var list = WslcClient.ParseContainers(json);

        Assert.Equal(2, list.Count);
        Assert.Equal("sleep 600", list[0].Command);
        Assert.True(list[0].IsRunning);
        Assert.Equal("9f", list[1].DisplayName);
        Assert.False(list[1].IsRunning);
    }

    [Fact]
    public void ImageReferenceFallsBackToIdForDanglingImages()
    {
        var list = WslcClient.ParseImages("""
            [{"ID":"7fa8","Repository":"cctt","Tag":"latest"},{"ID":"33b8","Repository":"<none>","Tag":"<none>"}]
            """);

        Assert.Equal("cctt:latest", list[0].Reference);
        Assert.Equal("33b8", list[1].Reference);
    }

    [Fact]
    public void ParsesNetworksAndVolumes()
    {
        var networks = WslcClient.ParseNetworks("""
            {"CreatedAt":"2026-11-30","Driver":"bridge","ID":"5ecaab424333","IPv6":"false","Internal":"false","Name":"bridge","Scope":"local"}
            {"Driver":"bridge","ID":"a2bed406dcf6","Internal":"true","Name":"mine","Scope":"local"}
            """);
        var volumes = WslcClient.ParseVolumes("""
            {"Driver":"guest","Mountpoint":"/var/lib/docker/volumes/v/_data","Name":"v","Scope":"local","Size":"N/A"}
            """);

        Assert.True(networks[0].IsBuiltIn);
        Assert.False(networks[1].IsBuiltIn);
        Assert.Equal("true", networks[1].Internal);
        Assert.Equal("/var/lib/docker/volumes/v/_data", Assert.Single(volumes).Mountpoint);
    }

    [Fact]
    public void ParsesStatsJson()
    {
        var stats = WslcClient.ParseStats("""
            {"BlockIO":"16.4MB / 0B","CPUPerc":"0.50%","ID":"d8bf7ce26ab97f544f4d","MemPerc":"0.06%","MemUsage":"17.78MiB / 31.04GiB","Name":"probe","NetIO":"1.04kB / 0B","PIDs":1}
            """);

        var s = Assert.Single(stats);
        Assert.Equal("0.50%", s.CpuPercent);
        Assert.Equal("17.78MiB", s.MemUsed);
        Assert.Equal("1", s.Pids);
        Assert.True(s.Matches(new ContainerInfo("d8bf7ce26ab9", "probe", "", "", "running", "", "", "")));
        Assert.False(s.Matches(new ContainerInfo("0123", "other", "", "", "running", "", "", "")));
    }

    [Fact]
    public void EmptyOutputMeansNoItems() => Assert.Empty(WslcClient.ParseContainers("\r\n"));

    [Fact]
    public void CommandLineSplitHonoursQuotes() =>
        Assert.Equal(["sh", "-c", "echo 'hi there'", ""], CommandLine.Split("""  sh -c "echo 'hi there'" '' """));

    [Fact]
    public void CommandLineSplitPreservesEscapedQuotesAndBackslashes()
    {
        var command = "sh -c \"printf '%s\\n' \\\"hello world\\\"\" \"C:\\Program Files\\app\"";
        Assert.Equal(["sh", "-c", "printf '%s\\n' \"hello world\"", @"C:\Program Files\app"],
            CommandLine.Split(command));
    }

    [Theory]
    [InlineData("say \\\"hello\\\"", "say|\"hello\"")]
    [InlineData("'it\\'s fine'", "it's fine")]
    [InlineData("\"path\\\\\" end", "path\\\\|end")]
    [InlineData("path\\\\\\\" end", "path\\\\\"|end")]
    [InlineData("\"it\\'s fine\"", "it\\'s fine")]
    public void CommandLineSplitHandlesBackslashesAroundQuotes(string command, string expected) =>
        Assert.Equal(expected.Split('|'), CommandLine.Split(command));

    [Fact]
    public void RunOptionsPreserveEscapedQuotesInCommand()
    {
        var vm = new RunContainerViewModel("alpine") { Command = "sh -c \"echo \\\"hello world\\\"\"" };
        Assert.Equal(["sh", "-c", "echo \"hello world\""], vm.Validate()!.Command);
    }

    [Theory]
    [InlineData("80", true)]
    [InlineData("8080:80", true)]
    [InlineData("127.0.0.1:8080:80/udp", true)]
    [InlineData("8000-8010:8000-8010", true)]
    [InlineData("70000:80", false)]
    [InlineData("80:http", false)]
    public void ValidatesPortMappings(string mapping, bool valid) =>
        Assert.Equal(valid, RunContainerViewModel.IsValidPort(mapping));

    [Theory]
    [InlineData("data:/data", true)]
    [InlineData(@"C:\src:/src:ro", true)]
    [InlineData("C:/src:/src", true)]
    [InlineData("/data", false)]
    [InlineData("data:/data:bogus", false)]
    public void ValidatesVolumeMounts(string volume, bool valid) =>
        Assert.Equal(valid, RunContainerViewModel.IsValidVolume(volume));

    [Fact]
    public void RunValidationRejectsMalformedEnvironmentAndKeepsTheFirstError()
    {
        var vm = new RunContainerViewModel("alpine") { Environment = "OK=1;=bad", Name = "ok" };

        Assert.Null(vm.Validate());
        Assert.Equal("Invalid environment variable '=bad' (use KEY=VALUE).", vm.Error);

        vm.Environment = "OK=1";
        Assert.Equal(["OK=1"], vm.Validate()!.Environment);
        Assert.Equal("", vm.Error);
    }
}
