using System.Collections.Generic;

namespace Evolve.Ui;

// Presentation records (ADR-0003 §8): one per presentation/<kind>/<name>.json file. Moved out of the Godot client in
// N1 Issue 11 so the runner can parse and lint them without Godot (ADR-0006 §1: Evolve.Ui holds the UI's pure C#
// loaders and validators). Parsing is strict: an unknown field fails (PresentationBook).

/// <summary>A ring on the floor around a character: its radius in units (keep it equal to the rule's) and the element whose colour it takes.</summary>
public sealed record GroundRingDef
{
    public required float Radius { get; init; }
    public required string Element { get; init; }
}

/// <summary>A character's charged dash (Bulwark): a shield of five plates in front that fills while it gets ready, and a ring round everyone its buff covers.</summary>
public sealed record ChargeLookDef
{
    /// <summary>The key of the buff the charge gives (<c>verb/buff</c>).</summary>
    public required string Buff { get; init; }
}

/// <summary>One <c>presentation/&lt;kind&gt;/&lt;name&gt;.json</c> file (ADR-0003 §8): a content ID's model and looks. The sim never reads it;
/// the client draws from it and <c>evolve-runner validate</c> lints it (N1 Issue 11, <see cref="PresentationLint"/>).</summary>
public sealed record PresentationEntry
{
    public required string Id { get; init; }
    /// <summary>Looks like this entry (an enemy that takes another's place): everything of it but <see cref="Parts"/> and notes.</summary>
    public string? Like { get; init; }
    /// <summary>Things built onto the model: what tells a variant from the enemy whose place it takes.</summary>
    public ModelPartDef[]? Parts { get; init; }
    /// <summary>A model under the client (<c>res://art/…</c>: a .glb scene or a mesh resource).</summary>
    public string? Model { get; init; }
    /// <summary>Uniform scale applied to the model.</summary>
    public float Scale { get; init; } = 1f;
    /// <summary>Vertical offset so the model's feet sit on the floor.</summary>
    public float YOffset { get; init; }
    /// <summary>Turn about the up axis so the model's front lines up: characters and enemies face +Z, held weapons point −Z.</summary>
    public float YawDegrees { get; init; }
    /// <summary>Toon look (style guide): banded toon shading on the model's own materials.</summary>
    public bool Toon { get; init; } = true;
    /// <summary>The model's normals follow a smooth solid (<c>sculpt.py</c>, <c>hero.py</c>), so the hostile rim, elite and status
    /// looks use them. Otherwise they stand in a simple body shape for the facets (F12).</summary>
    public bool SmoothNormals { get; init; }
    /// <summary>Dark cartoon outline width in world units; 0 = none.</summary>
    public float Outline { get; init; } = 0.05f;

    /// <summary>
    /// Characters: the player-colour identity patch (Q-121 (b)) as <c>[x, y, z, size]</c> in metres in the model's own frame
    /// (x = the model's left, y = up from the feet, z = forward). Missing: on the left shoulder, from the mesh bounds.
    /// </summary>
    public float[]? Patch { get; init; }
    /// <summary>
    /// Glow points: on enemies, hostile red (style guide §8: every enemy has an emissive hostile feature); on characters,
    /// an identity mark the camera can't otherwise see (Sightline's lens). Each
    /// <c>[x, y, z, size]</c> in the model's own units (as exported: +Z forward, feet at 0), e.g. eyes the generator
    /// didn't paint. Drawn unlit, so fog and power cuts never hide them.
    /// </summary>
    public float[][]? Accents { get; init; }
    /// <summary>The accents' colour (hex); default the reserved hostile red. Characters use other colours (Sightline's
    /// white lens glint), never hostile red.</summary>
    public string? AccentColor { get; init; }
    /// <summary>Characters: size of worn implant kit pieces (style guide §11 per-character socket scale); 1 = default.</summary>
    public float ImplantScale { get; init; } = 1f;
    /// <summary>Characters: this body's own corrections per body slot (<c>head</c>, <c>arms</c>, <c>torso</c>, <c>legs</c>), on top of each piece's <see cref="MountDef"/>.</summary>
    public Dictionary<string, ImplantFitDef>? ImplantFit { get; init; }
    /// <summary>Characters: procedural motion amount (Q-120 (a)): 0 = still, 1 = full bob, lean and waddle.</summary>
    public float Motion { get; init; } = 1f;
    /// <summary>Rigged characters: how they walk and run (M6 character movement). Null = <see cref="GaitDef"/>'s defaults.</summary>
    public GaitDef? Gait { get; init; }
    /// <summary>A high-detail version of this model for close cameras (the main menu scene; <c>tools/assetgen/blender/hero.py</c>).</summary>
    public HeroDef? Hero { get; init; }
    /// <summary>Model enemies: how they walk, turn and pose for attacks (M6 enemy movement). Null = a rigid model.</summary>
    public CreatureDef? Creature { get; init; }

    /// <summary>Characters: a faint ring on the floor around them, how far something they do reaches (Meltdown's heat).</summary>
    public GroundRingDef? GroundRing { get; init; }

    /// <summary>Characters: how a dash with a cooldown of its own shows (Bulwark's shield charge).</summary>
    public ChargeLookDef? Charge { get; init; }

