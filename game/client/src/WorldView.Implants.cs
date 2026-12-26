using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Implant kit pieces on rigged characters (style guide §11; M6 B1b): one piece per strain per body slot, the
/// presentation entry <c>implant/&lt;strain&gt;-&lt;slot&gt;</c> (e.g. <c>implant/myo-head</c>). Body slots come from the
/// registry and each piece's <c>mount</c> says where it sits (rule 9: a new slot or strain is data). A piece rides on its
/// bone, sized from that character's own skeleton and mesh, so one piece fits all characters. Presentation only: it
/// reads <see cref="World.ImplantIn"/>, never writes the world.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Dev flag <c>--implant-kit &lt;strain&gt;</c>: every player wears that strain's whole kit (art review shots).</summary>
    public string? ImplantKitOverride { get; set; }

    private readonly Dictionary<(int Player, string Slot), (string? Kit, List<Node3D> Nodes)> _kitMounted = [];

    /// <summary>Mounts or removes kit pieces when a player's implants (or the override) change.</summary>
    private void UpdateImplants(World w, int p)
    {
        if (_playerRig[p] is not Node3D rig) return;
        _bodySlots ??= Ui.Ui.BodySlots.ToArray(); // the property builds a new list per call; the registry is fixed for the run
        foreach (string slot in _bodySlots)
        {
            string? kit;
            if (ImplantKitOverride != null) kit = KitFor($"override:{ImplantKitOverride}", slot, ImplantKitOverride);
            else kit = w.ImplantIn(p, slot) is string id ? KitFor(id, slot, null) : null;
            _kitMounted.TryGetValue((p, slot), out var cur);
            if (cur.Kit == kit && AllValid(cur.Nodes, kit)) continue;
            if (cur.Nodes != null)
                foreach (Node3D n in cur.Nodes)
                    if (GodotObject.IsInstanceValid(n)) n.QueueFree();
            _kitMounted[(p, slot)] = (kit, kit == null ? [] : ImplantMount.Mount(Presentation, rig, _playerModel[p], _playerModelEntry[p], kit));
        }
    }

    // The kit id per (implant, slot): built once, so the per-frame check allocates nothing (M6 perf: it was ~9 KiB a frame at 4P).
    private readonly Dictionary<(string Implant, string Slot), string?> _kitIds = [];
    private string[]? _bodySlots;

    private string? KitFor(string implant, string slot, string? strainOverride)
    {
        if (_kitIds.TryGetValue((implant, slot), out string? cached)) return cached;
        string slotName = slot[(slot.IndexOf(':') + 1)..];
        string strain = strainOverride ?? _content.Mutation(implant).Strain;
        string kit = $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slotName}";
        if (Presentation.MeshFor(kit) == null || Presentation.Entry(kit)?.Mount == null) return _kitIds[(implant, slot)] = null; // no model yet
        return _kitIds[(implant, slot)] = kit;
    }

    private static bool AllValid(List<Node3D>? nodes, string? kit)
    {
        if (nodes == null) return kit == null;
        for (int i = 0; i < nodes.Count; i++) if (!GodotObject.IsInstanceValid(nodes[i])) return false;
        return true;
    }

    // Bone lookups per skeleton and name, cached: the per-frame arm pose asked for the same four bones every frame.
    private static readonly Dictionary<(ulong, string), int> _boneIndex = [];

    internal static int Bone(Skeleton3D skel, string name)
    {
        var key = (skel.GetInstanceId(), name);
        if (_boneIndex.TryGetValue(key, out int hit)) return hit;
        int b = skel.FindBone(name);
        return _boneIndex[key] = b >= 0 ? b : skel.FindBone(name.Replace('.', '_'));
    }
}
