using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Orbit.Core.Localization;

namespace Orbit.App.Views;

/// <summary>ORBIT-styled modal dialogs (confirmation, text input, information).</summary>
public sealed class OrbitDialog : Window
{
    private readonly TextBox? _input;
    public string? Value => _input?.Text;

    private OrbitDialog(string title, string message, string okText, string? cancelText, string? input, bool danger)
    {
        Style = UiFactory.S("Orbit.Window");
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Title = title;

        var root = new StackPanel { Width = 420, Margin = new Thickness(28, 26, 28, 22) };
        root.Children.Add(UiFactory.Text(title, "Orbit.Text.Title"));
        if (!string.IsNullOrEmpty(message))
        {
            var m = UiFactory.Text(message, "Orbit.Text.Secondary");
            m.Margin = new Thickness(0, 10, 0, 0);
            root.Children.Add(m);
        }
        if (input is not null)
        {
            _input = new TextBox { Text = input, Margin = new Thickness(0, 16, 0, 0) };
            _input.Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); };
            root.Children.Add(_input);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        if (cancelText is not null)
        {
            var cancel = UiFactory.Button(cancelText, () => { DialogResult = false; }, "Orbit.Button.Ghost");
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            buttons.Children.Add(cancel);
        }
        var ok = UiFactory.Button(okText, () => { DialogResult = true; }, danger ? "Orbit.Button.Danger" : "Orbit.Button.Accent");
        ok.IsDefault = true;
        ok.MinWidth = 96;
        buttons.Children.Add(ok);
        root.Children.Add(buttons);

        Content = new ContentControl { Style = UiFactory.S("Orbit.WindowFrame"), Content = root };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Loaded += (_, _) => Orbit.UI.Motion.Settle(this.Content as FrameworkElement ?? this, 0.96, 200);
    }

    public static bool Confirm(string title, string message, string? okText = null, bool danger = false) =>
        new OrbitDialog(title, message, okText ?? Loc.T("common.ok"), Loc.T("common.cancel"), null, danger).ShowDialog() == true;

    public static string? Prompt(string title, string message, string initial)
    {
        var d = new OrbitDialog(title, message, Loc.T("common.ok"), Loc.T("common.cancel"), initial, false);
        return d.ShowDialog() == true ? d.Value?.Trim() : null;
    }

    public static void Info(string title, string message) =>
        new OrbitDialog(title, message, Loc.T("common.ok"), null, null, false).ShowDialog();
}
