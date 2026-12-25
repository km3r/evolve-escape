using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// N1 Issue 13: the content gallery (<c>--gallery weapons|enemies|bosses|characters|implants</c>): every ID of the kind on a
/// grid, each as its model (the presentation entry's scene or mesh, with its yaw, scale and y offset) or a grey box when it
/// has none (greybox on purpose, or a missing file), with its name under it; 24 to a page. LB/RB (Q/E, ←/→) page, B / Esc
/// goes back to the menu. Drawn in its own SubViewport world, so nothing of the stage shows; <c>--screenshot</c> sees it.
/// Every page is also printed (ID, model or greybox) so agents can read it without the picture.
/// </summary>
public sealed class ContentGallery
{
    private readonly Node _host;
    private readonly ContentSet _content;
    private readonly Presentation _presentation;
    private readonly string _kind;
    private readonly List<string> _ids;
    private CanvasLayer? _layer;
    private SubViewport? _vp;
    private Node3D? _grid;
    private Camera3D? _camera;
    private Label? _header;
    private int _page;
    private bool _prevLeft, _prevRight, _prevBack;

    public bool Visible => _layer != null;
    public bool BackPressed { get; private set; }
    public int Page => _page;
    public int Pages => GalleryKinds.PageCount(_ids.Count);
    public IReadOnlyList<string> Ids => _ids;

    public ContentGallery(Node host, ContentSet content, Presentation presentation, string kind)
    {
        _host = host;
        _content = content;
        _presentation = presentation;
        _kind = GalleryKinds.Normalize(kind) ?? kind;
        _ids = GalleryKinds.Ids(content, PresentationBook.Load(ContentPaths.ContentRoot()), _kind);
    }

