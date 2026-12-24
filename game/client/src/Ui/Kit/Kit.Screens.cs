using Godot;

namespace Evolve.Client.Ui.Kit;

// Small shared marks the live screens took over from the approved mock-ups (N2).
public static partial class Kit
{
    /// <summary>The height of a hint bar's row at the current text size (mockups.md §0.1).</summary>
    public static float HintH => Mathf.Max(32, Line(TMin) + 8);

    /// <summary>Corner ticks outside a shared frame (design-system §4; choice C1 (a): vote board, pause card and modals only, never a player's frame).</summary>
    public static void Ticks(CanvasItem c, Rect2 r, Color? col = null)
    {
        const float k = 8, o = 3;
        Color line = col ?? Ui.Txt2;
        Vector2[] corners = [r.Position + new Vector2(-o, -o), new Vector2(r.End.X + o, r.Position.Y - o), new Vector2(r.Position.X - o, r.End.Y + o), r.End + new Vector2(o, o)];
        int[] sx = [1, -1, 1, -1], sy = [1, 1, -1, -1];
        for (int i = 0; i < 4; i++)
        {
            c.DrawLine(corners[i], corners[i] + new Vector2(k * sx[i], 0), line, 1);
            c.DrawLine(corners[i], corners[i] + new Vector2(0, k * sy[i]), line, 1);
        }
    }
}
