using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SkinHolderDesktop.Views.Shared;

public partial class LoadErrorNotice : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(LoadErrorNotice));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(LoadErrorNotice));

    public LoadErrorNotice() => InitializeComponent();

    public string? Message
    {
        get => (string?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }
}