    public string? Notes { get; init; }
    /// <summary>
    /// N1 Issue 11: no art yet, on purpose. Coverage (<see cref="PresentationLint"/>) fails a weapon, enemy, character,
    /// arena or worn implant piece with no model unless this is true, so a greybox stand-in is a decision, never an accident
    /// (playtest 2026-11-17 G9: an orbiting cube).
    /// </summary>
    public bool Greybox { get; init; }
    /// <summary>
    /// Elite traits (<c>presentation/elites/*.json</c>, id = the trait's id): the overlay style drawn on elite model enemies,
    /// "plates", "streaks" or "pulse" (shaders/elite_overlay.gdshader; style guide §8). The colour is the trait's own.
    /// </summary>
    public string? Overlay { get; init; }
    /// <summary>
    /// The part rig (ADR-0004 §6, N1 Issue 9): the model's nodes driven by the sim (boss channels, its telegraphs, its walk)
    /// through client-side drivers registered by ID (<c>rig-driver/…</c>). One rig for every boss; null for a static model.
    /// </summary>
    public RigDef? Rig { get; init; }
    /// <summary>
    /// How this enemy's line attacks look while they hurt (playtest 2026-11-16 F1), chosen like a <see cref="RigPose"/>
    /// (telegraph shape and width range, first match): "bar" (a hot bar over the lane: a beam, a lunge; the default),
    /// "sweep" (the bar plus a fading afterimage fan over the arc it just swept, so a turning beam reads as one sweep) or
    /// "ram" (the body is the attack: a hot plow arc at its hit radius, speed streaks along the path behind it and
    /// scraping debris; the lane stays a warning outline, since only the passing body hurts).
    /// </summary>
    public AttackLookDef[]? AttackLooks { get; init; }
    /// <summary>
    /// Damage stages (asset-list §1, the spawn vent): below each <c>below</c> fraction of max HP the model becomes that
    /// stage's <c>model</c>. Ordered from the highest threshold down.
    /// </summary>
    public List<StageDef>? Stages { get; init; }
    /// <summary>
    /// Arena features (<c>presentation/features/*.json</c>, id = the feature kind's presentation key; ADR-0004 §6, N1 Issue 6):
    /// the <c>renderer/…</c> that draws it (the client's <c>FeatureRenderers</c>) and that renderer's parameters. A kind with no entry
    /// gets a default by what it does: blocking → wall-segment, a ground zone → the plain zone decal, a max-HP share → volume.
    /// </summary>
    public string? Renderer { get; init; }
    public FeatureLookDef? Feature { get; init; }
    /// <summary>Arenas (<c>presentation/arenas/*.json</c>, id = the arena's id): the kit entry its obstacles are built from.</summary>
    public string? Kit { get; init; }
    /// <summary>
    /// Kits (<c>presentation/kits/*.json</c>): models by role, "wall" and "cover" (segments of <see cref="Segment"/>
    /// metres, tiled along an obstacle's length), "pillar" (square obstacles), "breakable" (square breakable cover) and
    /// "crate" (smaller breakable cover). Pieces are built at game size, 1 m deep. Arena dressing is ground-layer:
    /// no outline (style guide §2).
    /// </summary>
    public Dictionary<string, string>? Pieces { get; init; }
    public float Segment { get; init; } = 2f;
    /// <summary>Kits: the arena floor, large panels with seams (style guide §3 layer 6: no high-frequency texture).</summary>
    public FloorDef? Floor { get; init; }
    /// <summary>Kits: the light in these arenas (null = the game's neutral light).</summary>
    public StageLight? Light { get; init; }
    /// <summary>Arenas: how this one is dressed: its edges, floor paint, light on the floor and what is outside it.</summary>
    public DressingDef? Dressing { get; init; }
    /// <summary>Arenas: the dirt set (<c>presentation/dirt/*.json</c>) this arena's floor and walls get each wave (G10, docs/art/stage-dirt.md). None = a clean floor.</summary>
    public string? DirtSet { get; init; }
    /// <summary>Dirt sets (<c>presentation/dirt/*.json</c>): what kinds of grime there are and how much. See <see cref="DirtDef"/>.</summary>
    public DirtDef? Dirt { get; init; }
    /// <summary>Enemies: a model left where it died until the wave ends (the vent's shutter; asset-list §1).</summary>
    public string? Remnant { get; init; }
    /// <summary>Damage stages: chips thrown when a stage breaks (with a 2-frame white flash; asset-list §1). 0 = none.</summary>
    public int StageChips { get; init; }
    /// <summary>
    /// M6 B5 r4: frames before a spawn on this enemy (a spawn marker within 1.5 u, the vent) over which its glow brightens
    /// toward white (asset-list §1 "spawn charge"); 0 = none.
    /// </summary>
    public int SpawnCharge { get; init; }
    /// <summary>Remnants: a white dust ring this wide when the remnant lands (0 = none), and a steam puff.</summary>
    public float RemnantRing { get; init; }
    public bool RemnantSteam { get; init; }
    /// <summary>Waves (<c>presentation/waves/*.json</c>, id = the wave's id): models on its objective zones.</summary>
    public List<SiteDef>? Sites { get; init; }
    /// <summary>Implant kit pieces: where the piece sits on a character (rule 9: data, not code). See <see cref="MountDef"/>.</summary>
    public MountDef? Mount { get; init; }
    /// <summary>
    /// Elements (<c>presentation/elements/*.json</c>, M6 B5; style guide §5): the projectile core's motion, "flicker",
    /// "sparkle", "jitter" or "drip" (shaders/projectile_core.gdshader). The core mesh is <see cref="Model"/>.
    /// </summary>
    public string? CoreMotion { get; init; }
    /// <summary>Elements: the status look on model enemies, "rise", "frost", "strobe" or "spots" (shaders/status_look.gdshaderinc).</summary>
    public string? StatusLook { get; init; }
    /// <summary>Elements (N1 Issue 24, interactions.md §16.3): the impact spark on a hit that adds stacks (WorldView.Sparks.cs).</summary>
    public SparkDef? Spark { get; init; }
    /// <summary>The impact-spark budget (<c>presentation/vfx/impact-spark.json</c>; §16.3): throttle, screen cap, flash gain.</summary>
    public SparkRulesDef? SparkRules { get; init; }
    /// <summary>
    /// Reactions (<c>presentation/reactions/*.json</c>, M6 B5 r2; style guide §9): the burst look, "shards", "blast",
    /// "chain", "crack", "hexring" or "bloom" (WorldView.Reactions.cs), its size in metres when the reaction has no radius,
    /// and how long it lasts.
    /// </summary>
    public string? Burst { get; init; }
    public float BurstSize { get; init; } = 1.2f;
    public float BurstSeconds { get; init; } = 0.4f;
    /// <summary>Enemy bullets (<c>presentation/vfx/enemy-bullet.json</c>; style guide §6).</summary>
    public BulletDef? Bullet { get; init; }
    /// <summary>Shots leaving their weapon (<c>presentation/vfx/muzzle.json</c>; WorldView.Muzzle.cs).</summary>
    public MuzzleDef? Muzzle { get; init; }
    /// <summary>A weapon's own shot, trail, muzzle, streak and aim looks (<c>presentation/weapons/*.json</c>; WorldView.Looks.cs).</summary>
    public WeaponLookDef? Look { get; init; }
    /// <summary>Named shot shapes a weapon look picks by key (<c>presentation/vfx/shot-shapes.json</c>).</summary>
    public Dictionary<string, ShotShapeDef>? Shapes { get; init; }
}

