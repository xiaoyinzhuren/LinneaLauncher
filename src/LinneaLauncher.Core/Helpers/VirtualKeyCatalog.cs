using System.Collections.ObjectModel;

namespace FufuLauncher.Helpers;

public sealed class VirtualKeyOption
{
    public int KeyCode
    {
        get;
        set;
    }

    public string KeyName
    {
        get;
        set;
    } = string.Empty;
}

public static class VirtualKeyCatalog
{
    public static ObservableCollection<VirtualKeyOption> Keys
    {
        get;
    } = new(
        Enum.GetValues<Windows.System.VirtualKey>()
            .Where(key => key != Windows.System.VirtualKey.None)
            .Select(key => new VirtualKeyOption { KeyCode = (int)key, KeyName = key.ToString() })
            .GroupBy(key => key.KeyCode).Select(group => group.First()).OrderBy(key => key.KeyCode));
}
