using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Tests.Fakes;

/// <summary>In-memory registry. Keys are case-insensitive, like the real one.</summary>
public sealed class FakeRegistry : IRegistryReader
{
    private readonly Dictionary<string, Dictionary<string, object>> _keys = new(StringComparer.OrdinalIgnoreCase);

    private static string Id(Hive hive, string path) => $@"{hive}\{path.Trim('\\')}";

    public FakeRegistry Key(Hive hive, string path)
    {
        var parts = path.Trim('\\').Split('\\');
        for (var i = 1; i <= parts.Length; i++)
        {
            var id = Id(hive, string.Join('\\', parts[..i]));
            if (!_keys.ContainsKey(id))
            {
                _keys[id] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            }
        }

        return this;
    }

    public FakeRegistry Set(Hive hive, string path, string name, object value)
    {
        Key(hive, path);
        _keys[Id(hive, path)][name] = value;
        return this;
    }

    public bool KeyExists(Hive hive, string path) => _keys.ContainsKey(Id(hive, path));

    public IReadOnlyList<string> GetSubKeyNames(Hive hive, string path)
    {
        var prefix = Id(hive, path) + "\\";
        return _keys.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !k[prefix.Length..].Contains('\\'))
            .Select(k => k[prefix.Length..])
            .ToList();
    }

    public IReadOnlyList<string> GetValueNames(Hive hive, string path) =>
        _keys.TryGetValue(Id(hive, path), out var values) ? values.Keys.ToList() : [];

    public object? GetValue(Hive hive, string path, string name) =>
        _keys.TryGetValue(Id(hive, path), out var values) && values.TryGetValue(name, out var value) ? value : null;
}
