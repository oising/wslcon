using Nexer.Ui;
using WslCon.ViewModels;

namespace WslCon.Views;

public partial class ImagesWindow : Window, IRefreshable
{
    private UiTimer? timer;

    public ImagesWindow()
        : this(new ImagesViewModel())
    {
    }

    public ImagesWindow(ImagesViewModel viewModel)
    {
        InitializeComponent();
        viewModel.Ui = new NexerUiService(this);
        DataContext = viewModel;
    }

    public ImagesViewModel ViewModel => (ImagesViewModel)DataContext!;

    public Task RefreshAsync() => ViewModel.RefreshAsync();

    protected override void OnAddedToApplication()
    {
        base.OnAddedToApplication();
        timer = Application!.AddTimer(App.RefreshInterval, ViewModel.Tick, recurring: true);
        _ = ViewModel.RefreshAsync();
    }

    protected override void OnClosed()
    {
        timer?.Dispose();
        base.OnClosed();
    }

    private void OnItemActivated(object? sender, EventArgs e) => ViewModel.InspectCommand.Execute(null);
}
