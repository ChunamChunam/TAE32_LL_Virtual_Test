using System.Windows;

namespace TAE32.LLVirtualTest.App.Helpers;

/// <summary>ComboBox 附加属性：空选时显示占位提示。</summary>
public static class ComboBoxAssist
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.RegisterAttached(
            "Placeholder",
            typeof(string),
            typeof(ComboBoxAssist),
            new FrameworkPropertyMetadata(string.Empty));

    public static string GetPlaceholder(DependencyObject element) =>
        (string)element.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(DependencyObject element, string value) =>
        element.SetValue(PlaceholderProperty, value);
}
