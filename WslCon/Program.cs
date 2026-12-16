using WslCon;
using WslCon.Hosting;
using WslCon.Services;
using WslCon.ViewModels;
using WslCon.Views;
using Nexer.Hosting;
using Nexer.Terminal;
using Nexer.Ui;
using Nexer.Ui.Testing;

// --smoke builds every window headlessly (no wslc calls), renders one frame each and exits 0 (--dump prints frames).
if (args.Contains("--smoke"))
{
    Func<Window>[] windows =
    [
        () => new ContainersWindow(),
        () => new ImagesWindow(),
        () => new RunContainerWindow(new RunContainerViewModel("alpine:latest")),
        () => new NetworksWindow(),
        () => new VolumesWindow(),
        () => new TextViewWindow(TextViewModel.SystemInfo(NullWslcClient.Instance)),
        () => new TerminalWindow(),
    ];
    foreach (var create in windows)
    {
        var smokeApp = new App();
        smokeApp.Windows.Add(create());
        var driver = new UiDriver(smokeApp, 80, 25);
        if (args.Contains("--dump")) Console.WriteLine(driver.Text());
    }

    Console.WriteLine("smoke: OK");
    return 0;
}

string? session = null;
var sessionIndex = Array.IndexOf(args, "--session");
if (sessionIndex >= 0 && sessionIndex + 1 < args.Length) session = args[sessionIndex + 1];

SuspendableTerminalHost host;
try
{
    host = await SuspendableTerminalHost.StartAsync(new ConsoleTerminalHostOptions());
}
catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException)
{
    Console.Error.WriteLine($"Cannot start the terminal host: {ex.Message}");
    Console.Error.WriteLine("Run in an interactive VT terminal, or pass --smoke for a headless check.");
    return 2;
}

await using (host)
{
    var app = new App(new WslcClient(session: session))
    {
        TerminalHandover = host,
        TerminalSessionFactory = info => TerminalSession.StartAsync(info),
    };
    app.OpenContainers();
    await app.RunAsync(host);
}

return 0;
