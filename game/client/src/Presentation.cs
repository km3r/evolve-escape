using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Evolve.Client;

/// <summary>One <c>presentation/&lt;kind&gt;/&lt;name&gt;.json</c> file (ADR-0003 §8): a content ID's model. Client only.</summary>
public sealed record PresentationEntry
{
    public required string Id { get; init; }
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
    /// <summary>Characters: procedural motion amount (Q-120 (a)): 0 = still, 1 = full bob, lean and waddle.</summary>
    public float Motion { get; init; } = 1f;
    /// <summary>Rigged characters: how they walk and run (M6 character movement). Null = <see cref="GaitDef"/>'s defaults.</summary>
    public GaitDef? Gait { get; init; }
    /// <summary>A high-detail version of this model for close cameras (the main menu scene; <c>tools/assetgen/blender/hero.py</c>).</summary>
    public HeroDef? Hero { get; init; }
    /// <summary>Model enemies: how they walk, turn and pose for attacks (M6 enemy movement). Null = a rigid model.</summary>
    public CreatureDef? Creature { get; init; }

    /// <summary>The model's own correction: yaw, then uniform scale.</summary>
    public Basis Fix => new Basis(Vector3.Up, Mathf.DegToRad(YawDegrees)).Scaled(new Vector3(Scale, Scale, Scale));
    public string? Notes { get; init; }
    /// <summary>
    /// Elite traits (<c>presentation/elites/*.json</c>, id = the trait's id): the overlay style drawn on elite model enemies,
    /// "plates", "streaks" or "pulse" (shaders/elite_overlay.gdshader; style guide §8). The colour is the trait's own.
    /// </summary>
    public string? Overlay { get; init; }
    /// <summary>
    /// A shelled boss whose petals open (the Lockdown Core; <c>docs/art/asset-list.md</c> §2): the model's nodes
    /// <c>petal_N</c> / <c>lamp_N</c> (hinged at their base, local −Z = outward tilt) and <c>core</c> are moved by the
    /// sim's shell state. Null for every other model.
    /// </summary>
    public IrisDef? Iris { get; init; }
    /// <summary>
    /// A walking mech boss (the Warden Unit): the model's nodes <c>leg_0</c>/<c>leg_1</c> (hinged at the hips),
    /// <c>arm_ram</c>/<c>arm_baton</c> (at the shoulders) and <c>body</c> move with its walk, its attack telegraphs and
    /// its jammed window. Null for every other model.
    /// </summary>
    public MechDef? Mech { get; init; }
    /// <summary>
    /// How this enemy's line attacks look while they hurt (playtest 2026-11-16 F1), chosen like <see cref="MechPose"/>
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
    /// <summary>Arenas: the dirt set (<c>presentation/dirt/*.json</c>) this arena's floor and walls get each wave (G10, docs/art/stage-dirt.md). None = a clean floor.</summary>
    public string? DirtSet { get; init; }
    /// <summary>Dirt sets (<c>presentation/dirt/*.json</c>): what kinds of grime there are and how much. See <see cref="Evolve.Client.DirtDef"/>.</summary>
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

/// <summary>
/// The close-camera version of a model: same frame, scale, skeleton and clips as the game model, so only the surface
/// changes. <c>Accents</c> replaces the game model's glow points (null = keep them).
/// </summary>
public sealed record HeroDef
{
    public string Model { get; init; } = "";
    public float Outline { get; init; } = 0.013f;
    public float[][]? Accents { get; init; }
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
    /// <summary>Beam, strike and arc streaks: "bar" (flat line), "beam" (hot core in a glow sheath), "bolt" (jagged arc). Cones always draw as a wedge.</summary>
    public string Streak { get; init; } = "bar";
    public float StreakWidth { get; init; } = 1f;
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
/// Iris motion (asset-list §2): petals splay to <c>Open</c> degrees over <c>OpenFrames</c> when the shell opens, creep
/// back to <c>Warn</c> over the last second of the window (the shell is the timer), slam shut in <c>SealFrames</c>;
/// from boss phase 2 one petal hangs <c>Skew</c> degrees off (damage). Frames at 60 fps.
/// </summary>
public sealed record IrisDef
{
    public float Open { get; init; } = 50f;
    public float Warn { get; init; } = 35f;
    public float OpenFrames { get; init; } = 12f;
    public float SealFrames { get; init; } = 6f;
    public float Skew { get; init; } = 8f;
}

/// <summary>
/// Mech motion (M6 B3, the Warden Unit; values in degrees, metres of the model, seconds): legs swing ±<c>Stride</c> over a
/// <c>StepLength</c> of ground with a body <c>Bob</c>. <c>Poses</c> are rules, first match wins, from a telegraph this
/// enemy shows (shape "Line", "Arc", "Circle" or "Fan", optional width range) to a pose: "ram" (the ram arm pulls back
/// <c>RamPull</c> during the wind-up and drives <c>RamThrust</c> forward on impact), "baton" (the baton arm rises
/// <c>BatonRaise</c> to charge), "beam" (the body turns to face the telegraph, baton level: the sweep beam) or
/// "overhead" (the baton goes up <c>OverheadRaise</c>, then slams down). While its jammed window is open
/// (the sim's vulnerability timer) it leans <c>JamLean</c> forward with the ram out and shudders.
/// </summary>
public sealed record MechDef
{
    public float Stride { get; init; } = 22f;
    public float StepLength { get; init; } = 1.6f;
    public float Bob { get; init; } = 0.06f;
    public float RamPull { get; init; } = 0.45f;
    public float RamThrust { get; init; } = 0.6f;
    public float BatonRaise { get; init; } = 30f;
    public float OverheadRaise { get; init; } = 95f;
    public float JamLean { get; init; } = 14f;
    /// <summary>Extra turn (degrees) in the "beam" pose so the baton tip, not the body's centre, lines up with the beam.</summary>
    public float BeamYaw { get; init; }
    public List<MechPose> Poses { get; init; } = [];
}

/// <summary>One <see cref="MechDef.Poses"/> rule: a telegraph of <c>Shape</c> whose width is within [MinWidth, MaxWidth].</summary>
public sealed record AttackLookDef
{
    public string Shape { get; init; } = "Line";
    public float MinWidth { get; init; }
    public float MaxWidth { get; init; } = float.MaxValue;
    public string Look { get; init; } = "bar";
}

public sealed record MechPose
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

/// <summary>
/// Presentation data by content ID (ADR-0003 §8). A missing entry, a missing file or a file that doesn't hold a mesh
/// falls back to the greybox visual with one logged warning, never an error, so new content always shows up.
/// </summary>
public sealed class Presentation
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly Dictionary<string, PresentationEntry> _entries = [];
    private readonly Dictionary<string, Mesh?> _meshes = [];

