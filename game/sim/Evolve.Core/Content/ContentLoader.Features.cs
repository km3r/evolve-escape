using System;
using System.Collections.Generic;
using System.Linq;

namespace Evolve.Core.Content;

/// <summary>Arena feature kinds, arena layouts and layout references (ADR-0004 §5 and §9, N1 Issue 6).</summary>
public static partial class ContentLoader
{
    /// <summary>
    /// Every feature kind, sorted by ID. An engine kind (<see cref="EngineFeatures"/>) no pack defines is built in with
    /// today's numbers (a warning), so an older pack set such as the frozen m6 fixture still loads and plays the same.
    /// </summary>
    private static List<FeatureKindDef> BuildFeatureKinds(SortedDictionary<string, FeatureKindDef> defs, Dictionary<string, string> files,
                                                         CombatRulesDef combat, ValidationReport report)
    {
        var all = new SortedDictionary<string, FeatureKindDef>(defs, StringComparer.Ordinal);
        foreach (string id in EngineFeatures.All)
        {
            if (all.ContainsKey(id)) continue;
            report.Warn("features/", id, $"the core uses {id}, but no pack defines it (built in)");
            all[id] = EngineFeatures.BuiltIn(id);
        }
        foreach ((string id, FeatureKindDef f) in defs)
        {
            string file = files[id];
            if (f.Hurts is FeatureHurtsDef h)
            {
                if ((h.DamagePerTick == null) == (h.MaxHpSharePerSecond == null))
                    report.Error(file, "hurts", "give exactly one of damagePerTick or maxHpSharePerSecond");
                if (h.DamagePerTick is float d && !(d > 0f)) report.Error(file, "hurts.damagePerTick", "must be > 0");
                if (h.MaxHpSharePerSecond is float s && s is <= 0f or > 1f) report.Error(file, "hurts.maxHpSharePerSecond", "must be above 0, at most 1");
                if (!(h.EnemyMultiplier > 0f) || h.EnemyMultiplier != 1f && (h.DamagePerTick == null || !f.HurtsEnemies))
                    report.Error(file, "hurts.enemyMultiplier", "must be > 0, and needs damagePerTick and hurtsEnemies");
                if (h.Kind != "zone") report.Error(file, "hurts.kind", "only \"zone\" damage exists (it ignores dash i-frames)");
            }
            if (f.HurtsEnemies && f.Hurts == null) report.Error(file, "hurtsEnemies", "needs hurts (the damage it deals)");
            if (f.BlocksShots) report.Error(file, "blocksShots", "shot-blocking features aren't built yet (TBD: N3); walls let shots through");
            if ((f.BlocksFlow || f.OnSolid != null || f.NoFloor) && !f.BlocksBodies)
                report.Error(file, "blocksBodies", "blocksFlow, noFloor and onSolid need blocksBodies");
            if (f.BlocksBodies && f.Hurts != null) report.Error(file, "hurts", "a feature that blocks bodies can't also hurt (nobody can stand in it)");
            if (f.WarningFrames < 0) report.Error(file, "warningFrames", "must be >= 0");
            else if ((f.Hurts != null || f.BlocksBodies) && f.WarningFrames < combat.TelegraphFloorTicks)
                report.Error(file, "warningFrames", $"a feature that hurts or blocks warns at least {combat.TelegraphFloorTicks} frames (the telegraph floor)");
            if (f.OnSolid is { Damage: < 0f }) report.Error(file, "onSolid.damage", "must be >= 0");
        }
        return [.. all.Values];
    }

