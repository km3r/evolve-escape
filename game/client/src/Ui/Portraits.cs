using System.Collections.Generic;
using System.Linq;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// Live 3D character portraits for menus (Q-123 (a), decided 2026-11-15): each character's in-game model, rigged and
/// toon-styled, playing its idle clip on a slow turntable in its own transparent offscreen viewport. Select's roster
/// tiles and player columns and the Lab's subject cards draw the texture; locked characters draw it black (a
/// silhouette). One viewport per character, shared by every place that shows it. The codex shows its enemies and bosses
/// the same way. Presentation only.
/// </summary>
public static class Portraits
{
    private const int Px = 256;
    private static Node? _host;
    private static Presentation? _pres;
    private static readonly Dictionary<string, (SubViewport Vp, Node3D Turn)?> _cache = [];

    /// <summary>Called once by Main after the world view (and its presentation data) exists.</summary>
    public static void Init(Node host, Presentation presentation)
    {
        _host = host;
        _pres = presentation;
    }

    /// <summary>The live portrait of a character, or null (no model: the caller draws its stand-in).</summary>
    public static Texture2D? Get(string characterId)
    {
        if (_host == null || _pres == null) return null;
        if (!_cache.TryGetValue(characterId, out var entry))
            _cache[characterId] = entry = Build(characterId);
        if (entry is not { } e) return null;
        e.Turn.Rotation = new Vector3(0f, Mathf.Sin((float)Time.GetTicksMsec() / 1000f * 0.6f) * 0.6f, 0f); // slow sway, never the back
        e.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; // drawn only on frames that show it
        return e.Vp.GetTexture();
    }

    /// <summary>
    /// A model's picture as a still (the codex's tiles: a page shows a dozen): rendered once when it's made, and again only
    /// on frames that also ask for the live one. Null: no model.
    /// </summary>
    public static Texture2D? Still(string id) => _cache.TryGetValue(id, out var had) ? had?.Vp.GetTexture() : Get(id);

    /// <summary>Frees the pictures of <paramref name="ids"/> (the codex closed: its enemies are drawn nowhere else).</summary>
    public static void Release(IEnumerable<string> ids)
    {
        foreach (string id in ids)
            if (_cache.Remove(id, out var had) && had is { } e && GodotObject.IsInstanceValid(e.Vp)) e.Vp.QueueFree();
    }

    private static (SubViewport, Node3D)? Build(string id)
    {
        Mesh? mesh = _pres!.MeshFor(id);
        PresentationEntry? pe = _pres.Entry(id);
        if (mesh == null || pe == null) return null;
        var vp = new SubViewport
        {
            Size = new Vector2I(Px, Px), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Msaa3D = Viewport.Msaa.Msaa4X,
        };
        _host!.AddChild(vp);
        var turn = new Node3D();
        vp.AddChild(turn);
        var model = new Node3D { Transform = new Transform3D(pe.Fix(), new Vector3(0f, pe.YOffset, 0f)) };
        turn.AddChild(model);
        if (_pres.RigFor(id) is PackedScene rig)
        {
            var node = (Node3D)rig.Instantiate();
            model.AddChild(node);
            if (node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault() is MeshInstance3D mi) mi.Mesh = mesh;
            if (node.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>().FirstOrDefault() is AnimationPlayer anim)
            {
                string? idle = anim.GetAnimationList().Select(n => n.ToString()).FirstOrDefault(n => n == "idle" || n.EndsWith("|idle") || n.EndsWith("/idle"));
                if (idle != null)
                {
                    anim.GetAnimation(idle).LoopMode = Animation.LoopModeEnum.Linear;
                    anim.Play(idle);
                }
            }
        }
        else if (_pres.PartsFor(id) is PackedScene parts) // a boss made of parts: all of them, in their rest pose
        {
            Node node = parts.Instantiate();
            model.AddChild(node);
            foreach (MeshInstance3D part in node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                if (part.Mesh != null) part.Mesh = _pres.StyledPart(part.Mesh, id);
        }
        else model.AddChild(new MeshInstance3D { Mesh = mesh });

        // Frame the model: from slightly above the front (a menu view, not the 60-degree game camera).
        Aabb box = mesh.GetAabb();
        float h = box.Size.Y * pe.Scale, w = Mathf.Max(box.Size.X, box.Size.Z) * pe.Scale;
        float size = Mathf.Max(h, w) * 1.12f, mid = h * 0.5f;
        if (_pres.RigFor(id) == null)
        {
            // Enemies come in every shape (a hovering drone, a mech in parts): fit what is really there, from this camera's tilt.
            Aabb all = default;
            foreach (MeshInstance3D part in model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                if (part.Mesh == null) continue;
                Transform3D at = part.Transform;
                for (Node? up = part.GetParent(); up is Node3D n && n != turn; up = up.GetParent()) at = n.Transform * at;
                Aabb b = at * part.Mesh.GetAabb();
                all = all.Size == Vector3.Zero ? b : all.Merge(b);
            }
            float deep = new Vector2(all.Size.X, all.Size.Z).Length(), tilt = Mathf.DegToRad(18f);
            size = Mathf.Max(all.Size.Y * Mathf.Cos(tilt) + deep * 0.8f * Mathf.Sin(tilt), deep * 0.9f) + 2f * pe.Outline;
            mid = all.GetCenter().Y;
        }
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = size, KeepAspect = Camera3D.KeepAspectEnum.Height };
        vp.AddChild(cam);
        cam.Position = new Vector3(0f, mid + 6f * Mathf.Sin(Mathf.DegToRad(18f)), 6f * Mathf.Cos(Mathf.DegToRad(18f)));
        cam.LookAt(new Vector3(0f, mid, 0f), Vector3.Up);
        var sun = new DirectionalLight3D { LightEnergy = 1.1f };
        vp.AddChild(sun);
        sun.Rotation = new Vector3(Mathf.DegToRad(-45f), Mathf.DegToRad(30f), 0f);
        vp.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Theme.C(UiTokens.PortraitAmbient), AmbientLightEnergy = 0.55f,
            },
        });
        return (vp, turn);
    }
}
