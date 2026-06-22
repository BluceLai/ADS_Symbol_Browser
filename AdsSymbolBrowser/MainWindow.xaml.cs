using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AdsSymbolBrowser.Models;
using AdsSymbolBrowser.Services;

namespace AdsSymbolBrowser;

public partial class MainWindow : Window
{
    private readonly AdsSymbolService _adsService = new();
    private readonly List<SymbolRow> _allSymbols = [];
    private readonly DispatcherTimer _watchTimer;
    private bool _isRefreshingWatch;
    private bool _isConnected;

    public MainWindow()
    {
        InitializeComponent();

        FilteredSymbols = [];
        WatchItems = [];
        DataContext = this;

        _watchTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _watchTimer.Tick += WatchTimer_Tick;

        UpdateFooter();
    }

    public ObservableCollection<SymbolRow> FilteredSymbols { get; }

    public ObservableCollection<WatchItem> WatchItems { get; }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(AmsPortTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port))
        {
            SetStatus("Port must be a number.");
            return;
        }

        await RunUiActionAsync("Connecting...", async token =>
        {
            await _adsService.ConnectAsync(AmsNetIdTextBox.Text, port, token);
            SetConnectedState(true);
            SetStatus($"Connected: {_adsService.ConnectedAddress}");
            await LoadSymbolsAsync(token);
        });
    }

    private async void LoadSymbolsButton_Click(object sender, RoutedEventArgs e)
    {
        await RunUiActionAsync("Loading symbols...", LoadSymbolsAsync);
    }

    private void DisconnectButton_Click(object sender, RoutedEventArgs e)
    {
        StopWatch();
        _adsService.Disconnect();
        _allSymbols.Clear();
        FilteredSymbols.Clear();
        SetConnectedState(false);
        SetStatus("Disconnected");
        UpdateFooter();
    }

    private void SearchTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Clear();
    }

    private void AddWatchButton_Click(object sender, RoutedEventArgs e)
    {
        AddSelectedSymbolsToWatch();
    }

    private void SymbolGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        AddSelectedSymbolsToWatch();
    }

    private void StartWatchButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(IntervalTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var interval) ||
            interval < 50)
        {
            SetStatus("Interval must be 50 ms or greater.");
            return;
        }

        _watchTimer.Interval = TimeSpan.FromMilliseconds(interval);
        _watchTimer.Start();
        StartWatchButton.IsEnabled = false;
        StopWatchButton.IsEnabled = true;
        SetStatus("Watch running");
    }

    private void StopWatchButton_Click(object sender, RoutedEventArgs e)
    {
        StopWatch();
    }

    private void RemoveWatchButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = WatchGrid.SelectedItems.Cast<WatchItem>().ToList();
        foreach (var item in selected)
        {
            WatchItems.Remove(item);
        }

        UpdateFooter();
    }

    private void ClearWatchButton_Click(object sender, RoutedEventArgs e)
    {
        WatchItems.Clear();
        StopWatch();
        UpdateFooter();
    }

    private async void WatchTimer_Tick(object? sender, EventArgs e)
    {
        if (_isRefreshingWatch || WatchItems.Count == 0)
        {
            return;
        }

        _isRefreshingWatch = true;
        try
        {
            using var timeout = new CancellationTokenSource(_watchTimer.Interval);
            foreach (var item in WatchItems.ToList())
            {
                try
                {
                    var value = await _adsService.ReadValueAsync(item.Path, timeout.Token);
                    item.Value = FormatValue(value.Value);
                    item.Status = value.Status;
                    item.LastUpdated = value.Timestamp ?? DateTimeOffset.Now;
                }
                catch (Exception ex)
                {
                    item.Status = ex.Message;
                    item.LastUpdated = DateTimeOffset.Now;
                }
            }
        }
        finally
        {
            _isRefreshingWatch = false;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _watchTimer.Stop();
        _adsService.Dispose();
        base.OnClosed(e);
    }

    private async Task LoadSymbolsAsync(CancellationToken cancellationToken)
    {
        StopWatch();
        var rows = await _adsService.LoadSymbolsAsync(cancellationToken);

        _allSymbols.Clear();
        _allSymbols.AddRange(rows);

        ApplyFilter();
        SetStatus($"Loaded {_allSymbols.Count.ToString(CultureInfo.InvariantCulture)} symbols");
        UpdateFooter();
    }

    private void ApplyFilter()
    {
        var query = SearchTextBox.Text.Trim();
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _allSymbols
            : _allSymbols
                .Where(row =>
                    row.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.TypeName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.Comment.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

        FilteredSymbols.Clear();
        foreach (var row in filtered)
        {
            FilteredSymbols.Add(row);
        }

        UpdateFooter();
    }

    private void AddSelectedSymbolsToWatch()
    {
        var selected = SymbolGrid.SelectedItems.Cast<SymbolRow>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        var existing = WatchItems.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var row in selected.Where(row => row.CanWatch))
        {
            if (!existing.Add(row.Path))
            {
                continue;
            }

            WatchItems.Add(new WatchItem(row.Path, row.TypeName));
            added++;
        }

        StartWatchButton.IsEnabled = WatchItems.Count > 0 && _isConnected && !_watchTimer.IsEnabled;
        SetStatus(added == 0 ? "No readable value symbols selected." : $"Added {added.ToString(CultureInfo.InvariantCulture)} watch item(s)");
        UpdateFooter();
    }

    private async Task RunUiActionAsync(string workingStatus, Func<CancellationToken, Task> action)
    {
        SetBusy(true);
        SetStatus(workingStatus);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await action(timeout.Token);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
        finally
        {
            SetBusy(false);
            StartWatchButton.IsEnabled = WatchItems.Count > 0 && _isConnected && !_watchTimer.IsEnabled;
        }
    }

    private void StopWatch()
    {
        _watchTimer.Stop();
        StartWatchButton.IsEnabled = WatchItems.Count > 0 && _isConnected;
        StopWatchButton.IsEnabled = false;
        if (WatchItems.Count > 0)
        {
            SetStatus("Watch stopped");
        }
    }

    private void SetConnectedState(bool isConnected)
    {
        _isConnected = isConnected;
        ConnectButton.IsEnabled = !isConnected;
        LoadSymbolsButton.IsEnabled = isConnected;
        DisconnectButton.IsEnabled = isConnected;
        AmsNetIdTextBox.IsEnabled = !isConnected;
        AmsPortTextBox.IsEnabled = !isConnected;
    }

    private void SetBusy(bool isBusy)
    {
        Mouse.OverrideCursor = isBusy ? Cursors.Wait : null;
        ConnectButton.IsEnabled = !isBusy && !_isConnected;
        LoadSymbolsButton.IsEnabled = !isBusy && _isConnected;
        DisconnectButton.IsEnabled = !isBusy && _isConnected;
    }

    private void SetStatus(string status)
    {
        StatusTextBlock.Text = status;
    }

    private void UpdateFooter()
    {
        FooterTextBlock.Text =
            $"{FilteredSymbols.Count.ToString(CultureInfo.InvariantCulture)} shown / {_allSymbols.Count.ToString(CultureInfo.InvariantCulture)} symbols, " +
            $"{WatchItems.Count.ToString(CultureInfo.InvariantCulture)} watch item(s)";
    }

    private static string FormatValue(object? value)
    {
        return value switch
        {
            null => string.Empty,
            byte[] bytes => BitConverter.ToString(bytes),
            Array array => string.Join(", ", array.Cast<object>().Select(Convert.ToString)),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }
}
