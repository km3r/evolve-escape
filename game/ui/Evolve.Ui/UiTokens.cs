namespace Evolve.Ui;

/// <summary>
/// The token names the client reads (ADR-0006 §2). <see cref="UiThemeLint"/> fails when the theme lacks one, so a
/// renamed token is caught by <c>validate</c> and the tests instead of at draw time. Values live in
/// <c>presentation/ui-theme.json</c>; nothing here is a colour.
/// </summary>
public static class UiTokens
{
    public const string Surface0 = "surface.0";
    public const string SurfacePanel = "surface.panel";
    public const string SurfaceStrip = "surface.strip";
    public const string SurfaceModal = "surface.modal";
    public const string SurfaceCard = "surface.card";
    public const string SurfaceCardItem = "surface.cardItem";
    public const string SurfaceTile = "surface.tile";
    public const string SurfaceButton = "surface.button";
    public const string SurfaceSlot = "surface.slot";
    public const string SurfaceTooltip = "surface.tooltip";
    public const string SurfaceSheet = "surface.sheet";
    public const string SurfaceHeader = "surface.header";
    public const string SurfaceNotch = "surface.notch";
    public const string SurfaceDim = "surface.dim";
    public const string SurfaceSetup = "surface.setup";
    public const string SurfaceTileAlt = "surface.tileAlt";
    public const string SurfaceResults = "surface.results";
    public const string SurfacePreview = "surface.preview";
    public const string BackdropGlow = "backdrop.glow";
    public const string LineCard = "line.card";
    public const string LineRule = "line.rule";
    public const string LineFrame = "line.frame";
    public const string LineIdle = "line.idle";
    public const string LineOff = "line.off";
    public const string LineSep = "line.sep";
    public const string LineTile = "line.tile";
    public const string Text1 = "text.1";
    public const string Text2 = "text.2";
    public const string TextOff = "text.off";
    public const string TextCaps = "text.caps";
    public const string TextAlert = "text.alert";
    public const string Ink = "ink";
    public const string White = "white";
    public const string Black = "black";
    public const string Focus = "focus";
    public const string GlyphDim = "glyph.dim";
    public const string ScrimBreak = "scrim.break";
    public const string ScrimModal = "scrim.modal";
    public const string ScrimBar = "scrim.bar";
    public const string ScrimHud = "scrim.hud";
    public const string ScrimLight = "scrim.light";
    public const string ScrimFaint = "scrim.faint";
    public const string Shadow = "shadow";
    public const string BarTrack = "bar.track";
    /// <summary>Crafts (combine, fuse, feed) in build screens (build legibility round 3).</summary>
    public const string Craft = "craft";
    /// <summary>The gold shards you pick up: the money icon and the mark where a bonus ends.</summary>
    public const string Money = "money";
    /// <summary>The tank look of menus and shared screens (Q-265): a row's glass from top to bottom, its outline, the bright rims, the dark caps, the lit row, a panel.</summary>
    public const string GlassTop = "glass.top", GlassBottom = "glass.bottom", GlassLine = "glass.line", GlassRim = "glass.rim", GlassCap = "glass.cap", GlassLit = "glass.lit", GlassPanel = "glass.panel";
    /// <summary>A preview's gain / loss, always with ▲ / ▼ or + / − (round 3).</summary>
    public const string DeltaGain = "delta.gain", DeltaLoss = "delta.loss";
    public const string Owner1 = "owner.1";
    public const string Owner2 = "owner.2";
    public const string Owner3 = "owner.3";
    public const string Owner4 = "owner.4";
    public const string Hostile = "hostile";
    public const string Stripe = "stripe";
    // The ending's picture (results).
    public const string EndingSky0 = "ending.sky-0";
    public const string EndingSky1 = "ending.sky-1";
    public const string EndingSky2 = "ending.sky-2";
    public const string EndingSky3 = "ending.sky-3";
    public const string EndingSky4 = "ending.sky-4";
    public const string EndingSun = "ending.sun";
    public const string EndingHedge = "ending.hedge";
    public const string EndingAsphalt = "ending.asphalt";
    public const string EndingBay = "ending.bay";
    public const string EndingCar0 = "ending.car-0";
    public const string EndingCar1 = "ending.car-1";
    public const string EndingCar2 = "ending.car-2";
    public const string EndingGlass = "ending.glass";
    public const string EndingDark = "ending.dark";
    public const string EndingFloor = "ending.floor";
    public const string EndingWall = "ending.wall";
    public const string EndingWallDark = "ending.wall-dark";
    public const string EndingTrim = "ending.trim";
    public const string EndingSign = "ending.sign";

