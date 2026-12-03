using System.Windows;
using System.Windows.Shell;
using TAE32.LLVirtualTest.App.ViewModels;

namespace TAE32.LLVirtualTest.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        Loaded += OnLoaded;
        SourceInitialized += (_, _) => UpdateChromeForWindowState();
        UpdateChromeForWindowState();
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object sender, EventArgs e) => UpdateChromeForWindowState();

    private void UpdateChromeForWindowState()
    {
        UpdateMaximizeGlyph();
        UpdateResizeMargin();
    }

    private void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph is null || RestoreGlyph is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeGlyph.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreGlyph.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
        MaximizeButton.ToolTip = maximized ? "还原" : "最大化";
    }

    /// <summary>
    /// Normal: flush to edges (no fake outer frame). Maximized: inset so content stays in the work area.
    /// Resize uses WindowChrome hit-testing, not a visible margin gap.
    /// </summary>
    private void UpdateResizeMargin()
    {
        if (RootChromeBorder is null) return;

        if (WindowState == WindowState.Maximized)
        {
            var frame = SystemParameters.WindowResizeBorderThickness;
            var thick = Math.Max(frame.Left, Math.Max(frame.Top, Math.Max(frame.Right, frame.Bottom)));
            if (thick < 1) thick = 7;
            RootChromeBorder.Margin = new Thickness(thick);
        }
        else
        {
            RootChromeBorder.Margin = new Thickness(0);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateChromeForWindowState();
        var summary = Tag as string;
        await _viewModel.InitializeAsync(summary);
    }
}
