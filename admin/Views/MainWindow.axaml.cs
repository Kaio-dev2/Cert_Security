using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace CertAdmin;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += async (_, _) =>
        {
            if (DataContext is Dashboard vm) await vm.CheckSession();
        };
        Opened += (_, _) => timer.Start();
        Closed += (_, _) =>
        {
            timer.Stop();
            (DataContext as Dashboard)?.Exit();
        };
        AddHandler(KeyDownEvent, (_, _) => (DataContext as Dashboard)?.RecordInput(), RoutingStrategies.Tunnel, true);
        AddHandler(PointerPressedEvent, (_, _) => (DataContext as Dashboard)?.RecordInput(), RoutingStrategies.Tunnel, true);
        AddHandler(PointerWheelChangedEvent, (_, _) => (DataContext as Dashboard)?.RecordInput(), RoutingStrategies.Tunnel, true);
    }

    private void ThemeChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (sender is ToggleSwitch toggle)
            RequestedThemeVariant = toggle.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private async void CopyDetails(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (DataContext is not Dashboard { CanCopy: true, Selected: { } row }) return;
        var feedback = this.FindControl<TextBlock>("CopyFeedback")!;
        try
        {
            if (Clipboard == null) throw new InvalidOperationException();
            await Clipboard.SetTextAsync($"{row.Item.Holder} • {row.Item.Type} • {row.Item.Issuer} • {row.Item.Serial} • {row.Issued} – {row.Date} • {row.Label}");
            feedback.Text = "Detalhes copiados";
        }
        catch (Exception)
        {
            feedback.Text = "Não foi possível copiar";
        }
        await Task.Delay(1800);
        feedback.Text = "";
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || DataContext is not Dashboard { SignedIn: true } vm) return;
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            await vm.Sync();
        }
        else if (vm.ShowList && e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            Query.Focus();
            Query.SelectAll();
        }
        else if (vm.ShowList && e.Key == Key.Escape)
        {
            e.Handled = true;
            vm.Clear();
        }
    }

    private void InspectRecord(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (DataContext is Dashboard vm && sender is Button { DataContext: Row item })
            vm.OpenRecord(item.Item);
    }

    private void InspectAssignment(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (DataContext is Dashboard vm && sender is Button { DataContext: Assignment link })
            vm.OpenAssignment(link.Certificate);
    }
}
