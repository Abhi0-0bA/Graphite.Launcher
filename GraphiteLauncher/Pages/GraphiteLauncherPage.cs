// Publisher: Abhiraj Singh
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

internal sealed partial class GraphiteLauncherPage : ListPage
{
    private IListItem[] _items = [];

    public GraphiteLauncherPage()
    {
        Id = "org.graphite.launcher.page";
        Icon = IconHelpers.FromRelativePath("Assets/Graphite/Graphite.ico");
        Title = "Graphite Launcher";
        Name = "Open";
    }

    public void SetItems(IListItem[] items)
    {
        _items = items;
        RaiseItemsChanged(items.Length);
    }

    public override IListItem[] GetItems() => _items;
}
