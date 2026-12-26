using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>The mix's buses, each with its own volume slider (Q-146). Made in code, so no layout file can go missing.</summary>
public static class AudioBuses
{
    public const string Music = "Music", Effects = "Effects", Interface = "Interface";

    public static void Ensure()
    {
        foreach (string name in new[] { Music, Effects, Interface })
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, name); // a new bus sends to Master
        }
    }

    /// <summary>A slider's 0–1 on its bus; 0 is silence.</summary>
    public static void SetVolume(string bus, float share)
    {
        Ensure();
        int i = AudioServer.GetBusIndex(bus);
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Math.Max(share, 0.0001f)));
        AudioServer.SetBusMute(i, share <= 0f);
    }
}

/// <summary>
/// Music (Q-171; docs/audio/direction.md), presentation only: reads where the run is (biome, wave / boss / break / results)
/// and plays that biome's track from <c>presentation/music.json</c>. <see cref="MusicMixer"/> decides the levels. A track's
/// stems play through one synchronized stream, so they can't drift apart, and each loops on its own last sample.
/// </summary>
public sealed class Music
{
    private readonly Node _root;
    private readonly MusicDef _def;
    private readonly MusicMixer _mixer;
    private sealed record Player(AudioStreamPlayer? Node, AudioStreamSynchronized? Stream, int[] Slot);
    private readonly Dictionary<string, Player> _players = [];
    private string _said = "";

    public Music(Node root)
    {
        _root = root;
        AudioBuses.Ensure();
        _def = MusicDef.Load(ContentPaths.ContentRoot(), out List<ValidationIssue> issues);
        foreach (ValidationIssue i in issues) GD.PushWarning(i.ToString());
        _mixer = new MusicMixer(_def);
    }

    /// <summary>Where a world is, for the music: its biome and state, or nulls for a scene outside every biome.</summary>
    public static (string? Biome, string? State) Where(World w)
    {
        if (w.Run is RunView r)
            return (r.BiomeId, r.Phase switch
            {
                RunPhase.Break => MusicStates.Break,
                RunPhase.Won or RunPhase.Lost => MusicStates.Results,
                _ => w.Content.SlotRole(r.Role)?.Boss == true ? MusicStates.Boss : MusicStates.Wave,
            });
        // A single wave (--wave, playtest scenarios): the biome that plays it.
        string? wave = w.Wave?.Id;
        if (wave == null) return default;
        foreach (BiomeDef b in w.Content.BiomeList)
            foreach (BiomeSlotDef s in b.Slots)
                if (s.Wave == wave || s.Fallback?.Wave == wave || Array.Exists(s.Branches, x => x.Wave == wave))
                    return (b.Id, w.Content.SlotRole(s.Role)?.Boss == true ? MusicStates.Boss : MusicStates.Wave);
        return default;
    }

    /// <summary>Every frame, on real time. <paramref name="duck"/>: a sound that must be heard is playing.</summary>
    public void Frame(string? biome, string? state, bool paused, bool duck, double delta)
    {
        _mixer.Update(biome, state, paused, duck, delta);
        string says = _mixer.Current is string now ? $"{now} ({state})" : "";
        if (says != _said) GD.Print(says.Length > 0 ? $"music: {says}" : "music: off");
        _said = says;
        foreach (MusicMixer.Voice v in _mixer.Voices)
        {
            if (!_players.TryGetValue(v.Key, out Player? p)) _players[v.Key] = p = Start(v.Track);
            if (p.Node == null) continue;
            p.Node.VolumeLinear = v.Gain;
            for (int i = 0; i < p.Slot.Length; i++)
                if (p.Slot[i] >= 0) p.Stream!.SetSyncStreamVolume(p.Slot[i], Mathf.LinearToDb(Math.Max(v.Stems[i], 0.0001f)));
        }
        if (_players.Count == _mixer.Voices.Count) return;
        foreach (string gone in _players.Keys.Where(k => !_mixer.Voices.Any(v => v.Key == k)).ToArray())
        {
            _players[gone].Node?.QueueFree();
            _players.Remove(gone);
        }
    }

    private Player Start(MusicTrackDef track)
    {
        AudioStreamSynchronized? stream = Build(track, out int[] slot);
        if (stream == null) return new Player(null, null, slot); // nothing to play: silent, on purpose
        var node = new AudioStreamPlayer { Stream = stream, Bus = AudioBuses.Music, VolumeLinear = 0f, ProcessMode = Node.ProcessModeEnum.Always };
        _root.AddChild(node);
        node.Play();
        return new Player(node, stream, slot);
    }

    /// <summary>A track's stems as one looping stream (null when none of its files is there). <paramref name="slot"/>: each stem's place in it, −1 = missing.</summary>
    private static AudioStreamSynchronized? Build(MusicTrackDef track, out int[] slot)
    {
        slot = new int[track.Stems.Length];
        var found = new List<AudioStream>();
        for (int i = 0; i < slot.Length; i++)
        {
            string file = track.Stems[i].File;
            slot[i] = -1;
            if (!ResourceLoader.Exists(file) || GD.Load<Resource>(file) is not AudioStream s) { GD.Print($"music: no file {file} (silent)"); continue; }
            Loop(s);
            slot[i] = found.Count;
            found.Add(s);
        }
        if (found.Count == 0) return null;
        var all = new AudioStreamSynchronized { StreamCount = found.Count };
        for (int i = 0; i < found.Count; i++) all.SetSyncStream(i, found[i]);
        return all;
    }

    /// <summary>Loop whatever the import settings say, so a new file needs no set-up.</summary>
    private static void Loop(AudioStream s)
    {
        switch (s)
        {
            case AudioStreamOggVorbis ogg: ogg.Loop = true; break;
            case AudioStreamMP3 mp3: mp3.Loop = true; break;
            case AudioStreamWav wav when wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled:
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
                break;
        }
    }

    /// <summary>
    /// The self-test: every track that has its files decodes and plays straight through its loop point (no gap: a run of
    /// silent samples; the engine's own mixing, no sound card needed). Returns (tracks played, problems).
    /// </summary>
    public (int Tracks, List<string> Problems) Check()
    {
        var problems = new List<string>();
        int played = 0;
        foreach ((string key, MusicTrackDef track) in _def.Tracks)
        {
            if (Build(track, out int[] slot) is not AudioStreamSynchronized all) continue;
            if (Array.IndexOf(slot, -1) >= 0) problems.Add($"{key}: a stem's file is missing");
            played++;
            double length = all.GetSyncStream(0).GetLength();
            for (int i = 1; i < all.StreamCount; i++)
                if (Math.Abs(all.GetSyncStream(i).GetLength() - length) > 0.001) problems.Add($"{key}: its stems differ in length");
            for (int i = 0; i < all.StreamCount; i++)
            {
                AudioStreamPlayback play = all.GetSyncStream(i).InstantiatePlayback();
                play.Start(length - 0.25);
                Vector2[] mix = play.MixAudio(1f, (int)(0.5 * AudioServer.GetMixRate()));
                if (!play.IsPlaying()) problems.Add($"{key}: stem {i} stops instead of looping");
                int quiet = 0, longest = 0;
                foreach (Vector2 f in mix) { quiet = f.LengthSquared() < 1e-12f ? quiet + 1 : 0; longest = Math.Max(longest, quiet); }
                if (longest > 32) problems.Add($"{key}: stem {i} has a gap of {longest} samples at the loop point");
                play.Stop();
            }
        }
        return (played, problems);
    }
}
