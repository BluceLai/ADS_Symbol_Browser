using AdsSymbolBrowser.ViewModels;

namespace AdsSymbolBrowser.Models;

public sealed class SymbolRow : ObservableObject
{
    public SymbolRow(
        string name,
        string path,
        string typeName,
        string category,
        string access,
        string comment,
        bool canWatch)
    {
        Name = name;
        Path = path;
        TypeName = typeName;
        Category = category;
        Access = access;
        Comment = comment;
        CanWatch = canWatch;
    }

    public string Name { get; }

    public string Path { get; }

    public string TypeName { get; }

    public string Category { get; }

    public string Access { get; }

    public string Comment { get; }

    public bool CanWatch { get; }
}
