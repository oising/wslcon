using Nexer.Ui;
using WslCon.ViewModels;

namespace WslCon.Views;

public partial class ContainersWindow : Window, IRefreshable
{
    private UiTimer? timer;

    public ContainersWindow()
        : this(new ContainersViewModel())
    {
    }

    public ContainersWindow(ContainersViewModel viewModel)
    {
        InitializeComponent();
        viewModel.Ui = new NexerUiService(this);
        DataContext = viewModel;
        UpdateTableWidth();
    }

    public ContainersViewModel ViewModel => (ContainersViewModel)DataContext!;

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

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        UpdateTableWidth();
    }

    // The list keeps its right-most column for the scroll bar.
    private void UpdateTableWidth()
    {
        if (ContainerList is not null && DataContext is ContainersViewModel vm) vm.TableWidth = ContainerList.Width - 1;
    }

    private void OnItemActivated(object? sender, EventArgs e) => ViewModel.LogsCommand.Execute(null);
}
