using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Stats;

namespace Evolve.Core.Content;

/// <summary>
/// All loaded, validated content. Immutable after loading. Lookups are by full ID (<c>kind/name</c>);
/// ordered lists are sorted by ID so iteration is deterministic.
/// </summary>
public sealed class ContentSet
{
    private readonly SortedDictionary<string, WeaponDef> _weapons;
    private readonly SortedDictionary<string, EnemyDef> _enemies;
    private readonly SortedDictionary<string, ItemDef> _items;
    private readonly Dictionary<string, int> _weaponIndex;
    private readonly Dictionary<string, int> _enemyIndex;

    internal ContentSet(TagRegistry tags, StatRegistry stats, IReadOnlyList<string> packs, SortedDictionary<string, WeaponDef> weapons,
                        SortedDictionary<string, EnemyDef> enemies, SortedDictionary<string, ItemDef> items, string fingerprint)
    {
        Tags = tags;
        Stats = stats;
        Packs = packs;
        _weapons = weapons;
        _enemies = enemies;
        _items = items;
        WeaponList = weapons.Values.ToArray();
        EnemyList = enemies.Values.ToArray();
        ItemList = items.Values.ToArray();
        _weaponIndex = WeaponList.Select((w, i) => (w.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _enemyIndex = EnemyList.Select((e, i) => (e.Id, i)).ToDictionary(p => p.Id, p => p.i);
        Fingerprint = fingerprint;
    }

    public TagRegistry Tags { get; }
    public StatRegistry Stats { get; }
    public IReadOnlyList<string> Packs { get; }
    public IReadOnlyList<WeaponDef> WeaponList { get; }
    public IReadOnlyList<EnemyDef> EnemyList { get; }
    public IReadOnlyList<ItemDef> ItemList { get; }

    /// <summary>Hash of every content file's path and bytes. Replays record it to detect content changes.</summary>
    public string Fingerprint { get; }

    public WeaponDef Weapon(string id) => _weapons.TryGetValue(id, out WeaponDef? w) ? w : throw new KeyNotFoundException($"unknown weapon '{id}'");
    public EnemyDef Enemy(string id) => _enemies.TryGetValue(id, out EnemyDef? e) ? e : throw new KeyNotFoundException($"unknown enemy '{id}'");
    public ItemDef Item(string id) => _items.TryGetValue(id, out ItemDef? i) ? i : throw new KeyNotFoundException($"unknown item '{id}'");

    public bool HasWeapon(string id) => _weapons.ContainsKey(id);
    public bool HasEnemy(string id) => _enemies.ContainsKey(id);
    public bool HasItem(string id) => _items.ContainsKey(id);

    internal int WeaponIndex(string id) => _weaponIndex.TryGetValue(id, out int i) ? i : throw new KeyNotFoundException(id);
    internal int EnemyIndex(string id) => _enemyIndex.TryGetValue(id, out int i) ? i : throw new KeyNotFoundException(id);
}
