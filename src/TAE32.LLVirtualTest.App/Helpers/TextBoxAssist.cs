using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TAE32.LLVirtualTest.App.Helpers;

/// <summary>TextBox 附加属性：占位提示、路径框首次聚焦时避免横向错位、强制 TextBoxView 垂直居中。</summary>
public static class TextBoxAssist
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.RegisterAttached(
            "Placeholder",
            typeof(string),
            typeof(TextBoxAssist),
            new FrameworkPropertyMetadata(string.Empty));

    public static string GetPlaceholder(DependencyObject element) =>
        (string)element.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(DependencyObject element, string value) =>
        element.SetValue(PlaceholderProperty, value);

    /// <summary>加载后把内部 TextBoxView 设为垂直居中，避免单行文字视觉贴底。</summary>
    public static readonly DependencyProperty CenterTextBoxViewProperty =
        DependencyProperty.RegisterAttached(
            "CenterTextBoxView",
            typeof(bool),
            typeof(TextBoxAssist),
            new PropertyMetadata(false, OnCenterTextBoxViewChanged));

    public static bool GetCenterTextBoxView(DependencyObject element) =>
        (bool)element.GetValue(CenterTextBoxViewProperty);

    public static void SetCenterTextBoxView(DependencyObject element, bool value) =>
        element.SetValue(CenterTextBoxViewProperty, value);

    private static void OnCenterTextBoxViewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        textBox.Loaded -= OnTextBoxLoadedCenterView;
        textBox.SizeChanged -= OnTextBoxSizeChangedCenterView;
        textBox.GotKeyboardFocus -= OnTextBoxGotFocusCenterView;
        if ((bool)e.NewValue)
        {
            textBox.Loaded += OnTextBoxLoadedCenterView;
            textBox.SizeChanged += OnTextBoxSizeChangedCenterView;
            textBox.GotKeyboardFocus += OnTextBoxGotFocusCenterView;
            if (textBox.IsLoaded)
                CenterTextBoxView(textBox);
        }
    }

    private static void OnTextBoxLoadedCenterView(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
            CenterTextBoxView(textBox);
    }

    private static void OnTextBoxSizeChangedCenterView(object sender, SizeChangedEventArgs e)
    {
        if (sender is TextBox textBox)
            CenterTextBoxView(textBox);
    }

    private static void OnTextBoxGotFocusCenterView(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox textBox)
            CenterTextBoxView(textBox);
    }

    private static void CenterTextBoxView(TextBox textBox)
    {
        textBox.Dispatcher.BeginInvoke(() =>
        {
            if (textBox.Template?.FindName("PART_ContentHost", textBox) is not DependencyObject host)
                return;

            WalkAndCenterTextBoxView(host);
        }, DispatcherPriority.Loaded);
    }

    private static void WalkAndCenterTextBoxView(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe && child.GetType().Name == "TextBoxView")
                fe.VerticalAlignment = VerticalAlignment.Center;

            WalkAndCenterTextBoxView(child);
        }
    }

    /// <summary>
    /// 路径/表单框：未聚焦时点进框不要按「完整长文本」的坐标落光标，
    /// 否则 ScrollViewer 会横向滚走，左边看起来空一截。
    /// </summary>
    public static readonly DependencyProperty FocusScrollHomeProperty =
        DependencyProperty.RegisterAttached(
            "FocusScrollHome",
            typeof(bool),
            typeof(TextBoxAssist),
            new PropertyMetadata(false, OnFocusScrollHomeChanged));

    public static bool GetFocusScrollHome(DependencyObject element) =>
        (bool)element.GetValue(FocusScrollHomeProperty);

    public static void SetFocusScrollHome(DependencyObject element, bool value) =>
        element.SetValue(FocusScrollHomeProperty, value);

    private static void OnFocusScrollHomeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        textBox.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
        textBox.GotKeyboardFocus -= OnGotKeyboardFocus;
        if ((bool)e.NewValue)
        {
            textBox.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            textBox.GotKeyboardFocus += OnGotKeyboardFocus;
        }
    }

    private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox textBox || textBox.IsKeyboardFocusWithin)
            return;

        textBox.Focus();
        ScrollHome(textBox);
        e.Handled = true;
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox textBox)
            ScrollHome(textBox);
    }

    private static void ScrollHome(TextBox textBox)
    {
        textBox.Dispatcher.BeginInvoke(() =>
        {
            textBox.CaretIndex = 0;
            textBox.ScrollToHome();
            if (textBox.Template?.FindName("PART_ContentHost", textBox) is ScrollViewer viewer)
                viewer.ScrollToHorizontalOffset(0);
        }, DispatcherPriority.Input);
    }
}
