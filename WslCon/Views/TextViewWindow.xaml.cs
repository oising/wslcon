using Nexer.Ui;
using WslCon.ViewModels;

namespace WslCon.Views;

/// <summary>Shows logs, inspect JSON or system info as a scrollable list of lines.</summary>
public partial class TextViewWindow : Window, IRefreshable
{
    private UiTimer? timer;

    public TextViewWindow()
        : this(new TextViewModel())
    {
    }

    public TextViewWindow(TextViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    public TextViewModel ViewModel => (TextViewModel)DataContext!;

    public Task RefreshAsync() => ViewModel.RefreshAsync();

    protected override void OnAddedToApplication()
    {
        base.OnAddedToApplication();
        if (ViewModel.CanFollow) timer = Application!.AddTimer(App.FollowInterval, ViewModel.Tick, recurring: true);
        _ = ViewModel.RefreshAsync();
    }

    protected override void OnClosed()
    {
        timer?.Dispose();
        base.OnClosed();
    }
}