/// <summary>A plain part on a model, in the model's own frame and units (+X its left, +Y up, +Z forward); it rides the nearest bone.</summary>
public sealed record ModelPartDef
{
    /// <summary><c>box</c>, <c>cone</c>, <c>tube</c> or <c>ball</c>; or a <see cref="Model"/>.</summary>
    public string Shape { get; init; } = "box";
    public string? Model { get; init; }
    public float[] At { get; init; } = [0f, 0f, 0f];
    /// <summary>Width, height, depth; for a model its scale in each.</summary>
    public float[] Size { get; init; } = [0.1f, 0.1f, 0.1f];
    /// <summary>Degrees about X, Y, Z (a cone or tube points up).</summary>
    public float[] Turn { get; init; } = [0f, 0f, 0f];
    public string Color { get; init; } = "#7d8794";
    /// <summary>Unlit: a lamp, an eye.</summary>
    public bool Glow { get; init; }
    /// <summary>The bone it rides, when the nearest is the wrong one.</summary>
    public string? Bone { get; init; }
}

/// <summary>
/// The close-camera version of a model: same frame, scale, skeleton and clips as the game model, so only the surface
/// changes. <c>Accents</c> replaces the game model's glow points (null = keep them). <c>Skin</c>: the colour light takes on
/// shining through the thin parts of a living body (thinness baked by <c>tools/assetgen/blender/thin.py</c>); null = solid.
/// </summary>
public sealed record HeroDef
{
    public string Model { get; init; } = "";
    public float Outline { get; init; } = 0.013f;
    public float[][]? Accents { get; init; }
    public string? Skin { get; init; }
}

/// <summary>
/// One weapon's looks (playtest 2026-11-17 G6: "aim and some weapons are just bar indicators/shots"). Every field is optional;
/// the defaults draw what the weapon drew before. Kinds are registry keys read by WorldView.Looks.cs, so a new style is one
/// new case plus data, never a core-loop edit.
/// </summary>
public sealed record WeaponLookDef
{
    /// <summary>Shot (and lob) shape: a key in <c>vfx/shot-shapes</c>; null = the element's core.</summary>
    public string? Shot { get; init; }
    /// <summary>Shot stretch along the flight and across it (1 = the shape's own size).</summary>
    public float ShotLength { get; init; } = 1f;
    public float ShotWidth { get; init; } = 1f;
    /// <summary>Trail length and width multipliers (0 length = no trail).</summary>
    public float TrailLength { get; init; } = 1f;
    public float TrailWidth { get; init; } = 1f;
    /// <summary>Muzzle flash: "burst" (glow), "cone" (wide spray), "ring" (a ring around the barrel), "star" (cross flare) or "none".</summary>
    public string Muzzle { get; init; } = "burst";
    public float MuzzleSize { get; init; } = 1f;
    /// <summary>Beam, strike and arc streaks: "bar" (flat line), "beam" (hot core in a glow sheath), "bolt" (jagged arc), "burn" (a beam of fire that leaves flames along its line), "harpoon" (a spear that flies out on a chain and is reeled back). Cones have their own look (<see cref="Cone"/>).</summary>
    public string Streak { get; init; } = "bar";
    public float StreakWidth { get; init; } = 1f;
    /// <summary>
    /// How a cone attack looks: "wedge" (a flat pulse of its true angle), "flame" or "spray" (a steady stream from the muzzle
    /// while it fires) "swing" (the weapon itself sweeps across the cone) or "whip" (a lash that rolls across it and cracks). Reach and angle always come from the attack.
    /// </summary>
    public string Cone { get; init; } = "wedge";
    /// <summary>
    /// Hand-aim indicator: "chevron", "laser" (sight line out to range), "cone" (the spray's width out to range) or "lob" (an
    /// arc to the landing ring). Range, cone width and landing radius come from the weapon's own content data, never from here.
    /// </summary>
    public string Aim { get; init; } = "chevron";
    /// <summary>
    /// Orbiting saws and mines (WorldView.Looks.cs): a saw is a toothed steel blade with a glowing hub (its size is the
    /// delivery's <c>sawRadius</c>), a mine a steel puck with prongs and a light. Points = the blade's teeth or the mine's
    /// prongs; rough = alternate teeth hooked deeper (a grinder) and prongs bent up like spikes.
    /// </summary>
    public int DeployPoints { get; init; } = 10;
    public bool DeployRough { get; init; }
}

/// <summary>A shot shape built from one primitive: "sphere", "capsule", "cylinder", "prism" (a 4-sided spike) or "box".</summary>
public sealed record ShotShapeDef
{
    public string Mesh { get; init; } = "sphere";
    /// <summary>Half-width in metres.</summary>
    public float Radius { get; init; } = 0.1f;
    /// <summary>Length along the flight in metres.</summary>
    public float Length { get; init; } = 0.2f;
}

