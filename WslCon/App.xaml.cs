using Nexer.Terminal;
using Nexer.Terminal.Pty;
using Nexer.Ui;
using Nexer.Ui.Controls;
using WslCon.Hosting;
using WslCon.Services;
using WslCon.ViewModels;
using WslCon.Views;

namespace WslCon;

/// <summary>The application: menus and the desktop status bar are in App.xaml.</summary>
public partial class App : Application
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan FollowInterval = TimeSpan.FromSeconds(2);

    public static readonly Command Refresh = new("Refresh");
    public static readonly Command ShowContainers = new("ShowContainers");
    public static readonly Command ShowImages = new("ShowImages");
    public static readonly Command ShowNetworks = new("ShowNetworks");
    public static readonly Command ShowVolumes = new("ShowVolumes");
    public static readonly Command ShowSystemInfo = new("ShowSystemInfo");
    public static readonly Command About = new("About");

    public App()
        : this(NullWslcClient.Instance)
    {
    }

    public App(IWslcClient client)
    {
        Client = client;
        InitializeComponent();
    }

    public IWslcClient Client { get; }

    /// <summary>Gives the terminal to interactive commands (shell, attached run); null when headless.</summary>
    public ITerminalHandover? TerminalHandover { get; set; }

    /// <summary>
    /// Starts interactive commands on a pseudo-terminal shown in an embedded terminal window; null when headless.
    /// When unset or when it throws, <see cref="TerminalHandover"/> is used instead.
    /// </summary>
    public Func<PtyStartInfo, Task<TerminalSession>>? TerminalSessionFactory { get; set; }

    /// <summary>Activates the containers window, creating it if needed.</summary>
    public ContainersWindow OpenContainers() =>
        Activate<ContainersWindow>() ?? AddWindow(new ContainersWindow(new ContainersViewModel(Client)));

    /// <summary>Activates the images window, creating it if needed.</summary>
    public ImagesWindow OpenImages() =>
        Activate<ImagesWindow>() ?? AddWindow(new ImagesWindow(new ImagesViewModel(Client)));

    /// <summary>Activates the networks window, creating it if needed.</summary>
    public NetworksWindow OpenNetworks() =>
        Activate<NetworksWindow>() ?? AddWindow(new NetworksWindow(new NetworksViewModel(Client)));

    /// <summary>Activates the volumes window, creating it if needed.</summary>
    public VolumesWindow OpenVolumes() =>
        Activate<VolumesWindow>() ?? AddWindow(new VolumesWindow(new VolumesViewModel(Client)));

    public TextViewWindow OpenSystemInfo() => AddWindow(new TextViewWindow(TextViewModel.SystemInfo(Client)));

    /// <summary>The current colour theme.</summary>
    public AppTheme CurrentTheme { get; private set; } = AppTheme.Classic;

    /// <summary>Switches the colour theme and updates the View > Theme check marks.</summary>
    public void SetTheme(AppTheme theme)
    {
        CurrentTheme = theme;
        Theme = Themes.Create(theme);
        ClassicThemeItem.Checked = theme == AppTheme.Classic;
        LightThemeItem.Checked = theme == AppTheme.Light;
        DarkThemeItem.Checked = theme == AppTheme.Dark;
        Invalidate();
    }

    private void OnThemeClick(object? sender, EventArgs e) =>
        SetTheme(sender == LightThemeItem ? AppTheme.Light : sender == DarkThemeItem ? AppTheme.Dark : AppTheme.Classic);

    protected override bool OnCommand(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command == Refresh)
        {
            if (ActiveWindow is IRefreshable refreshable) _ = refreshable.RefreshAsync();
            return true;
        }

        if (command == ShowContainers)
        {
            OpenContainers();
            return true;
        }

        if (command == ShowImages)
        {
            OpenImages();
            return true;
        }

        if (command == ShowNetworks)
        {
            OpenNetworks();
            return true;
        }

        if (command == ShowVolumes)
        {
            OpenVolumes();
            return true;
        }

        if (command == ShowSystemInfo)
        {
            OpenSystemInfo();
            return true;
        }

        if (command == About)
        {
            _ = MessageBox.ShowAsync(this, "About", "WslCon\n\nA text-mode UI for the wslc container CLI.\nBuilt with Nexer.");
            return true;
        }

        return base.OnCommand(command);
    }

    private T? Activate<T>()
        where T : Window
    {
        var existing = Windows.OfType<T>().FirstOrDefault();
        if (existing is not null) ActivateWindow(existing);
        return existing;
    }

    private T AddWindow<T>(T window)
        where T : Window
    {
        Windows.Add(window);
        return window;
    }
}
