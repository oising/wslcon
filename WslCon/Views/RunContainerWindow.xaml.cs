using Nexer.Ui;
using WslCon.ViewModels;

namespace WslCon.Views;

/// <summary>Modal dialog for <c>wslc run</c>; closes with <see cref="Services.ContainerRunOptions"/> when valid.</summary>
public partial class RunContainerWindow : Window
{
    public RunContainerWindow()
        : this(new RunContainerViewModel())
    {
    }

    public RunContainerWindow(RunContainerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    public RunContainerViewModel ViewModel => (RunContainerViewModel)DataContext!;

    private void OnRun(object? sender, EventArgs e)
    {
        if (ViewModel.Validate() is { } options) Close(options);
    }

    private void OnCancel(object? sender, EventArgs e) => Close();
}