/// <summary>
/// Player shots leave the weapon that fired them (presentation only): a new shot starts at the muzzle (the front of the
/// weapon model, <c>TipInset</c> m back) and runs straight onto the sim's path, meeting it <c>ConvergeDistance</c> m out. An orbiting weapon faces
/// the way it fired for <c>FaceSeconds</c>, then eases back to its orbit tangent over <c>ReturnSeconds</c>; every weapon
/// kicks back <c>Recoil</c> m over <c>RecoilSeconds</c>; a flash of <c>FlashSize</c> m sits on the muzzle for <c>FlashSeconds</c>.
/// </summary>
public sealed record MuzzleDef
{
    public float ConvergeDistance { get; init; } = 4f;
    public float TipInset { get; init; } = 0.04f;
    public float FaceSeconds { get; init; } = 0.35f;
    public float ReturnSeconds { get; init; } = 0.3f;
    public float Recoil { get; init; } = 0.08f;
    public float RecoilSeconds { get; init; } = 0.08f;
    public float FlashSeconds { get; init; } = 0.06f;
    public float FlashSize { get; init; } = 0.3f;
}

/// <summary>
/// Enemy bullet look (style guide §6): camera-facing, white-hot centre (<c>Core</c> of the radius), hostile body, a dark rim
/// of <c>RimPixels</c>. A pill stretched <c>PillStretch</c>× along its flight above <c>PillSpeed</c> u/s; the heavy large
/// orb (an inner ring) from <c>LargeRadius</c>.
/// </summary>
/// <summary>
/// An element's impact spark (interactions.md §16.3): the same shape as its projectile core and status look, so it reads in
/// greyscale. <c>Shape</c>: "tongues" (Thermal, 2-3 upward flame tongues), "shard" (Cryo, a 6-point shard pop), "fork"
/// (Shock, a forked zigzag), "splat" (Toxic, 3 falling drops). <c>Sizes</c>: metres for the target's stacks after the hit
/// at 1-2 / 3-4 / 5+ (R2).
/// </summary>
public sealed record SparkDef
{
    public string Shape { get; init; } = "";
    public float[] Sizes { get; init; } = [0.35f, 0.5f, 0.7f];
    public float Seconds { get; init; } = 0.22f;
}

/// <summary>The spark budget (§16.3): one spark per enemy per element at most every <c>MinFrames</c>; at most <c>ScreenCap</c>
/// alive (oldest dropped); <c>FlashReductionGain</c> scales the brightness with flash reduction on.</summary>
public sealed record SparkRulesDef
{
    public int MinFrames { get; init; } = 6;
    public int ScreenCap { get; init; } = 32;
    public float FlashReductionGain { get; init; } = 0.6f;
}

public sealed record BulletDef
{
    public float PillSpeed { get; init; } = 12f;
    public float PillStretch { get; init; } = 2.2f;
    public float LargeRadius { get; init; } = 0.35f;
    public float Core { get; init; } = 0.45f;
    public float RimPixels { get; init; } = 2f;
    /// <summary>The rim's largest share of the bullet's radius (B5 lock: keeps the red body readable at max zoom).</summary>
    public float RimCap { get; init; } = 0.25f;
}

/// <summary>
/// Procedural locomotion for a rigged character (M6 character movement; <c>WorldView.Gait.cs</c>). Feet are planted in
/// the world and stepped by distance travelled (two-bone IK), so they never slide whatever the move and aim directions;
/// the body leans into the move on a spring (weight on start and stop). Units: world units (u), degrees, seconds.
/// Each character's values are its flavour (presentation/characters/*.json); the defaults are Baseline's neutral jog.
/// </summary>
public sealed record GaitDef
{
    /// <summary>Ground covered per step at full speed (u). Shortened at low speed and capped by what the legs can reach.</summary>
    public float Stride { get; init; } = 1.0f;
    /// <summary>Share of a cycle each foot is in the air (0.4 walk … 0.75 bounding run; above 0.5 both feet leave the ground).</summary>
    public float Duty { get; init; } = 0.74f;
    /// <summary>Foot lift at mid-swing (u).</summary>
    public float Lift { get; init; } = 0.1f;
    /// <summary>Hips dip at each landing (u).</summary>
    public float Bounce { get; init; } = 0.045f;
    /// <summary>Hips lower at full speed (u): a running crouch, which also gives the legs more reach.</summary>
    public float Crouch { get; init; } = 0.06f;
    /// <summary>Lean into the move at full speed (degrees).</summary>
    public float Lean { get; init; } = 9f;
    /// <summary>Extra lean from speeding up or slowing down (degrees at a hard start or stop).</summary>
    public float AccelLean { get; init; } = 8f;
    /// <summary>Lean spring: natural frequency (rad/s) and damping ratio (below 1 rocks past upright on a stop).</summary>
    public float Stiffness { get; init; } = 14f;
    public float Damping { get; init; } = 0.45f;
    /// <summary>Hips roll toward the planted leg (degrees): a waddle.</summary>
    public float Sway { get; init; } = 2.5f;
    /// <summary>Share of the angle between aim and move that the hips turn toward the move (strafe, backpedal); and its cap.</summary>
    public float Twist { get; init; } = 0.6f;
    public float MaxTwist { get; init; } = 50f;
    /// <summary>Free arms swing against the legs (degrees each way at full speed).</summary>
    public float ArmSwing { get; init; } = 28f;
    /// <summary>Feet apart, as a multiple of the rig's own hip width.</summary>
    public float Stance { get; init; } = 1f;
    /// <summary>How fast the body turns to a new facing (1/s; higher = snappier).</summary>
    public float Turn { get; init; } = 18f;
    /// <summary>Second foot lifts this much less and lands this much harder (0–1): a limp.</summary>
    public float Limp { get; init; } = 0f;
    /// <summary>A fast tremor through the chest and head (degrees), strongest when still.</summary>
    public float Shiver { get; init; } = 0f;
    /// <summary>When still, a foot this far from its place steps back under the body (u).</summary>
    public float Settle { get; init; } = 0.12f;
    /// <summary>How far a hand turns a held weapon toward its own target, away from the body's facing (degrees): out to
    /// its own side, and across the body. Beyond that the weapon stops at the edge, so it never points out of the back.</summary>
    public float ArmReach { get; init; } = 120f;
    public float ArmCross { get; init; } = 60f;
}

