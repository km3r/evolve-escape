using System;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>Biome 2 enemy rules: underground enemies, enemies healing enemies (the Mender's cord), regenerating elites.</summary>
public sealed partial class World
{
    /// <summary>Bosses, objective targets and enemies tagged <c>enemy:static</c> are never healed.</summary>
    private bool Healable(in EnemyState e)
    {
        EnemyDef def = _content.EnemyList[e.Def];
        return !e.Dead && !e.Under && def.Boss == null && !def.ObjectiveTarget && def.Stats.MoveSpeed > 0f;
    }

    /// <summary>
    /// Heal an enemy for one tick: a share of max HP a second, capped. False when it is full. Sources don't add up: one that
    /// already healed this tick for at least as much blocks the rest.
    /// </summary>
    private bool HealEnemy(ref EnemyState e, float sharePerSecond, float maxPerSecond)
    {
        if (e.Hp >= e.MaxHp) return false;
        float amount = MathF.Min(e.MaxHp * sharePerSecond, maxPerSecond) * SimConstants.TickSeconds;
        float already = e.HealTick == Tick ? e.HealedNow : 0f;
        float add = MathF.Max(0f, amount - already);
        e.HealTick = Tick;
        e.HealedNow = already + add;
        e.Hp = MathF.Min(e.MaxHp, e.Hp + add);
        e.RegenSeen = e.Hp + e.ShieldHp;
        return true;
    }

    /// <summary>Regenerating elites: healing starts after a while without damage; any damage (statuses and bubbles too) stops it.</summary>
    private void TickRegenerating()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Dead || e.Elite < 0 || _content.EliteTraits[e.Elite].Regen is not EliteRegenDef regen) continue;
            float now = e.Hp + e.ShieldHp;
            if (now < e.RegenSeen - 1e-4f || e.RegenSeen == 0f) e.RegenWait = regen.DelayTicks;
            e.RegenSeen = now;
            if (e.RegenWait > 0) e.RegenWait--;
            else if (Healable(e)) HealEnemy(ref e, regen.SharePerSecond, regen.MaxPerSecond);
        }
    }

    private sealed partial class EnemyRunner
    {
        public void SetUnderground(bool on) => Me.Under = on;

        public void SetCord(int enemyId, bool healing)
        {
            Me.Cord = enemyId;
            Me.CordOn = healing && enemyId >= 0;
        }

        public int MostHurtAlly(float range, float minLost)
        {
            int best = -1;
            float most = 0f;
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState o = world._enemies[i];
                if (i == _index || !world.Healable(o) || SharesBehaviour(o)) continue;
                float dx = o.X - Me.X, dy = o.Y - Me.Y, lost = o.MaxHp - o.Hp;
                if (dx * dx + dy * dy > range * range || lost < o.MaxHp * minLost || lost <= most) continue;
                bool taken = false; // one cord per enemy
                foreach (EnemyState m in world._enemies) if (!m.Dead && m.Id != Me.Id && m.Cord == o.Id) { taken = true; break; }
                if (taken) continue;
                most = lost;
                best = o.Id;
            }
            return best;
        }

        public bool AllyInReach(int enemyId, float range)
        {
            if (!world._enemyIndexById.TryGetValue(enemyId, out int i) || !world.Healable(world._enemies[i])) return false;
            float dx = world._enemies[i].X - Me.X, dy = world._enemies[i].Y - Me.Y;
            return dx * dx + dy * dy <= range * range;
        }

        public bool HealAlly(int enemyId, float sharePerSecond, float maxPerSecond, float eliteShare)
        {
            if (!world._enemyIndexById.TryGetValue(enemyId, out int i)) return false;
            ref EnemyState o = ref CollectionsMarshal.AsSpan(world._enemies)[i];
            float k = o.Elite >= 0 ? eliteShare : 1f;
            return world.HealEnemy(ref o, sharePerSecond * k, maxPerSecond * k);
        }
    }
}