    public const string HudLimit = "hud.limit";
    public const string HudPlace = "hud.place";
    public const string HudHostile = "hud.hostile";
    public const string HudRail = "hud.rail";
    public const string HudFill = "hud.fill";
    public const string HudOutline = "hud.outline";
    public const string HudSealed = "hud.sealed";
    public const string HudBreather = "hud.breather";
    public const string HudTick = "hud.tick";
    public const string HudLag = "hud.lag";
    public const string HudZone = "hud.zone";
    public const string HudVent = "hud.vent";
    public const string PadA = "pad.a";
    public const string PadB = "pad.b";
    public const string PadX = "pad.x";
    public const string PadY = "pad.y";
    public const string PadCap = "pad.cap";
    public const string PreviewBody = "preview.body";
    public const string PreviewGrid = "preview.grid";
    public const string PreviewShock = "preview.shock";
    public const string PreviewFlashRing = "preview.flashRing";
    public const string PreviewFlashInner = "preview.flashInner";
    public const string PreviewFlashSoft = "preview.flashSoft";
    public const string PortraitAmbient = "portrait.ambient";
    public const string PortraitLocked = "portrait.locked";
    public const string SilhouetteFill = "silhouette.fill";
    public const string SilhouetteAccent = "silhouette.accent";
    public const string SilhouetteLocked = "silhouette.locked";
    public const string SilhouetteLockedAccent = "silhouette.lockedAccent";
    public const string SilhouetteOutline = "silhouette.outline";

    /// <summary>Every colour token above.</summary>
    public static readonly string[] Colors =
    [
        Surface0, GlassTop, GlassBottom, GlassLine, GlassRim, GlassCap, GlassLit, GlassPanel,
        SurfacePanel,
        SurfaceStrip,
        SurfaceModal,
        SurfaceCard,
        SurfaceCardItem,
        SurfaceTile,
        SurfaceButton,
        SurfaceSlot,
        SurfaceTooltip,
        SurfaceSheet,
        SurfaceHeader,
        SurfaceNotch,
        SurfaceDim,
        SurfaceSetup,
        SurfaceTileAlt,
        SurfaceResults,
        SurfacePreview,
        BackdropGlow,
        LineCard,
        LineRule,
        LineFrame,
        LineIdle,
        LineOff,
        LineSep,
        LineTile,
        Text1,
        Text2,
        TextOff,
        TextCaps,
        TextAlert,
        Ink,
        White,
        Black,
        Focus,
        GlyphDim,
        ScrimBreak,
        ScrimModal,
        ScrimBar,
        ScrimHud,
        ScrimLight,
        ScrimFaint,
        Shadow,
        BarTrack,
        Craft,
        DeltaGain,
        DeltaLoss,
        Owner1,
        Owner2,
        Owner3,
        Owner4,
        Hostile,
        Stripe,
        HudLimit,
        HudPlace,
        HudHostile,
        HudRail,
        HudFill,
        HudOutline,
        HudSealed,
        HudBreather,
        HudTick,
        HudLag,
        HudZone,
        HudVent,
        PadA,
        PadB,
        PadX,
        PadY,
        PadCap,
        PreviewBody,
        PreviewGrid,
        PreviewShock,
        PreviewFlashRing,
        PreviewFlashInner,
        PreviewFlashSoft,
        PortraitAmbient,
        PortraitLocked,
        SilhouetteFill,
        SilhouetteAccent,
        SilhouetteLocked,
        SilhouetteLockedAccent,
        SilhouetteOutline,
    ];

    /// <summary>The type tokens the client uses (design-system §3.1).</summary>
    public static readonly string[] Types = ["min", "body", "label", "num", "title", "display"];

    /// <summary>The motion tokens the client uses (design-system §2.4).</summary>
    public static readonly string[] Motions = ["fast", "base", "slow", "hold.confirm", "hold.leave", "pulse", "blink.max", "toast"];
}