/// <summary>
/// Enemy movement (M6; <c>WorldView.Creatures.cs</c>). Body motion works on any model; <see cref="Bones"/> needs a rigged
/// one (<c>tools/assetgen/blender/rig_enemy.py</c>). Units: world units (u), degrees, seconds. Angles in the model's
/// frame: pitch + = nose down, yaw + = turn to its left, roll + = tip to its right.
/// </summary>
public sealed record CreatureDef
{
    /// <summary>Ground covered per full gait cycle (u): the legs' phase advances by distance, so steps match the ground.</summary>
    public float StepLength { get; init; } = 0.6f;
    /// <summary>What it faces: "move" (its walk), "target" (its target player) or "none" (fixed; turrets turn <see cref="AimBone"/>).</summary>
    public string Face { get; init; } = "move";
    /// <summary>Faces its attack's direction while showing one (not circles).</summary>
    public bool FaceAttack { get; init; } = true;
    /// <summary>Turn rate (1/s; higher = snappier). Doubled while striking.</summary>
    public float Turn { get; init; } = 8f;
    /// <summary>Lean into the move at full speed, extra lean from speeding up or stopping (degrees), and the lean spring
    /// (natural frequency rad/s, damping ratio; below 1 rocks past upright on a stop).</summary>
    public float Lean { get; init; } = 6f;
    public float AccelLean { get; init; } = 4f;
    public float Stiffness { get; init; } = 12f;
    public float Damping { get; init; } = 0.5f;
    /// <summary>Body rises this much (u) twice per cycle at full speed, and rolls side to side (degrees) once per cycle.</summary>
    public float Bob { get; init; } = 0.03f;
    public float Roll { get; init; } = 3f;
    /// <summary>A slow height pulse (fraction of height, per second): breathing, always on.</summary>
    public float Breathe { get; init; } = 0.02f;
    public float BreatheRate { get; init; } = 0.5f;
    /// <summary>A float up and down (u, cycles per second): hovering machines.</summary>
    public float Hover { get; init; }
    public float HoverRate { get; init; } = 0.6f;
    /// <summary>Sinks this far (u) while the sim has it sitting on an objective's spot (Ballast).</summary>
    public float Sit { get; init; }
    /// <summary>Tips back this far (degrees) on a hit, recovering in ~0.2 s.</summary>
    public float Flinch { get; init; } = 6f;
    /// <summary>A bone turned toward the attack or the target (a turret), relative to the body.</summary>
    public string? AimBone { get; init; }
    public List<CreatureBone> Bones { get; init; } = [];
    /// <summary>Jointed limbs: feet that plant and step, hands that hold something (see <see cref="CreatureLimb"/>).</summary>
    public List<CreatureLimb> Limbs { get; init; } = [];
    /// <summary>Stepping limbs: the part of the cycle a foot stays planted, how high it lifts (u), how far the heel rolls up
    /// at push-off (degrees), and how much lower the body rides at full speed (u), so the legs can reach.</summary>
    public float Duty { get; init; } = 0.5f;
    public float StepLift { get; init; } = 0.12f;
    public float ToeOff { get; init; } = 30f;
    public float Settle { get; init; }
    /// <summary>Attack poses, by the telegraph it shows; all matching rules add up.</summary>
    public List<CreaturePose> Poses { get; init; } = [];
    /// <summary>Attack motions as one continuous move through timed poses (see <see cref="CreatureTrack"/>).</summary>
    public List<CreatureTrack> Tracks { get; init; } = [];
}

/// <summary>
/// An attack as one motion: poses at times <c>At</c> (seconds from the strike; negative = during the wind-up), passed
/// through on a smooth curve, for a telegraph of <c>Shape</c> and width like a pose's. A wind-up that never strikes
/// (interrupted) relaxes back.
/// </summary>
public sealed record CreatureTrack
{
    public string? Shape { get; init; }
    public float MinWidth { get; init; }
    public float MaxWidth { get; init; } = float.MaxValue;
    public List<CreaturePose> Keys { get; init; } = [];
}

/// <summary>One posed bone. Per gait cycle (at full speed; scaled down when slower): <c>Swing</c> degrees along the move
/// (+ = the bone's tip forward), <c>Lift</c> degrees up while it swings forward (legs that point out sideways), <c>Twist</c>
/// degrees of yaw, offset by <c>Phase</c> (0–1) and twice per cycle when <c>Double</c>. <c>Idle</c> degrees of roll
/// sway at <c>IdleRate</c> Hz while standing; <c>Rest</c> [pitch, yaw, roll] is a constant offset.</summary>
public sealed record CreatureBone
{
    public string Bone { get; init; } = "";
    public float Swing { get; init; }
    public float Lift { get; init; }
    public float Twist { get; init; }
    public float Phase { get; init; }
    public bool Double { get; init; }
    public float Idle { get; init; }
    public float IdleRate { get; init; } = 0.7f;
    public float[]? Rest { get; init; }
    /// <summary>Degrees of pitch and roll per cycle, whatever way the bone points (a flexing back, a nodding neck, swaying hips).</summary>
    public float Nod { get; init; }
    public float Tilt { get; init; }
}

/// <summary>
/// A two-joint limb solved to reach a point: <c>Upper</c> → <c>Lower</c> → <c>End</c> (bone names; the rest pose's bend
/// sets which way the knee goes). With <c>Hold</c>, the end keeps its rest grip on that bone (hands on a rifle).
/// Otherwise it is a foot: planted while the body passes over it, then stepping forward, at <c>Phase</c> of the gait cycle;
/// <c>Toe</c> is the bone at its ground contact.
/// </summary>
public sealed record CreatureLimb
{
    public string Upper { get; init; } = "";
    public string Lower { get; init; } = "";
    public string End { get; init; } = "";
    public string? Toe { get; init; }
    public string? Hold { get; init; }
    public float Phase { get; init; }
}

