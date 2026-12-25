using Evolve.Ui.Kit;

namespace Evolve.Ui.Tests;

/// <summary>The pure layout maths of the UI kit (N1 Issue 21, design-system §7–§8): no Godot.</summary>
public class KitTests
{
    [Fact]
    public void Solver_reproduces_todays_break_layout_at_800p()
    {
        // BreakScreen.LayoutFor at 1280×800: 1P (38,24 1204×752); 2P halves under a 36 px strip; 4P quadrants 596×352.
        QuadrantLayout one = QuadrantSolver.Solve(1, 1280, 800, 0.03f);
        Assert.Equal(new RectF(38, 24, 1204, 752), one.Panels[0].Rect);
        Assert.Equal(SizeClass.L, one.Size);
        Assert.True(one.BuildColumn);

        QuadrantLayout two = QuadrantSolver.Solve(2, 1280, 800, 0.03f);
        Assert.Equal(new RectF(38, 68, 596, 708), two.Panels[0].Rect);
        Assert.Equal(new RectF(646, 68, 596, 708), two.Panels[1].Rect);
        Assert.Equal(new RectF(38, 24, 1204, 36), two.Strip);
        Assert.Equal(SizeClass.M, two.Size);

        QuadrantLayout four = QuadrantSolver.Solve(4, 1280, 800, 0.03f);
        Assert.Equal([new RectF(38, 24, 596, 352), new RectF(646, 24, 596, 352), new RectF(38, 424, 596, 352), new RectF(646, 424, 596, 352)],
            four.Panels.Select(p => p.Rect).ToArray());
        Assert.Equal(new RectF(38, 382, 1204, 36), four.Strip);
        Assert.Equal(SizeClass.S, four.Size);
        Assert.Equal(1, four.SummaryLines);

        QuadrantLayout three = QuadrantSolver.Solve(3, 1280, 800, 0.03f);
        Assert.Equal(new RectF(646, 424, 596, 352), three.SharedQuadrant);
        Assert.Null(three.Strip);
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(1422.2f, 800)]
    [InlineData(1866.7f, 800)] // 21:9
    [InlineData(1066.7f, 800)] // 4:3
    public void Solver_panels_stay_in_the_safe_area_never_overlap_and_wider_never_adds_cards(float w, float h)
    {
        foreach (float scale in new[] { 1f, 1.15f, 1.3f })
            for (int n = 1; n <= 4; n++)
            {
                QuadrantLayout l = QuadrantSolver.Solve(n, w, h, 0.03f, scale);
                List<RectF> all = [.. l.All()];
                Assert.All(all, r => Assert.True(l.Safe.Encloses(r), $"{n}P {r} outside {l.Safe}"));
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        Assert.False(all[i].Intersects(all[j]), $"{n}P {all[i]} overlaps {all[j]}");
                QuadrantLayout narrow = QuadrantSolver.Solve(n, 1280, 800, 0.03f, scale);
                Assert.Equal(narrow.ShopCards, l.ShopCards);
                Assert.Equal(narrow.PickCards, l.PickCards);
                Assert.Equal(n, l.Panels.Count);
            }
    }

    [Fact]
    public void Select_keeps_four_fixed_columns()
    {
        RectF[] cols = QuadrantSolver.Columns(new RectF(38, 100, 1204, 600), 4, 12);
        Assert.Equal(4, cols.Length);
        Assert.Equal(292, cols[0].W, 3);
        Assert.Equal(1242, cols[3].Right, 3);
    }

    [Fact]
    public void Cell_flow_pages_instead_of_scrolling()
    {
        var cells = Enumerable.Repeat(new SizeF(200, 100), 10).ToList();
        List<List<Placed>> pages = CellFlow.Paginate(cells, new RectF(0, 0, 420, 210), 10);
        Assert.Equal(3, pages.Count); // 2 per row, 2 rows per page
        Assert.Equal(4, pages[0].Count);
        Assert.Equal(new RectF(210, 110, 200, 100), pages[0][3].Rect);
        Assert.Equal(Enumerable.Range(0, 10), pages.SelectMany(p => p).Select(p => p.Index));
        // A cell bigger than the area is shrunk to it, alone on its page.
        List<List<Placed>> big = CellFlow.Paginate([new SizeF(900, 900)], new RectF(0, 0, 420, 210), 10);
        Assert.Equal(new RectF(0, 0, 420, 210), big[0][0].Rect);
    }

    [Fact]
    public void Focus_moves_by_geometric_neighbours_wrap_off_skipping_disabled_and_other_players()
    {
        var g = new FocusGraph();
        // A 3×2 grid: a b c / d e f; e disabled; f owned by P2.
        string[] ids = ["a", "b", "c", "d", "e", "f"];
        for (int i = 0; i < 6; i++) g.Add(ids[i], new RectF(i % 3 * 100, i / 3 * 100, 90, 90), owner: i == 5 ? 1 : -1, enabled: i != 4);
        Assert.Equal("a", g.First(0));
        Assert.Equal("b", g.Move("a", 1, 0, 0));
        Assert.Equal("c", g.Move("b", 1, 0, 0));
        Assert.Equal("c", g.Move("c", 1, 0, 0)); // wrap off
        Assert.Equal("d", g.Move("a", 0, 1, 0));
        Assert.Equal("d", g.Move("b", 0, 1, 0)); // e is disabled: the nearest below is d (f belongs to P2)
        Assert.Equal("f", g.Move("c", 0, 1, 1)); // P2 may go to f
        Assert.Equal("c", g.Move("c", 0, 1, 0)); // P1 may not
        Assert.Equal("a", g.Move("gone", 1, 0, 0)); // a missing ID falls back to the first

        var set = new FocusSet();
        Assert.Equal("a", set.Resolve(g, 0));
        Assert.Equal("b", set.Move(g, 0, 1, 0));
        Assert.Equal("a", set.Resolve(g, 2)); // per slot
        Assert.Equal("b", set[0]);
    }

