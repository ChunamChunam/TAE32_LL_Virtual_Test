using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TAE32.LLVirtualTest.App.ViewModels.Pages;
using TAE32.LLVirtualTest.Core.Entities;

namespace TAE32.LLVirtualTest.App.Views.Pages;

public partial class TestManagementPage : UserControl
{
    private INotifyCollectionChanged? _busyLog;
    private bool _busyLogStickToBottom = true;
    private bool _scrollHooked;

    public TestManagementPage()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) =>
        {
            HookBusyLogScroll();
            HookBusyLog();
        };
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_busyLog is not null)
            _busyLog.CollectionChanged -= OnBusyProcessLogChanged;
        _busyLog = null;
        HookBusyLog();
    }

    private void HookBusyLog()
    {
        if (DataContext is not TestManagementViewModel vm) return;
        if (ReferenceEquals(_busyLog, vm.BusyProcessLog)) return;

        if (_busyLog is not null)
            _busyLog.CollectionChanged -= OnBusyProcessLogChanged;

        _busyLog = vm.BusyProcessLog;
        _busyLog.CollectionChanged += OnBusyProcessLogChanged;
        _busyLogStickToBottom = true;
        ScrollBusyLogToEnd();
    }

    private void HookBusyLogScroll()
    {
        if (_scrollHooked) return;
        _scrollHooked = true;
        BusyProcessScroll.ScrollChanged += (_, e) =>
        {
            // 内容增高时的 ScrollChanged 不改贴底标记；仅用户拖动/滚轮时更新
            if (e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0)
                return;
            const double eps = 20;
            _busyLogStickToBottom =
                BusyProcessScroll.ExtentHeight <= BusyProcessScroll.ViewportHeight + eps
                || BusyProcessScroll.VerticalOffset + BusyProcessScroll.ViewportHeight
                   >= BusyProcessScroll.ExtentHeight - eps;
        };
    }

    private void OnBusyProcessLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
            _busyLogStickToBottom = true;

        if (!_busyLogStickToBottom) return;

        // 等 ItemsControl 布局完成后再滚到底
        Dispatcher.BeginInvoke(ScrollBusyLogToEnd, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ScrollBusyLogToEnd()
    {
        BusyProcessScroll.UpdateLayout();
        BusyProcessScroll.ScrollToEnd();
    }

    /// <summary>遮罩在外部 ScrollViewer 里时，保证滚轮只滚日志区。</summary>
    private void OnBusyProcessScrollWheel(object sender, MouseWheelEventArgs e)
    {
        BusyProcessScroll.ScrollToVerticalOffset(BusyProcessScroll.VerticalOffset - e.Delta);
        e.Handled = true;
        const double eps = 20;
        _busyLogStickToBottom =
            BusyProcessScroll.ExtentHeight <= BusyProcessScroll.ViewportHeight + eps
            || BusyProcessScroll.VerticalOffset + BusyProcessScroll.ViewportHeight
               >= BusyProcessScroll.ExtentHeight - eps;
    }

    private void OnCaseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is TestManagementViewModel vm && sender is ListBox list && list.SelectedItem is LlTestCase c)
            vm.ToggleCaseSelectionCommand.Execute(c);
    }

    private void OnArtifactDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not TestManagementViewModel vm) return;
        if (sender is DataGrid grid && grid.SelectedItem is TestReportArtifact artifact)
            vm.OpenArtifactCommand.Execute(artifact);
    }
}