    /// <summary>Warnings logged so far (the self-test reads them).</summary>
    public List<string> Warnings { get; } = [];

    /// <summary>Read every <c>presentation/*/*.json</c> under each pack in the content folder.</summary>
    /// <param name="hero">Close cameras: entries with a <see cref="PresentationEntry.Hero"/> model use it, with a thinner
    /// outline, a soft rim light and received shadows.</param>
    public static Presentation Load(string contentRoot, bool hero = false)
    {
        var p = new Presentation { _hero = hero };
        if (!Directory.Exists(contentRoot)) return p;
        foreach (string pack in Directory.GetDirectories(contentRoot))
        {
            string dir = Path.Combine(pack, "presentation");
            if (!Directory.Exists(dir)) continue;
            foreach (string kind in Directory.GetDirectories(dir))
                foreach (string file in Directory.GetFiles(kind, "*.json"))
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<PresentationEntry>(File.ReadAllText(file), Json) is PresentationEntry e) p.Add(e); // later packs win
                    }
                    catch (JsonException ex) { p.Warn($"presentation file {file} is not valid JSON ({ex.Message}); using greybox"); }
                }
        }
        return p;
    }

    private bool _hero;

    public void Add(PresentationEntry entry) => _entries[entry.Id] = !_hero ? entry
        : entry.Hero is { } h && ResourceLoader.Exists(h.Model) ? entry with { Model = h.Model, SmoothNormals = true, Outline = h.Outline, Accents = h.Accents ?? entry.Accents }
        : entry with { Hero = null, Outline = entry.Outline * 0.4f };

    public PresentationEntry? Entry(string id) => _entries.GetValueOrDefault(id);

    /// <summary>Every entry, by ID order.</summary>
    public IEnumerable<PresentationEntry> Entries => _entries.Values.OrderBy(e => e.Id, System.StringComparer.Ordinal);

    /// <summary>The model mesh for a content ID, or null (greybox). Loaded once.</summary>
    public Mesh? MeshFor(string id)
    {
        if (_meshes.TryGetValue(id, out Mesh? cached)) return cached;
        Mesh? mesh = null;
        if (_entries.TryGetValue(id, out PresentationEntry? e) && e.Model != null)
        {
            if (!ResourceLoader.Exists(e.Model)) Warn($"{id}: model '{e.Model}' is missing; using greybox");
            else
            {
                Resource? res = GD.Load<Resource>(e.Model);
                mesh = res switch
                {
                    Mesh m => m,
                    PackedScene scene => FirstMesh(scene),
                    _ => null,
                };
                if (mesh == null) Warn($"{id}: '{e.Model}' holds no mesh; using greybox");
                else mesh = Styled(mesh, e);
            }
        }
        _meshes[id] = mesh;
        return mesh;
    }

    private static Shader? _outlineShader, _lensOutline;

    /// <summary>
    /// The toon look on a copy of the model: its materials get toon diffuse and specular, no metal, and an inverted-hull
    /// outline as the next pass. The generated colours stay; only the shading changes.
    /// </summary>
    private Mesh Styled(Mesh source, PresentationEntry e)
    {
        if (!e.Toon && e.Outline <= 0f) return source;
        if (source.Duplicate() is not ArrayMesh mesh) return source;
        mesh = MergeFlat(mesh);
        ShaderMaterial? outline = null;
        if (e.Outline > 0f)
        {
            _outlineShader ??= GD.Load<Shader>("res://shaders/outline.gdshader");
            outline = new ShaderMaterial { Shader = _hero ? _lensOutline ??= GD.Load<Shader>("res://shaders/outline_lens.gdshader") : _outlineShader };
            outline.SetShaderParameter("width", e.Outline);
        }
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            Material? m = mesh.SurfaceGetMaterial(i)?.Duplicate() as Material;
            if (m is BaseMaterial3D b && e.Toon)
            {
                // sculpt.py and hero.py store colour per vertex (no texture); the importer doesn't switch it on.
                if (b.AlbedoTexture == null && (mesh.SurfaceGetFormat(i) & Mesh.ArrayFormat.FormatColor) != 0) b.VertexColorUseAsAlbedo = true;
                b.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon;
                b.SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon;
                b.Metallic = 0f;
                b.Roughness = 1f;
                // Cast a ground shadow but don't receive shadows: on a lumpy generated surface the sun's shadow map
                // self-shadows into black zebra blotches (M6 B0 r5, user: "still glitchy"). Toon bands carry the form.
                b.DisableReceiveShadows = e.Hero == null || !_hero; // hero surfaces are smooth, so shadows land cleanly
                if (_hero)
                {
                    b.RimEnabled = true;
                    b.Rim = 0.12f;
                    b.RimTint = 0.7f;
                }
            }
            m ??= new StandardMaterial3D();
            if (outline != null) m.NextPass = outline;
            mesh.SurfaceSetMaterial(i, m);
        }
        return mesh;
    }

    /// <summary>
    /// Flat-colour models (kit.py primitives: one untextured material per palette swatch) as one vertex-coloured surface,
    /// plus one per emissive colour (hostile eyes): fewer draw calls per enemy (M6 B5 iGPU bench: the primitive Crawler's
    /// 4 surfaces doubled main-thread time with ~270 on screen). Textured or single-surface models are left as they are.
    /// </summary>
    private static ArrayMesh MergeFlat(ArrayMesh mesh)
    {
        int n = mesh.GetSurfaceCount();
        if (n < 2 || mesh.GetBlendShapeCount() > 0) return mesh;
        if ((mesh.SurfaceGetFormat(0) & Mesh.ArrayFormat.FormatColor) != 0) return mesh; // already coloured per vertex (hero.py, sculpt.py)
        for (int i = 0; i < n; i++)
            if (mesh.SurfaceGetMaterial(i) is not BaseMaterial3D m || m.AlbedoTexture != null || mesh.SurfaceGetPrimitiveType(i) != Mesh.PrimitiveType.Triangles) return mesh;
        var groups = new List<(string Key, SurfaceTool St, BaseMaterial3D Mat)>();
        for (int i = 0; i < n; i++)
        {
            var mat = (BaseMaterial3D)mesh.SurfaceGetMaterial(i);
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(i);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var cols = new Color[verts.Length];
            System.Array.Fill(cols, mat.AlbedoColor);
            arrays[(int)Mesh.ArrayType.Color] = cols;
            var tmp = new ArrayMesh();
            tmp.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            string key = mat.EmissionEnabled ? "e" + mat.Emission.ToHtml() + mat.EmissionEnergyMultiplier : "flat";
            int g = groups.FindIndex(x => x.Key == key);
            if (g < 0) { groups.Add((key, new SurfaceTool(), mat)); g = groups.Count - 1; }
            groups[g].St.AppendFrom(tmp, 0, Transform3D.Identity);
        }
        var merged = new ArrayMesh();
        foreach ((_, SurfaceTool st, BaseMaterial3D first) in groups)
        {
            st.Commit(merged);
            var mat = (BaseMaterial3D)first.Duplicate();
            mat.AlbedoColor = Colors.White;
            mat.VertexColorUseAsAlbedo = true;
            mat.VertexColorIsSrgb = true;
            merged.SurfaceSetMaterial(merged.GetSurfaceCount() - 1, mat);
        }
        return merged;
    }

    private readonly Dictionary<string, PackedScene?> _rigs = [];

    /// <summary>
    /// The model scene when it is rigged (a Skeleton3D with an AnimationPlayer: Q-120 (b), the shared biped and clip set
    /// from <c>tools/assetgen/blender/rig.py</c>), else null. Loaded once.
    /// </summary>
    public PackedScene? RigFor(string id)
    {
        if (_rigs.TryGetValue(id, out PackedScene? cached)) return cached;
        PackedScene? rig = null;
        if (MeshFor(id) != null && _entries[id].Model is string path && GD.Load<Resource>(path) is PackedScene scene)
        {
            Node probe = scene.Instantiate();
            if (probe.FindChildren("*", "Skeleton3D", true, false).Count > 0 && probe.FindChildren("*", "AnimationPlayer", true, false).Count > 0)
                rig = scene;
            probe.Free();
        }
        _rigs[id] = rig;
        return rig;
    }

    private readonly Dictionary<string, PackedScene?> _parts = [];

    /// <summary>The model scene for an entry whose parts move (<see cref="PresentationEntry.Iris"/>, <see cref="PresentationEntry.Mech"/>), else null.</summary>
    public PackedScene? PartsFor(string id)
    {
        if (_parts.TryGetValue(id, out PackedScene? cached)) return cached;
        PackedScene? parts = null;
        if (MeshFor(id) != null && _entries[id] is { Model: string path } pe && (pe.Iris != null || pe.Mech != null) && GD.Load<Resource>(path) is PackedScene scene)
            parts = scene;
        _parts[id] = parts;
        return parts;
    }

    /// <summary>The toon look and outline (as <see cref="MeshFor"/> gives them) on one part of a multi-part model.</summary>
    public Mesh StyledPart(Mesh part, string id) => _entries.TryGetValue(id, out PresentationEntry? e) ? Styled(part, e) : part;

    private readonly Dictionary<(string Path, string Style), Mesh?> _pathMeshes = [];

    /// <summary>A model by path (kit pieces, damage stages), styled like the entry <paramref name="styleId"/>. Loaded once.</summary>
    public Mesh? MeshAt(string path, string styleId)
    {
        if (_pathMeshes.TryGetValue((path, styleId), out Mesh? cached)) return cached;
        Mesh? mesh = null;
        if (!ResourceLoader.Exists(path)) Warn($"{styleId}: model '{path}' is missing");
        else
        {
            mesh = GD.Load<Resource>(path) switch { Mesh m => m, PackedScene scene => FirstMesh(scene), _ => null };
            if (mesh != null && _entries.TryGetValue(styleId, out PresentationEntry? e)) mesh = Styled(mesh, e);
        }
        _pathMeshes[(path, styleId)] = mesh;
        return mesh;
    }

    /// <summary>The model for an enemy at this HP fraction: its last damage stage passed, else its own model.</summary>
    public Mesh? StagedMesh(string id, float hpFraction)
    {
        Mesh? mesh = MeshFor(id);
        if (_entries.TryGetValue(id, out PresentationEntry? e) && e.Stages != null)
            foreach (StageDef st in e.Stages)
                if (hpFraction < st.Below && MeshAt(st.Model, id) is Mesh staged) mesh = staged;
        return mesh;
    }

    private static Mesh? FirstMesh(PackedScene scene)
    {
        Node root = scene.Instantiate();
        try { return Find(root); }
        finally { root.Free(); }

        static Mesh? Find(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
            foreach (Node c in n.GetChildren())
                if (Find(c) is Mesh m) return m;
            return null;
        }
    }

    private void Warn(string message)
    {
        Warnings.Add(message);
        GD.Print("WARNING: " + message);
    }
}
