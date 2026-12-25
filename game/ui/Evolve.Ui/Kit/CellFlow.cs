using System;
using System.Collections.Generic;

namespace Evolve.Ui.Kit;

/// <summary>A cell placed on a page: the index of the cell it shows and its rectangle.</summary>
public readonly record struct Placed(int Index, RectF Rect);

/// <summary>
/// Pages instead of scrolling (design-system §7 Modal: "pages with dots, never scrolling"): cells flow left to right in
/// rows inside an area, a cell that doesn't fit the row starts the next row, a row that doesn't fit starts the next page.
/// A cell wider or taller than the area is shrunk to it (the cell's own text then reflows). Used by the gallery and any
/// paged list.
/// </summary>
public static class CellFlow
{
    public static List<List<Placed>> Paginate(IReadOnlyList<SizeF> cells, RectF area, float gap)
    {
        var pages = new List<List<Placed>>();
        var page = new List<Placed>();
        float x = area.X, y = area.Y, rowH = 0f;
        for (int i = 0; i < cells.Count; i++)
        {
            float w = MathF.Min(cells[i].W, area.W), h = MathF.Min(cells[i].H, area.H);
            if (x > area.X && x + w > area.Right + 0.01f)
            {
                x = area.X;
                y += rowH + gap;
                rowH = 0f;
            }
            if (page.Count > 0 && y + h > area.Bottom + 0.01f)
            {
                pages.Add(page);
                page = [];
                x = area.X;
                y = area.Y;
                rowH = 0f;
            }
            page.Add(new Placed(i, new RectF(x, y, w, h)));
            x += w + gap;
            rowH = MathF.Max(rowH, h);
        }
        if (page.Count > 0) pages.Add(page);
        return pages;
    }
}
