using System;
using Evolve.Ui;

namespace Evolve.Client.Ui;

public static partial class Ui
{
    /// <summary>
    /// The text size a shared screen draws at (Q-182): 130% stops at 115% with 3–4 players. <c>using (Ui.TextFor(players))</c>
    /// around a screen's Paint; the setting itself never changes.
    /// </summary>
    public static TextSizeScope TextFor(int players) => new(players);

    public readonly struct TextSizeScope : IDisposable
    {
        private readonly float _was;

        public TextSizeScope(int players)
        {
            _was = TextScale;
            TextScale = GameSettings.EffectiveTextScale(TextScale, players);
        }

        public void Dispose() => TextScale = _was;
    }
}
