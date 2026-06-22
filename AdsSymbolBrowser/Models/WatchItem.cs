using AdsSymbolBrowser.ViewModels;

namespace AdsSymbolBrowser.Models;

public sealed class WatchItem : ObservableObject
{
    private string _value = string.Empty;
    private string _status = "Idle";
    private DateTimeOffset? _lastUpdated;

    public WatchItem(string path, string typeName)
    {
        Path = path;
        TypeName = typeName;
    }

    public string Path { get; }

    public string TypeName { get; }

    public string Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public DateTimeOffset? LastUpdated
    {
        get => _lastUpdated;
        set => SetProperty(ref _lastUpdated, value);
    }
}
