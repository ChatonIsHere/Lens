using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.XR;

namespace Lens;

// Auto quality: finds settings that hold the headset's full frame rate where you stand. It measures the game as it is,
// then adds savings one at a time, the ones you'd notice least first, until frames come in on time with room to spare.
// A saving that made no difference is put back. Each step takes 14 s, so stand still somewhere busy, after the world
// has loaded in. The result is saved; Undo puts back the settings from before.
internal static class AutoQuality
{
    private const float Settle = 4f, Measure = 10f;
    // Enough: this share of frames at full rate, and the busier of GPU and CPU within this share of a frame.
    private const float FullShare = 95f, Headroom = 0.85f;
    // A saving that takes less than this share off the busier time is put back.
    private const float Helps = 0.03f;

    private sealed class Saving
    {
        public string Name;
        public Func<bool> Applies;
        public Action Set;
    }

    private static int GameMsaa => LensConfig.Msaa >= 0 ? LensConfig.Msaa : QualitySettings.antiAliasing;

    private static bool Above(float value, float limit) => value == 0f || value > limit;

    // The ones you'd notice least first.
    private static readonly Saving[] Savings =
    {
        S("fire shadows within 20 m", () => Above(LensConfig.FireShadowDistance, 20f), () => LensConfig._fireShadowDistance.Value = 20f),
        S("no shadows from things under 0.5 m", () => LensConfig.SmallShadowSize < 0.5f, () => LensConfig._smallShadowSize.Value = 0.5f),
        S("fire shadow detail low", () => LensConfig.FireShadowResolution != "Low", () => LensConfig._fireShadowResolution.Value = "Low"),
        S("grass and props detail 0.7", () => Above(LensConfig.LodBias, 0.7f), () => LensConfig._lodBias.Value = 0.7f),
        S("trees 75%", () => LensConfig.TreeDistance > 0.75f, () => LensConfig._treeDistance.Value = 0.75f),
        S("fire shadows hard", () => LensConfig.FireShadows == "", () => LensConfig._fireShadows.Value = "Hard"),
        S("2 shadow cascades", () => LensConfig.ShadowCascades == 0 || LensConfig.ShadowCascades > 2, () => LensConfig._shadowCascades.Value = 2),
        S("bloom off", () => LensConfig.Bloom, () => LensConfig._bloom.Value = false),
        S("anti-aliasing 2x", () => GameMsaa > 2, () => LensConfig._msaa.Value = 2),
        S("sun shadows hard", () => LensConfig.SunShadows == "", () => LensConfig._sunShadows.Value = "Hard"),
        S("render scale 90%", () => Above(LensConfig.RenderScale, 0.9f), () => LensConfig._renderScale.Value = 0.9f),
        S("anti-aliasing off", () => GameMsaa > 0, () => LensConfig._msaa.Value = 0),
        S("render scale 80%", () => Above(LensConfig.RenderScale, 0.8f), () => LensConfig._renderScale.Value = 0.8f),
        S("fire shadows off", () => !LensConfig.Off(LensConfig.FireShadows), () => LensConfig._fireShadows.Value = "Off"),
        S("shadow distance 40 m", () => Above(LensConfig.ShadowDistance, 40f), () => LensConfig._shadowDistance.Value = 40f),
        S("render scale 70%", () => Above(LensConfig.RenderScale, 0.7f), () => LensConfig._renderScale.Value = 0.7f),
    };

    private static Saving S(string name, Func<bool> applies, Action set) => new() { Name = name, Applies = applies, Set = set };

    private sealed class Result
    {
        public float Gpu, Cpu, Share;
        public float Busy => Math.Max(Gpu, Cpu);
    }

    private static bool running;
    private static int next;              // the next saving to try; -1 while measuring the game as it is
    private static float stepStart, inWorld = -1f;
    private static Result best, first;
    private static Dictionary<MelonPreferences_Entry, object> start, step, undo;
    private static readonly List<string> kept = new();
    private static readonly List<float> gpu = new(), cpu = new();
    private static int frames, full;

    public static bool Running => running;
    public static bool CanUndo => undo != null && !running;
    public static string Status => running ? (next < 0 ? "measuring the game as it is" : $"trying {Savings[next].Name}") : "";

    public static void Start()
    {
        if (running) return;
        if (PlayerController.Current == null)
        {
            LensMod.Log.Msg("Auto quality: join a world first.");
            return;
        }
        if (LensConfig._benchmark.Value)
        {
            LensMod.Log.Msg("Auto quality: the benchmark is running; try again when it has finished.");
            return;
        }
        Unconfirmed.Keep();
        start = Snapshot();
        kept.Clear();
        best = first = null;
        running = true;
        next = -1;
        Begin();
        LensMod.Log.Msg("Auto quality: measuring. Stand still for a few minutes.");
    }

