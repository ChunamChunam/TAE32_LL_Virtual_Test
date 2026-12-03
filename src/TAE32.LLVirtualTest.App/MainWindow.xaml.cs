using System.Windows;
using System.Windows.Shell;
using TAE32.LLVirtualTest.App.Helpers;
using TAE32.LLVirtualTest.App.ViewModels;

namespace TAE32.LLVirtualTest.App;

public partial class MainWindow : Window
{
    /// <summary>窗口硬下限（DIP）：侧栏 + 内容区可用的最小设计尺寸。</summary>
    public const double DesignMinWidth = 1024;
    public const double DesignMinHeight = 640;

    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        WindowMaximizeFix.Attach(this);
        Loaded += OnLoaded;
        SourceInitialized += (_, _) =>
        {
            ApplyMinSize();
            UpdateChromeForWindowState();
        };
        DpiChanged += (_, _) =>
        {
            ApplyMinSize();
            if (WindowState == WindowState.Maximized)
            {
                WindowMaximizeFix.PrepareChromeForMaximize(this);
                WindowState = WindowState.Normal;
                WindowState = WindowState.Maximized;
            }
        };
        UpdateChromeForWindowState();
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            WindowMaximizeFix.RestoreChromeForNormal(this);
        }
        else
        {
            // 必须在改 WindowState 之前清掉边框，否则 GETMINMAXINFO 仍按边框外扩，高 DPI 会盖住任务栏
            WindowMaximizeFix.PrepareChromeForMaximize(this);
            WindowState = WindowState.Maximized;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object sender, EventArgs e)
    {
        // 双击标题栏最大化时也会进这里
        if (WindowState == WindowState.Maximized)
            WindowMaximizeFix.PrepareChromeForMaximize(this);
        else if (WindowState == WindowState.Normal)
            WindowMaximizeFix.RestoreChromeForNormal(this);

        UpdateChromeForWindowState();
    }

    private void UpdateChromeForWindowState()
    {
        UpdateMaximizeGlyph();
        UpdateChromeResizeBorder();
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

    private void UpdateChromeResizeBorder()
    {
        var chrome = WindowChrome.GetWindowChrome(this);
        if (chrome is null) return;
        if (WindowState == WindowState.Maximized)
        {
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(0);
        }
        else
        {
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(1);
        }
    }

    private void UpdateResizeMargin()
    {
        if (RootChromeBorder is null) return;
        RootChromeBorder.Margin = new Thickness(0);
    }

    /// <summary>
    /// 固定最小宽高 = DesignMin*；仅当工作区更小时临时降到工作区。
    /// 高 DPI 下 MinTrack 还会再钳到工作区像素，避免挤掉任务栏。
    /// </summary>
    private void ApplyMinSize()
    {
        var work = SystemParameters.WorkArea;
        MinWidth = work.Width < DesignMinWidth
            ? Math.Max(720, work.Width - 8)
            : DesignMinWidth;
        MinHeight = work.Height < DesignMinHeight
            ? Math.Max(480, work.Height - 8)
            : DesignMinHeight;

        if (WindowState == WindowState.Normal)
        {
            if (Width < MinWidth) Width = MinWidth;
            if (Height < MinHeight) Height = MinHeight;
            if (Width > work.Width) Width = Math.Max(MinWidth, work.Width - 16);
            if (Height > work.Height) Height = Math.Max(MinHeight, work.Height - 16);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyMinSize();
        UpdateChromeForWindowState();
        var summary = Tag as string;
        await _viewModel.InitializeAsync(summary);
    }
}