/// <summary>
/// An attack pose: for a telegraph of <c>Shape</c> ("Line", "Circle", "Arc", "Fan"; null = any) whose width is within
/// [MinWidth, MaxWidth], at <c>Stage</c> "windup" (eases in with the wind-up), "active" (while it strikes, held
/// <c>Hold</c> s after) or "recover" (after the hold, fading over <c>Recover</c> s). <c>Lean</c> degrees forward,
/// <c>Crouch</c> u down, <c>Squash</c> (flatter and wider), <c>Grow</c> (uniform), <c>Stretch</c> (longer along its
/// facing), <c>Shake</c> degrees of fast tremor, and <c>Bones</c>: bone → [pitch, yaw, roll] degrees. <c>Shift</c>: bone →
/// [x, y, z] moved, and <c>Feet</c>: a limb's end bone → [x, y, z] its foot moves (model units). <c>Air</c> 0–1: feet leave
/// the ground and follow the body. <c>Pulse</c> s: an active pose kicks in and fades again this often (a shot's recoil).
/// </summary>
public sealed record CreaturePose
{
    public string? Shape { get; init; }
    public float MinWidth { get; init; }
    public float MaxWidth { get; init; } = float.MaxValue;
    public string Stage { get; init; } = "windup";
    public float Hold { get; init; } = 0.12f;
    public float Recover { get; init; } = 0.4f;
    public float Lean { get; init; }
    public float Crouch { get; init; }
    public float Squash { get; init; }
    public float Grow { get; init; }
    public float Stretch { get; init; }
    public float Shake { get; init; }
    public Dictionary<string, float[]>? Bones { get; init; }
    public Dictionary<string, float[]>? Shift { get; init; }
    public Dictionary<string, float[]>? Feet { get; init; }
    public float Air { get; init; }
    public float Pulse { get; init; }
    /// <summary>In a <see cref="CreatureTrack"/>: when, in seconds from the strike.</summary>
    public float At { get; init; }
}

/// <summary>
/// A part rig (ADR-0004 §6, N1 Issue 9): drivers applied in order. Node names may end in <c>*</c> (a prefix glob,
/// <c>petal_*</c>). The art brief rule: a boss model's node names match its rig.
/// </summary>
public sealed record RigDef
{
    public List<RigDriverDef> Drivers { get; init; } = [];
}

/// <summary>
/// One rig driver (client registry, <c>rig-driver/…</c>):
/// <list type="bullet">
/// <item><c>rig-driver/hinge</c>: <c>nodes</c> tilt about their base (local −Z = out) from shut (<c>from</c> channel set) to
/// <c>open</c> degrees over <c>openFrames</c> (eased out), creep to <c>warn</c> with the <c>timer</c> channel's last second, slam
/// shut in <c>sealFrames</c>; node index 0 hangs <c>skew</c> degrees off from boss phase 2 (<c>channel/phase</c>); <c>lamps</c> show
/// while shut; <c>core</c> goes hot (1 Hz pulse), flickers 4 Hz in the last second, flashes white for 2 frames on opening.</item>
/// <item><c>rig-driver/gait</c>: <c>nodes</c> (two legs) swing ±<c>stride</c>° over <c>stepLength</c> of ground with a body
/// <c>bob</c>; <c>arms</c> counter-swing at half.</item>
/// <item><c>rig-driver/poses</c>: the first <c>poses</c> rule whose telegraph (shape, width range) this enemy shows picks a pose
/// (<c>ram</c>, <c>baton</c>, <c>beam</c>, <c>overhead</c>) for <c>arms</c> [ram, baton]; while the <c>from</c> channel is set
/// and no pose shows, the body leans <c>jamLean</c>° with the ram out and shudders.</item>
/// <item><c>rig-driver/dock</c>: while <c>from</c> (0-1) is set the body turns to the engine beside it, rises onto it (<c>rise</c>, <c>lean</c>),
/// reaches round it with its first arm (<c>reach</c>°) and trembles; <c>timer</c> (0-1) tips it back (<c>tip</c>°). <c>nodes</c> show
/// only from boss phase <c>wearFrom</c> on.</item>
/// <item><c>rig-driver/limb</c>: a part at the end of an arm that comes over the arena's side (<c>arm</c> m thick, drawn by the client). It
/// climbs in and out over that side, faces its attack or the middle, raises itself (<c>lift</c> m) for a wide line and lies down
/// while <c>from</c> is set. <c>nodes</c> spread (<c>open</c>°) or slide apart (<c>slide</c> m) while it lies open.</item>
/// <item><c>rig-driver/attack-sources</c>: where its attacks come from: an emitter on the crown (<c>crown</c> m) for thin
/// lines (≤ <c>beamWidth</c>), a vent ring (<c>ventRadius</c>) for ring telegraphs, pods lobbed from a hatch onto owner-less
/// circles ≤ <c>podRadius</c>, floor conduits to its other line telegraphs (hazard bands).</item>
/// </list>
/// </summary>
public sealed record RigDriverDef
{
    public required string Use { get; init; }
    public string[] Nodes { get; init; } = [];
    public string[] Arms { get; init; } = [];
    public string[] Lamps { get; init; } = [];
    public string? Core { get; init; }
    /// <summary>The channel the driver follows (hinge: shut while set; poses: the lean while set).</summary>
    public string? From { get; init; }
    /// <summary>A seconds-left channel (hinge: the creep in the last second).</summary>
    public string? Timer { get; init; }
    /// <summary>Numbers by name (degrees, metres of the model, frames at 60 fps).</summary>
    public Dictionary<string, float> Params { get; init; } = [];
    public List<RigPose> Poses { get; init; } = [];

    public float P(string name, float fallback) => Params.TryGetValue(name, out float v) ? v : fallback;
}

/// <summary>One <see cref="RigDriverDef.Poses"/> rule: a telegraph of <c>Shape</c> whose width is within [MinWidth, MaxWidth].</summary>
public sealed record AttackLookDef
{
    public string Shape { get; init; } = "Line";
    public float MinWidth { get; init; }
    public float MaxWidth { get; init; } = float.MaxValue;
    public string Look { get; init; } = "bar";
}