    /// <summary>Layout sets (point and area shapes) and static features, inside the arena.</summary>
    private static void ValidateArenaLayouts(ArenaDef a, string file, IReadOnlyList<FeatureKindDef> features, ValidationReport report)
    {
        float hw = a.Width / 2f, hd = a.Depth / 2f;
        bool Inside(float x, float y) => x >= -hw - 0.01f && x <= hw + 0.01f && y >= -hd - 0.01f && y <= hd + 0.01f;
        void Area(ArenaAreaDef area, string field)
        {
            if ((area.Rect == null) == (area.Circle == null)) { report.Error(file, field, "give exactly one of rect [minX, minY, maxX, maxY] or circle [x, y, r]"); return; }
            if (area.Rect is float[] r && (r.Length != 4 || !(r[2] > r[0]) || !(r[3] > r[1]) || !Inside(r[0], r[1]) || !Inside(r[2], r[3])))
                report.Error(file, field, "rect is [minX, minY, maxX, maxY], min < max, inside the arena");
            if (area.Circle is float[] c && (c.Length != 3 || !(c[2] > 0f) || !Inside(c[0], c[1])))
                report.Error(file, field, "circle is [x, y, r], r > 0, centre inside the arena");
        }
        foreach ((string name, ArenaLayoutDef l) in a.Layouts)
        {
            string field = $"layouts.{name}";
            if (l.Points.Length == 0 && l.Zones.Length == 0 && l.Segments.Length == 0) report.Error(file, field, "an empty layout set");
            for (int i = 0; i < l.Points.Length; i++)
                if (l.Points[i].Length != 2 || !Inside(l.Points[i][0], l.Points[i][1])) report.Error(file, $"{field}.points[{i}]", "a point is [x, y] inside the arena");
            for (int i = 0; i < l.Zones.Length; i++) Area(l.Zones[i], $"{field}.zones[{i}]");
            for (int i = 0; i < l.Segments.Length; i++)
            {
                Area(l.Segments[i], $"{field}.segments[{i}]");
                if (l.Segments[i].Rect == null) report.Error(file, $"{field}.segments[{i}]", "a segment is a rect");
            }
            var ids = l.Zones.Concat(l.Segments).Select(x => x.Id).Where(x => x != null).ToList();
            if (ids.Count != ids.Distinct(StringComparer.Ordinal).Count()) report.Error(file, field, "area IDs repeat");
        }
        for (int i = 0; i < a.Features.Length; i++)
        {
            ArenaFeatureDef f = a.Features[i];
            string field = $"features[{i}]";
            FeatureKindDef? kind = features.FirstOrDefault(k => k.Id == f.Kind);
            if (kind == null) { report.Error(file, $"{field}.kind", $"unknown feature kind '{f.Kind}' (add features/<name>.json)"); continue; }
            int shapes = (f.Rect != null ? 1 : 0) + (f.Circle != null ? 1 : 0) + (f.Layout != null ? 1 : 0);
            if (shapes != 1) { report.Error(file, field, "give exactly one of rect, circle or layout"); continue; }
            if (f.Layout != null)
            {
                if (!a.Layouts.TryGetValue(f.Layout, out ArenaLayoutDef? l) || l.Zones.Length + l.Segments.Length == 0)
                    report.Error(file, $"{field}.layout", $"no layout set '{f.Layout}' with zones or segments in this arena");
                else if (kind.BlocksBodies && l.Zones.Concat(l.Segments).Any(z => z.Rect == null))
                    report.Error(file, $"{field}.layout", $"'{f.Kind}' blocks bodies: rects only");
            }
            else Area(new ArenaAreaDef { Rect = f.Rect, Circle = f.Circle }, field);
            if (kind.BlocksBodies && f.Circle != null) report.Error(file, $"{field}.circle", $"'{f.Kind}' blocks bodies: rects only");
            if (f.Schedule is FeatureScheduleDef sch)
            {
                if (kind.WarningFrames < 1) report.Error(file, $"{field}.schedule", $"'{f.Kind}' has no warningFrames: a feature that turns on during a wave must warn");
                if (sch.StartFrames < kind.WarningFrames) report.Error(file, $"{field}.schedule.startFrames", $"must be at least the kind's {kind.WarningFrames}-frame warning (it is the frame it turns on)");
                if (sch.OnFrames is < 1) report.Error(file, $"{field}.schedule.onFrames", "must be >= 1 (leave it out to stay on)");
                if (sch.EveryFrames is int every && (sch.OnFrames is not int on || every < on + kind.WarningFrames))
                    report.Error(file, $"{field}.schedule.everyFrames", "needs onFrames, and at least onFrames + the kind's warning");
            }
            if (f.With is FeatureWithDef w)
            {
                if (w.DamagePerTick != null && kind.Hurts?.DamagePerTick == null) report.Error(file, $"{field}.with.damagePerTick", $"'{f.Kind}' doesn't deal damage per tick");
                if (w.MaxHpSharePerSecond != null && kind.Hurts?.MaxHpSharePerSecond == null) report.Error(file, $"{field}.with.maxHpSharePerSecond", $"'{f.Kind}' doesn't deal a max HP share");
                if (w.OnSolidDamage != null && kind.OnSolid == null) report.Error(file, $"{field}.with.onSolidDamage", $"'{f.Kind}' has no onSolid");
            }
        }
    }

    /// <summary>
    /// Layout references in a wave (its params and <c>spawns.points</c>) must name a set in the wave's own arena that
    /// holds what they need (ADR-0004 §9: layout IDs must resolve). A wave without an <c>arena</c> keeps inline values.
    /// </summary>
    private static void ValidateLayoutRefs(CompiledWave cw, string file, SortedDictionary<string, ArenaDef> arenas, ValidationReport report)
    {
        var uses = LayoutRefs.Collect(cw.ObjectiveParams, "params");
        if (cw.Def.Spawns.Points.Layout is string sp) uses.Add(new LayoutRefUse("spawns.points", sp, "points"));
        if (uses.Count == 0) return;
        if (cw.Def.Arena == null || !arenas.TryGetValue(cw.Def.Arena, out ArenaDef? arena))
        {
            foreach (LayoutRefUse u in uses) report.Error(file, u.Field, $"a layout reference ('{u.Layout}') needs the wave's own \"arena\"");
            return;
        }
        foreach (LayoutRefUse u in uses)
            if (!LayoutRefs.Satisfies(arena, u))
                report.Error(file, u.Field, $"{cw.Def.Arena} has no layout set '{u.Layout}' with {u.Needs}");
    }
}