    public void Open(int page = 0)
    {
        Close();
        _layer = new CanvasLayer { Layer = 20 };
        _host.AddChild(_layer);
        var container = new SubViewportContainer { Stretch = true };
        container.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(container);
        _vp = new SubViewport { OwnWorld3D = true, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        container.AddChild(_vp);
        _vp.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.13f, 0.14f, 0.16f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.8f, 0.85f, 0.9f),
                AmbientLightEnergy = 0.6f,
            },
        });
        var sun = new DirectionalLight3D { LightEnergy = 1.1f };
        _vp.AddChild(sun);
        sun.RotationDegrees = new Vector3(-55f, -35f, 0f);
        _camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, KeepAspect = Camera3D.KeepAspectEnum.Height, Current = true };
        _vp.AddChild(_camera);
        _header = new Label { Position = new Vector2(24, 12) };
        _header.AddThemeFontSizeOverride("font_size", 22);
        _header.AddThemeColorOverride("font_color", new Color(0.9f, 0.92f, 0.95f));
        _layer.AddChild(_header);
        ShowPage(page);
    }

    public void Close()
    {
        _layer?.QueueFree();
        _layer = null;
        _vp = null;
        _grid = null;
    }

    /// <summary>Lay out one page: a model or grey box per ID, its name under it, the camera framing the grid.</summary>
    public void ShowPage(int page)
    {
        if (_vp == null || _camera == null) return;
        _page = Math.Clamp(page, 0, Pages - 1);
        _grid?.QueueFree();
        _grid = new Node3D();
        _vp.AddChild(_grid);
        List<string> ids = GalleryKinds.Page(_ids, _page);
        var cells = new List<(Node3D Pivot, string Id, bool Model)>();
        float extent = 0.5f;
        foreach (string id in ids)
        {
            var pivot = new Node3D();
            _grid.AddChild(pivot);
            bool model = AddModel(pivot, id);
            if (!model) AddGreybox(pivot, id);
            Aabb box = Bounds(pivot);
            extent = MathF.Max(extent, MathF.Max(box.Size.X, MathF.Max(box.Size.Z, box.Size.Y * 0.8f)));
            cells.Add((pivot, id, model));
        }
        // One cell size per page (the largest model), so models keep their relative size within the kind.
        float cell = extent * 1.5f;
        int cols = Math.Min(GalleryKinds.Columns, Math.Max(1, cells.Count)), rows = Math.Max(1, (cells.Count + cols - 1) / cols);
        const float pitch = 50f;
        float sin = MathF.Sin(Mathf.DegToRad(pitch)), cos = MathF.Cos(Mathf.DegToRad(pitch));
        Vector2I size = _vp.Size.X > 0 ? _vp.Size : new Vector2I(1280, 800);
        float aspect = size.X / (float)Math.Max(1, size.Y);
        float camSize = MathF.Max(rows * cell * sin + extent * cos + cell * 0.6f, cols * cell / aspect) * 1.08f;
        float pxPerM = size.Y / camSize;
        for (int i = 0; i < cells.Count; i++)
        {
            (Node3D pivot, string id, bool model) = cells[i];
            float x = (i % cols - (cols - 1) / 2f) * cell, z = (i / cols - (rows - 1) / 2f) * cell;
            pivot.Position += new Vector3(x, 0f, z);
            const int font = 48;
            var label = new Label3D
            {
                Text = id[(id.IndexOf('/') + 1)..] + (model ? "" : "\n(greybox)"),
                FontSize = font,
                OutlineSize = 10,
                PixelSize = 17f / font / pxPerM, // ~17 px tall on screen
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Modulate = model ? new Color(0.9f, 0.92f, 0.95f) : new Color(0.95f, 0.8f, 0.45f),
                Position = new Vector3(x, 0.05f, z + cell * 0.42f),
                NoDepthTest = true,
            };
            _grid.AddChild(label);
            // A floor tile per cell, so small models have a frame of reference.
            _grid.AddChild(new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(cell * 0.92f, cell * 0.92f) },
                Position = new Vector3(x, -0.01f, z),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.21f, 0.24f), Roughness = 1f },
            });
        }
        _camera.Size = camSize;
        _camera.RotationDegrees = new Vector3(-pitch, 0f, 0f);
        _camera.Position = new Vector3(0f, 40f * sin, 40f * cos);
        _header!.Text = $"gallery {_kind}  ·  page {_page + 1}/{Pages}  ·  {_ids.Count} IDs ({_ids.Count(i => !HasModel(i))} greybox)  ·  LB/RB page  ·  B back";
        GD.Print($"gallery {_kind} page {_page + 1}/{Pages}: {string.Join(", ", cells.Select(c => c.Id + (c.Model ? "" : " (greybox)")))}");
    }

    /// <summary>Per frame: LB/RB (Q/E, ←/→) change page, B / Esc / Backspace asks to go back.</summary>
    public void Update(bool keyboardSuppressed)
    {
        bool left = false, right = false, back = false;
        if (!keyboardSuppressed)
        {
            left = Input.IsPhysicalKeyPressed(Key.Q) || Input.IsPhysicalKeyPressed(Key.Left);
            right = Input.IsPhysicalKeyPressed(Key.E) || Input.IsPhysicalKeyPressed(Key.Right);
            back = Input.IsPhysicalKeyPressed(Key.Escape) || Input.IsPhysicalKeyPressed(Key.Backspace);
        }
        foreach (int pad in Input.GetConnectedJoypads())
        {
            left |= Input.IsJoyButtonPressed(pad, JoyButton.LeftShoulder);
            right |= Input.IsJoyButtonPressed(pad, JoyButton.RightShoulder);
            back |= Input.IsJoyButtonPressed(pad, JoyButton.B);
        }
        if (left && !_prevLeft && _page > 0) ShowPage(_page - 1);
        if (right && !_prevRight && _page < Pages - 1) ShowPage(_page + 1);
        BackPressed = back && !_prevBack;
        (_prevLeft, _prevRight, _prevBack) = (left, right, back);
    }

    private bool HasModel(string id) => _presentation.Entry(id)?.Model is string m && ResourceLoader.Exists(m);

    /// <summary>The entry's model under the pivot (a scene keeps all its parts; a mesh resource gets a MeshInstance3D).</summary>
    private bool AddModel(Node3D pivot, string id)
    {
        if (_presentation.Entry(id) is not PresentationEntry e || e.Model == null || !ResourceLoader.Exists(e.Model)) return false;
        Node3D? node = GD.Load<Resource>(e.Model) switch
        {
            PackedScene scene => scene.Instantiate() as Node3D,
            Mesh mesh => new MeshInstance3D { Mesh = mesh },
            _ => null,
        };
        if (node == null) return false;
        node.Transform = new Transform3D(e.Fix(), new Vector3(0f, e.YOffset, 0f));
        pivot.AddChild(node);
        foreach (Node n in node.FindChildren("*", "AnimationPlayer", true, false)) // rigged models: their idle pose, not the bind pose
            if (n is AnimationPlayer ap && ap.HasAnimation("idle")) ap.Play("idle");
        return true;
    }

    /// <summary>A grey box sized like the thing it stands in for (enemies by their sim radius).</summary>
    private void AddGreybox(Node3D pivot, string id)
    {
        Vector3 size = id[..id.IndexOf('/')] switch
        {
            "weapon" => new Vector3(0.16f, 0.12f, 0.5f),
            "character" => new Vector3(0.7f, 1.7f, 0.5f),
            "implant" => new Vector3(0.3f, 0.3f, 0.3f),
            "enemy" when _content.HasEnemy(id) => new Vector3(2f, 1.2f, 2f) * _content.Enemy(id).Stats.Radius,
            _ => Vector3.One,
        };
        pivot.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            Position = new Vector3(0f, size.Y / 2f, 0f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.57f, 0.6f) },
        });
    }

    private static Aabb Bounds(Node3D root)
    {
        Aabb? total = null;
        void Walk(Node n, Transform3D parent)
        {
            Transform3D t = n is Node3D n3 ? parent * n3.Transform : parent;
            if (n is VisualInstance3D vi && n is not Label3D)
            {
                Aabb b = t * vi.GetAabb();
                total = total is Aabb a ? a.Merge(b) : b;
            }
            foreach (Node c in n.GetChildren()) Walk(c, t);
        }
        Walk(root, Transform3D.Identity);
        return total ?? new Aabb(Vector3.Zero, Vector3.One);
    }
}