public sealed record RigPose
{
    public string Shape { get; init; } = "";
    public float MinWidth { get; init; }
    public float MaxWidth { get; init; } = float.MaxValue;
    public string Pose { get; init; } = "";
}

/// <summary>A kit's floor: <c>Color</c> panels <c>Panel</c> metres square, <c>Seam</c> lines between them, every other
/// panel <c>Checker</c> lighter (a faint large-scale pattern for scale and speed).</summary>
public sealed record FloorDef
{
    public string Color { get; init; } = "#333A3D";
    public string Seam { get; init; } = "#2A3033";
    public float Panel { get; init; } = 2f;
    public float Checker { get; init; } = 0.03f;
    /// <summary>"panels" (the lab: square panels, every other one lighter), "concrete" (big cracked slabs) or "plates" (riveted steel).</summary>
    public string Style { get; init; } = "panels";
    /// <summary>Concrete and plates: damp or rusty patches, and how worn it all is (0-1).</summary>
    public string Stain { get; init; } = "#2A2622";
    public float Wear { get; init; } = 0.5f;

    public static readonly string[] Styles = ["panels", "concrete", "plates"];
}

/// <summary>A kit's light: what the room does to every colour in it. Small steps only: players, elements and hostile red must keep their hue.</summary>
public sealed record StageLight
{
    public string Ambient { get; init; } = "#CCD9E6";
    public float AmbientEnergy { get; init; } = 0.5f;
    public string Sun { get; init; } = "#FFFFFF";
    public float SunEnergy { get; init; } = 1f;
    public string Background { get; init; } = "#0F1214";
}

/// <summary>How one arena is dressed (docs/art/warehouse-look.md). Presentation only: nothing here blocks, hurts or moves the play area.</summary>
public sealed record DressingDef
{
    /// <summary>Kit pieces per side ("north", "east", "south", "west"), and "gap" for the rim of every gap in the floor. Several,
    /// separated by commas, take turns along the side ("wall-tall, wall-window"). A side not named keeps the kit's plain wall.</summary>
    public Dictionary<string, string> Edges { get; init; } = [];
    /// <summary>Kit pieces outside the play area (racks, doors, drums).</summary>
    public List<StageProp> Props { get; init; } = [];
    /// <summary>Old paint on the floor.</summary>
    public List<StageMark> Marks { get; init; } = [];
    /// <summary>Lamp light on the floor: at most 8.</summary>
    public List<StagePool> Pools { get; init; } = [];
    /// <summary>Daylight through a roof window: X, Y, W, D and Strength.</summary>
    public StagePool? Skylight { get; init; }
    /// <summary>Walkways set into the floor: grating with a steel edge.</summary>
    public List<StagePool> Grates { get; init; } = [];
    /// <summary>Holes outside the play area (X, Y, W, D): a shaft beyond a railing.</summary>
    public List<StagePool> Pits { get; init; } = [];
    /// <summary>This room's own light; null = the kit's.</summary>
    public StageLight? Light { get; init; }
    /// <summary>A light the arena goes over to in the last stage of a boss with stages, with the north landing open (the Retriever's daylight).</summary>
    public StageLight? LastLight { get; init; }
    /// <summary>"" = dark; "shaft" = a lift shaft that slides past while the lift climbs, with a lit landing on the side enemies board from;
    /// "building" = the rest of the warehouse, fading into the dark.</summary>
    public string Outside { get; init; } = "";

    public static readonly string[] Sides = ["north", "east", "south", "west"];
    public static readonly string[] Outsides = ["", "shaft", "building"];
    public const int MaxPools = 8, MaxGrates = 6, MaxGaps = 6;
    /// <summary>The obstacle look that means "no floor here".</summary>
    public const string Gap = "gap";
}

/// <summary>A kit piece outside the play area, in arena metres (y north), turned <c>Yaw</c> degrees (0 = faces south, the camera).</summary>
public sealed record StageProp
{
    public string Piece { get; init; } = "";
    public float X { get; init; }
    public float Y { get; init; }
    public float Yaw { get; init; }
    public float Scale { get; init; } = 1f;
    /// <summary>Height off the floor (below 0: seen past an open edge), and degrees a second it turns like a fan.</summary>
    public float Up { get; init; }
    public float Spin { get; init; }
}