    public static void Stop()
    {
        if (!running) return;
        Restore(start);
        running = false;
        LensMod.Log.Msg("Auto quality: stopped; settings as they were.");
    }

    public static void Undo()
    {
        if (!CanUndo) return;
        Restore(undo);
        undo = null;
        LensConfig.Save();
        LensMod.Log.Msg("Auto quality: settings back to how they were before it ran.");
    }

    public static void Tick()
    {
        // Set in the file: starts a minute into the world, once it has mostly loaded in.
        if (PlayerController.Current == null) inWorld = -1f;
        else if (inWorld < 0f) inWorld = Time.unscaledTime;
        if (LensConfig._autoQuality.Value && inWorld >= 0f && Time.unscaledTime - inWorld >= 60f)
        {
            LensConfig._autoQuality.Value = false;
            Start();
        }
        if (!running) return;
        if (PlayerController.Current == null)
        {
            Stop();
            return;
        }
        float t = Time.unscaledTime - stepStart;
        if (t >= Settle) Sample();
        if (t < Settle + Measure) return;
        var r = new Result { Gpu = Benchmark.Median(gpu), Cpu = Benchmark.Median(cpu), Share = frames == 0 ? 0f : 100f * full / frames };
        if (next < 0)
        {
            if (frames == 0 || XRDevice.refreshRate <= 0f)
            {
                running = false;
                LensMod.Log.Msg("Auto quality: no frame times came through. It needs a headset on SteamVR.");
                return;
            }
            best = first = r;
            LensMod.Log.Msg($"Auto quality: as it is, {Line(r)}.");
        }
        else if (r.Busy <= best.Busy * (1f - Helps) || Enough(r))
        {
            kept.Add(Savings[next].Name);
            best = r;
            LensMod.Log.Msg($"Auto quality: {Savings[next].Name} kept, {Line(r)}.");
        }
        else
        {
            Restore(step);
            LensMod.Log.Msg($"Auto quality: {Savings[next].Name} made no difference ({Line(r)}), put back.");
        }
        if (Enough(best) || !Advance()) Finish();
        else Begin();
    }

    private static bool Enough(Result r) => r.Share >= FullShare && r.Busy <= 1000f / XRDevice.refreshRate * Headroom;

    // To the next saving that would change something; false when none is left.
    private static bool Advance()
    {
        while (++next < Savings.Length)
        {
            if (!Savings[next].Applies()) continue;
            step = Snapshot();
            Savings[next].Set();
            return true;
        }
        return false;
    }

    private static void Begin()
    {
        stepStart = Time.unscaledTime;
        gpu.Clear();
        cpu.Clear();
        frames = full = 0;
    }

    private static void Sample()
    {
        if (!Benchmark.Frame(out float g, out float c, out float interval)) return;
        if (g > 0f) gpu.Add(g);
        if (c > 0f) cpu.Add(c);
        if (interval <= 0f) return;
        frames++;
        if (interval < 1000f / XRDevice.refreshRate * 1.25f) full++;
    }

    private static void Finish()
    {
        running = false;
        string end = Enough(best) ? "holds full rate" : "still short of full rate with every saving tried";
        if (kept.Count == 0)
        {
            LensMod.Log.Msg(Enough(best) ? $"Auto quality: already holds full rate ({Line(best)}); nothing changed."
                : $"Auto quality: nothing it tried helped ({Line(best)}); nothing changed.");
            return;
        }
        undo = start;
        LensConfig.Save();
        LensMod.Log.Msg($"Auto quality: {end}. Kept {string.Join(", ", kept)}. Before {Line(first)}; now {Line(best)}. Undo is on the tablet.");
    }

    private static string Line(Result r) => $"GPU {r.Gpu:0.00} ms, CPU {r.Cpu:0.00} ms, {r.Share:0}% at full rate";

    private static Dictionary<MelonPreferences_Entry, object> Snapshot() =>
        LensConfig.Entries.Where(e => e != LensConfig._autoQuality && e != LensConfig._benchmark).ToDictionary(e => e, e => e.BoxedValue);

    private static void Restore(Dictionary<MelonPreferences_Entry, object> values)
    {
        if (values == null) return;
        foreach (var kv in values)
            if (!Equals(kv.Key.BoxedValue, kv.Value)) kv.Key.BoxedValue = kv.Value;
    }
}
