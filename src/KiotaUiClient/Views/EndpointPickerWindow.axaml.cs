using Avalonia.Controls;
using Avalonia.Interactivity;

namespace KiotaUiClient.Views;

public partial class EndpointPickerWindow : Window
{
    public EndpointPickerWindow()
    {
        InitializeComponent();
    }

    private void Ok_OnClick(object? sender, RoutedEventArgs e) => Close(true);

    private void Cancel_OnClick(object? sender, RoutedEventArgs e) => Close(false);
}