/// <summary>Floor paint: a bar <c>W</c> × <c>D</c>, or <c>Text</c> of letter height <c>D</c>.</summary>
public sealed record StageMark
{
    public string? Text { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public float W { get; init; } = 1f;
    public float D { get; init; } = 0.15f;
    public float Yaw { get; init; }
}

public sealed record StagePool
{
    public float X { get; init; }
    public float Y { get; init; }
    public float Radius { get; init; } = 5f;
    public float W { get; init; }
    public float D { get; init; }
    public float Strength { get; init; } = 0.3f;
}

/// <summary>One <see cref="PresentationEntry.Sites"/> rule: on objective zones of <c>Radius</c>, show <c>Model</c>
/// (at <c>Scale</c>), unless an enemy <c>Unless</c> stands on that zone.</summary>
public sealed record SiteDef
{
    public float Radius { get; init; }
    public string Model { get; init; } = "";
    public float Scale { get; init; } = 1f;
    public string? Unless { get; init; }
}

/// <summary>One <see cref="PresentationEntry.Stages"/> step: below <c>Below</c> × max HP, show <c>Model</c>.</summary>
public sealed record StageDef
{
    public float Below { get; init; }
    public string Model { get; init; } = "";
    /// <summary>M6 B5 r4: the stage's glow behaviour, "flicker" (~6 Hz, uneven) or "stutter" (drops out 3 frames every ~0.5 s); null = steady.</summary>
    public string? Glow { get; init; }
    /// <summary>Seconds between smoke puffs (0 = none).</summary>
    public float SmokeEvery { get; init; }
    /// <summary>A dark crack decal of this radius on the floor around it (0 = none).</summary>
    public float Crack { get; init; }
}

/// <summary>
/// An implant piece's mount. <c>bone</c> = shared-biped bone name; with <c>mirror</c> the piece is a pair on the
/// <c>.L</c> and <c>.R</c> bones; <c>next</c> + <c>along</c> slide the anchor toward another bone (thigh → shin, 0–1);
/// <c>fit</c> = "crown" (centred on the head mesh's crown, <c>size</c> × its width, the piece's rim <c>offset[1]</c> × size
/// below the top of the head), "limb" (playtest 2026-11-16 F13: the piece wraps the limb segment from <c>bone</c> to
/// <c>next</c>, or to its first child bone: its height runs along the segment, at most <c>size</c> × the segment's length,
/// its width at most <c>girth</c> × the limb's own thickness (measured from the skinned mesh), centred at <c>along</c>
/// and kept inside the segment, so it bends with that bone only; <c>offset</c> is in limb radii) or "bone"; otherwise <c>size</c> and <c>offset</c> are fractions of the character's height (offset x points
/// outward on mirrored pieces); <c>sizeBy</c> = "width" or "height"; <c>depth</c> "back" measures offset z from the back.
/// </summary>
public sealed record MountDef
{
    public string Bone { get; init; } = "chest";
    public string? Next { get; init; }
    public float Along { get; init; }
    public bool Mirror { get; init; }
    public string Fit { get; init; } = "bone";
    public float Size { get; init; } = 0.2f;
    public string SizeBy { get; init; } = "width";
    public float[] Offset { get; init; } = [0f, 0f, 0f];
    public string? Depth { get; init; }
    /// <summary>"limb" fit: the piece's width as a multiple of the limb's diameter (a cuff sits a little proud of it).</summary>
    public float Girth { get; init; } = 1.2f;
}

/// <summary>How a worn implant is corrected for one character (user 2026-12-25: "Implants are not fitting onto the body well").</summary>
public sealed record ImplantFitDef
{
    public float Scale { get; init; } = 1f;
    /// <summary>Moved by this share of the body's height: outward (mirrored for pairs), up, forward.</summary>
    public float[] Offset { get; init; } = [0f, 0f, 0f];
    /// <summary>Limb pieces: how far down the limb (0-1); null = the piece's own.</summary>
    public float? Along { get; init; }
    /// <summary>Limb pieces: how far they lean with the bone (1 = all the way, 0 = upright).</summary>
    public float Follow { get; init; } = 1f;
}

/// <summary>
/// A feature renderer's parameters (<c>presentation/features/*.json</c> › <c>feature</c>). Every field has today's value as
/// its default, so a kind that reuses a renderer needs only the fields it changes.
/// </summary>
public sealed record FeatureLookDef
{
    /// <summary>volume: the on area's fill and edge, and a warned area's edge ([r, g, b, a], 0–1).</summary>
    public float[] Fill { get; init; } = [0.35f, 0.9f, 0.3f, 0.28f];
    public float[] Edge { get; init; } = [0.45f, 1f, 0.35f, 0.9f];
    public float[] WarningEdge { get; init; } = [1f, 0.85f, 0.2f, 0.95f];
    /// <summary>wall-segment: the fence height, the posts' height and width, and the most space between posts (units).</summary>
    public float Height { get; init; } = 1.2f;
    public float PostHeight { get; init; } = 1.7f;
    public float PostWidth { get; init; } = 0.6f;
    public float PostSpacing { get; init; } = 4f;
    /// <summary>stripes: the last frames of a live floor blink as its end warning; it powers down over this many frames.</summary>
    public int EndFrames { get; init; } = 30;
    public int PowerDownFrames { get; init; } = 12;
}

/// <summary>
/// A stage dirt set (<c>presentation/dirt/*.json</c>; playtest 2026-11-17 G10; docs/art/stage-dirt.md). Which set an arena
/// uses is the arena presentation entry's <c>dirtSet</c>. Counts are densities, so every arena size gets the same look.
/// Presentation only: nothing here touches the sim or its RNG streams.
/// </summary>
public sealed record DirtDef
{
    /// <summary>Per wave a "dirtiness" is drawn from this range (min, max); it scales every kind's count. 0 = spotless.</summary>
    public float[]? Dirtiness { get; init; }
    /// <summary>Optional moods: per wave one is picked (by <c>Weight</c>), so waves differ in character, not just in amount.</summary>
    public List<DirtMood>? Moods { get; init; }
    public List<DirtKind>? Kinds { get; init; }
}

/// <summary>A mood: kind name → count multiplier (a kind it doesn't list keeps 1).</summary>
public sealed record DirtMood
{
    public string Name { get; init; } = "";
    public float Weight { get; init; } = 1f;
    public Dictionary<string, float>? Kinds { get; init; }
}

/// <summary>
/// One kind of dirt. <c>Shape</c>: "stain", "scorch", "puddle", "scuff", "chips", "streak" (wall drips) or "edge" (grime along
/// the base of walls and cover); <c>Place</c>: "floor" (default; anywhere open), "edge" (along obstacle and boundary bases) or
/// "wall" (on the camera-facing face of the far wall and tall obstacles). <c>Count</c> is per 100 m² of floor, or per 10 m of
/// edge / wall. <c>Size</c> is the decal's long side in metres (edge: its length; wall: its drip height) and <c>Elongation</c>
/// its short side as a fraction of the long one (edge: its depth across the floor, in metres, as a range).
/// </summary>
public sealed record DirtKind
{
    public string Name { get; init; } = "";
    public string Shape { get; init; } = "stain";
    public string Place { get; init; } = "floor";
    public float[]? Count { get; init; }
    public float[]? Size { get; init; }
    public float[]? Elongation { get; init; }
    public string Color { get; init; } = "#101213";
    public float[]? Alpha { get; init; }
    /// <summary>Decals dropped together (debris, spatter): each is placed within <c>Spread</c> metres of the cluster centre.</summary>
    public int[]? Cluster { get; init; }
    public float Spread { get; init; } = 0.8f;
}
