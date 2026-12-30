using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// What a step of the ladder brings (Q-230), as rows of a few words and a sentence: the unlock window on the results
/// draws them. All words come from the difficulty's data (<see cref="DifficultyDef.Brings"/>).
/// </summary>
public static class StepCard
{
    private readonly record struct Row(string Text, int Size, Color Color, Font? Font, float Above);

    /// <summary>The rows in a width. When they don't fit the height the sentences go first, never half a line.</summary>
    private static List<Row> Rows(ContentSet content, DifficultyDef d, float w, float maxH, string intro, string outro)
    {
        List<Row> Build(bool sentences)
        {
            var rows = new List<Row>();
            void Add(string text, int px, Color color, Font? font, float above)
            {
                foreach (string line in Ui.Wrap(text, px, w, 99, font)) { rows.Add(new(line, px, color, font, above)); above = 0; }
            }
            if (intro.Length > 0) Add(intro, TBody, Ui.Txt2, null, 0);
            foreach (StepNoteDef n in d.Brings)
            {
                Add(n.Title, TBody, Ui.Txt, Ui.Bold, rows.Count == 0 ? 0 : S2);
                if (sentences) Add(n.Text, TMin, Ui.Txt2, null, 0);
            }
            string[] later = LadderRules.Later(content, d);
            if (later.Length > 0) Add("Later: " + string.Join(", ", later.Select((t, i) => i == 0 ? t : t.ToLowerInvariant())), TMin, Ui.Txt2, null, S3);
            if (outro.Length > 0) Add(outro, TMin, Ui.Txt2, null, later.Length > 0 ? 0 : S3);
            return rows;
        }
        List<Row> full = Build(true);
        return Height(full) <= maxH ? full : Build(false);
    }

    private static float Height(List<Row> rows) => rows.Sum(r => r.Above + Line(r.Size));

    /// <summary>The height the rows need, at most <paramref name="maxH"/>.</summary>
    public static float Need(ContentSet content, DifficultyDef d, float w, float maxH, string intro, string outro) =>
        Mathf.Min(maxH, Height(Rows(content, d, w, maxH, intro, outro)));

    public static void Draw(CanvasItem c, ContentSet content, DifficultyDef d, Rect2 r, string intro, string outro)
    {
        float y = r.Position.Y;
        foreach (Row row in Rows(content, d, r.Size.X, r.Size.Y, intro, outro))
        {
            y += row.Above;
            Ui.Text(c, new Vector2(r.Position.X, y), row.Text, row.Size, row.Color, row.Font, r.Size.X);
            y += Line(row.Size);
        }
    }
}