    [Fact]
    public void Hold_confirm_by_hold_or_press_twice_and_mashing_is_ignored()
    {
        var h = new HoldConfirm(0.5);
        Assert.False(h.Update(0.0, pressed: true, heldFor: 0));
        Assert.True(h.Armed);
        Assert.False(h.Update(0.25, false, 0.25));
        Assert.Equal(0.5f, h.Held, 3);
        Assert.True(h.Update(0.5, false, 0.5)); // held long enough
        Assert.False(h.Armed);

        h = new HoldConfirm(0.5);
        h.Update(0.0, true, 0.01);
        Assert.False(h.Update(0.1, true, 0.01)); // a mash (< 0.3 s)
        Assert.True(h.Update(0.6, true, 0.01)); // a second press in 0.3–1.5 s

        h = new HoldConfirm(0.5) { PressTwiceOnly = true };
        Assert.False(h.Update(0.0, true, 0));
        Assert.False(h.Update(0.6, false, 0.6)); // holding does nothing in press-twice mode
        Assert.Equal(0.5f, h.Fill, 3);
        h.Update(0.7, false, 0);
        Assert.False(h.Update(2.5, true, 0)); // too late: this press arms again
        Assert.True(h.Armed);
        h.Cancel();
        Assert.Equal(0f, h.Fill);
    }

    [Fact]
    public void Hint_bar_drops_the_pair_label_then_view_then_the_bumper_pair_then_trailing()
    {
        Hint[] hints = [new("A", "Buy"), new("X", "Lock"), new("Y", "Details"), new("View", "Build"), new("LB", ""), new("RB", "Section")];
        float W(Hint h) => 30 + h.Label.Length * 10;
        (List<Hint> all, float gap) = HintBarLayout.Fit(hints, W, 10000);
        Assert.Equal(6, all.Count);
        Assert.Equal(HintBarLayout.Gap, gap);
        float total = hints.Sum(W); // 440; tight gaps: 4 x 10 + the LB-RB pair gap (-4)
        (List<Hint> noLabel, float g2) = HintBarLayout.Fit(hints, W, total - 50 + 5 * HintBarLayout.TightGap);
        Assert.Equal(HintBarLayout.TightGap, g2);
        Assert.Contains(noLabel, h => h.Key == "View"); // "LB RB Section" -> "LB RB" goes first (review U17)
        Assert.Equal("", noLabel.Single(h => h.Key == "RB").Label);
        (List<Hint> noView, _) = HintBarLayout.Fit(hints, W, 380);
        Assert.DoesNotContain(noView, h => h.Key == "View");
        Assert.Contains(noView, h => h.Key == "LB");
        (List<Hint> noPair, _) = HintBarLayout.Fit(hints, W, 250);
        Assert.DoesNotContain(noPair, h => h.Key is "LB" or "RB" or "View");
        Assert.Equal("A", noPair[0].Key);
        (List<Hint> one, _) = HintBarLayout.Fit(hints, W, 1);
        Assert.Single(one);
    }

    [Fact]
    public void Stat_delta_shows_losses_first_with_a_real_minus()
    {
        Assert.Equal(1, StatDeltaText.Sign(1, 2));
        Assert.Equal(1, StatDeltaText.Sign(1.2, 0.9, lowerIsBetter: true));
        Assert.Equal("−2", StatDeltaText.Delta(4, 2, v => v.ToString("0")));
        Assert.Equal("+15", StatDeltaText.Delta(100, 115, v => v.ToString("0")));
        int[] signs = [1, 0, -1, 1, -1];
        Assert.Equal([2, 4, 0, 3, 1], StatDeltaText.LossesFirst(Enumerable.Range(0, 5), i => signs[i]));
    }

    [Fact]
    public void Stress_fixture_is_launch_size()
    {
        StressFixture f = StressFixture.Load(StressFixture.DefaultPath(TestData.ContentRoot));
        Assert.InRange(f.Weapons.Count, 28, 40);
        Assert.True(f.Stats.Count >= 15);
        Assert.Equal(8, f.Strains.Count);
        Assert.Equal(4, f.Weapons.Select(w => w.Family).Distinct().Count());
        Assert.Equal(4, f.Players.Length);
        Assert.Contains(f.Stats, s => s.Sign < 0); // losses to show
    }

    [Fact]
    public void Colour_views_match_the_palette_lint_maths()
    {
        byte[] px = [255, 0, 0, 255, 30, 144, 255, 255];
        byte[] normal = (byte[])px.Clone();
        CvdFilter.Apply(normal, 0);
        Assert.Equal(px, normal);
        byte[] grey = (byte[])px.Clone();
        CvdFilter.Apply(grey, CvdFilter.IndexOf("grey"));
        Assert.Equal(grey[0], grey[1]);
        Assert.Equal(grey[1], grey[2]);
        Assert.Equal(255, grey[3]); // alpha untouched
        byte[] deutan = (byte[])px.Clone();
        CvdFilter.Apply(deutan, CvdFilter.IndexOf("deuteranopia"));
        // Pure red under deuteranopia (Machado 2009): linear (0.367, 0.280, 0) → sRGB about (161, 145, 0).
        Assert.InRange(deutan[0], 158, 164);
        Assert.InRange(deutan[1], 142, 148);
        Assert.Equal(0, deutan[2]);
        Assert.Equal(5, CvdFilter.Views.Length);
    }
}
