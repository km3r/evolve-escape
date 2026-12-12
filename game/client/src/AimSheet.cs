using System;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

namespace Evolve.Client;

/// <summary>
/// N1 Issue 23 A8 contact sheet (<c>--aim-sheet [weaponA,weaponB]</c>, demo mode): 4 players, P1 + P2 carry weapon A,
/// P3 + P4 weapon B (default <c>aimSheet</c> in <c>presentation/defaults.json</c>: Railgun, Incinerator). They walk apart to the camera's hard wall (max zoom), then P1 and P3 aim
/// by hand at their nearest enemy (Live) while P2 and P4 leave the stick idle (Idle). Commands only, so the replay holds.
/// </summary>
public static class AimSheet
{
    private const int WalkTicks = 90;
    private static readonly (float X, float Y)[] Out = [(-0.8f, 0.6f), (0.8f, 0.6f), (-0.8f, -0.6f), (0.8f, -0.6f)];

    public static WorldSetup Setup(ContentSet content, WorldSetup setup, string[] weapons)
    {
        AimSheetDefaultsDef d = content.Defaults.AimSheet;
        string[] pick = [.. weapons, .. d.Weapons.Skip(weapons.Length), content.Defaults.Weapon, content.Defaults.Weapon];
        string a = pick[0], b = pick[1];
        return setup with
        {
            PlayerCount = 4,
            PlayerCharacters = [],
            PlayerWeapons = [a, a, b, b],
            PlayerLoadouts = [[a], [a], [b], [b]],
            Arena = d.Arena.Length > 0 ? d.Arena : content.Defaults.Arena,
            Wave = null,
            Run = null,
            Enemies = DemoScenes.Ring(d.Enemy.Length > 0 ? d.Enemy : content.Defaults.DemoEnemy, 10, 9f),
        };
    }

    public static void Fill(World w, PlayerCommand[] commands)
    {
        for (int p = 0; p < commands.Length; p++)
        {
            commands[p] = PlayerCommand.None;
            if (p >= 4 || !w.IsActive(p)) continue;
            (float mx, float my) = w.Tick < WalkTicks ? Out[p] : (0f, 0f);
            float ax = 0f, ay = 0f;
            if (p % 2 == 0 && w.Tick >= WalkTicks / 2)
            {
                // Live: aim by hand at the nearest enemy (P1, P3).
                (float px, float py) = w.Position(p);
                float best = float.MaxValue;
                foreach (EnemyState e in w.Enemies)
                {
                    float dx = e.X - px, dy = e.Y - py, d = dx * dx + dy * dy;
                    if (e.Hp <= 0f || d >= best) continue;
                    best = d;
                    float len = MathF.Sqrt(d);
                    (ax, ay) = len > 1e-4f ? (dx / len, dy / len) : (1f, 0f);
                }
            }
            commands[p] = new PlayerCommand(mx, my, ax, ay, 0u);
        }
    }
}
