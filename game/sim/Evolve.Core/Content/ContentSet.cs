using System;
using System.Collections.Generic;
using System.Linq;

namespace Evolve.Core.Content;

/// <summary>
/// All loaded, validated content. Immutable after loading. Lookups are by full ID (<c>kind/name</c>);
/// ordered lists are sorted by ID so iteration is deterministic.
/// </summary>
public sealed class ContentSet
{
    internal ContentSet(TagRegistry tags, IReadOnlyList<string> packs, SortedDictionary<string, WeaponDef> weapons,
                        SortedDictionary<string, EnemyDef> enemies, string fingerprint)
    {
        Tags = tags;
        Packs = packs;
        _weapons = weapons;
        _enemies = enemies;
        WeaponList = weapons.Values.ToArray();
        EnemyList = enemies.Values.ToArray();
        Fingerprint = fingerprint;
    }

    private readonly SortedDictionary<string, WeaponDef> _weapons;
    private readonly SortedDictionary<string, EnemyDef> _enemies;

    public TagRegistry Tags { get; }
    public IReadOnlyList<string> Packs { get; }
    public IReadOnlyList<WeaponDef> WeaponList { get; }
    public IReadOnlyList<EnemyDef> EnemyList { get; }

    /// <summary>Hash of every content file's path and bytes. Replays record it to detect content changes.</summary>
    public string Fingerprint { get; }

    public WeaponDef Weapon(string id) =>
        _weapons.TryGetValue(id, out WeaponDef? w) ? w : throw new KeyNotFoundException($"unknown weapon '{id}'");

    public EnemyDef Enemy(string id) =>
        _enemies.TryGetValue(id, out EnemyDef? e) ? e : throw new KeyNotFoundException($"unknown enemy '{id}'");

    public bool HasWeapon(string id) => _weapons.ContainsKey(id);
    public bool HasEnemy(string id) => _enemies.ContainsKey(id);

    internal int WeaponIndex(string id) => IndexOf(WeaponList, id);
    internal int EnemyIndex(string id) => IndexOf(EnemyList, id);

    private static int IndexOf<T>(IReadOnlyList<T> list, string id) where T : class
    {
        for (int i = 0; i < list.Count; i++)
        {
            string itemId = list[i] switch { WeaponDef w => w.Id, EnemyDef e => e.Id, _ => "" };
            if (string.Equals(itemId, id, StringComparison.Ordinal)) return i;
        }
        throw new KeyNotFoundException(id);
    }
}
