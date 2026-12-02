using System.Collections.Generic;
using HarmonyLib;
using Township.PostProcessing;
using Township.PostProcessing.Windows;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace Lens.Tweaks;

// The experimental settings ([LensExperimental]), for looks rather than speed. Each only adds shading, colour or
// contrast: none lights up the dark, thins the fog or hides what the game shows (its colour effects for injury and
// death, and its fades, still work on top). Clearing a setting puts back what the game had.
//
// Ambient occlusion is the game's own: its global post-processing profile has it, and the Windows controller switches
// it off each time it resets the profiles. Lens switches it back on after each reset. Contrast and vibrance go on
// the local player's colour grading: contrast as an offset to whatever the game sets, vibrance through the channel
// mixer, which the game never touches and which applies before its saturation, so a fully drained screen stays grey.
// Sky light turns the game's flat ambient light into sky, horizon and ground colours, keeping the game's colour
// for the sky and darker ones below it.
internal static class Looks
{
    private static PostProcessVolumes volumes;

    // The profile settings Lens changed, and what it added to them (both start over when the game resets a profile).
    private static AmbientOcclusion occluded;
    private static ColorGrading graded;
    private static float contrastAdded, vibranceAdded;
    private static float[] mixerOwn;
    private static bool[] mixerOwnSet;

    private static bool skyHeld;
    private static Color gameEquator, gameGround, wroteEquator, wroteGround;

    private static readonly Dictionary<Light, float> Strength = new();
    private static float strengthSet;

    private static bool softHeld, gameSoft;
    private static float nextCheck, nextScan;

    // Rec. 709 luminance, as the post-processing stack's saturation uses.
    private static readonly float[] Luma = { 0.2126729f, 0.7151522f, 0.0721750f };

    public static void Apply()
    {
        LensMod.Patch(AccessTools.Method(typeof(WindowsPostProcessController), "Reset"), "Looks", typeof(Looks), postfix: nameof(Grade));
        LensMod.Patch(AccessTools.Method(typeof(WindowsPostProcessController), "SetColorContrast"), "Contrast", typeof(Looks), prefix: nameof(GameContrast));
        LensConfig.Changed += () =>
        {
            nextCheck = nextScan = 0f;
            Tick();
        };
        if (!LensConfig.Experimental) return;
        var on = new List<string>();
        if (LensConfig.AmbientOcclusion > 0f) on.Add($"ambient occlusion {LensConfig.AmbientOcclusion:0.##}");
        if (LensConfig.SkyLight > 0f) on.Add($"sky light {LensConfig.SkyLight:0.##}");
        if (LensConfig.Contrast > 0f) on.Add($"contrast +{LensConfig.Contrast:0}");
        if (LensConfig.Vibrance > 0f) on.Add($"vibrance +{LensConfig.Vibrance:0}%");
        if (LensConfig.ShadowDepth > 0f) on.Add($"shadow depth {LensConfig.ShadowDepth:0.##}");
        if (LensConfig.SoftParticles) on.Add("soft particles");
        LensMod.Active.Add("experimental: " + (on.Count == 0 ? "on, nothing set" : string.Join(", ", on)));
    }

    // Once a second: post-processing and soft particles; every 5 s, new lights.
    public static void Tick()
    {
        float now = Time.unscaledTime;
        if (now < nextCheck) return;
        nextCheck = now + 1f;
        Grade();
        SoftParticles();
        if (now < nextScan && strengthSet == LensConfig.ShadowDepth) return;
        nextScan = now + 5f;
        ShadowDepth();
    }

    // Each frame, after the game has set the ambient light for it.
    public static void LateTick() => SkyLight();

    // The game's contrast, plus Lens's.
    private static void GameContrast(ref float contrast, ColorGrading ___colorGrading)
    {
        if (___colorGrading != null && ___colorGrading == graded) contrast = Mathf.Clamp(contrast + contrastAdded, -100f, 100f);
    }

    private static void Grade()
    {
        if (volumes == null) volumes = Object.FindObjectOfType<PostProcessVolumes>();
        if (volumes == null) return;
        Occlusion(volumes.Global);
        Colour(volumes.LocalPlayer);
    }

    private static void Occlusion(PostProcessVolume volume)
    {
        if (volume == null || !volume.HasInstantiatedProfile() || !volume.profile.TryGetSettings<AmbientOcclusion>(out var ao)) return;
        float want = LensConfig.AmbientOcclusion;
        if (want > 0f)
        {
            // Multi-scale volumetric obscurance needs only the depth the game already renders, and supports single-pass
            // stereo. In forward rendering it shades the opaque scene before transparent things are drawn.
            ao.active = true;
            ao.enabled.Override(true);
            ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
            ao.ambientOnly.Override(false);
            if (ao.intensity.value != want) ao.intensity.Override(want);
            occluded = ao;
        }
        else if (occluded != null)
        {
            if (occluded == ao) ao.active = false; // as the game leaves it
            occluded = null;
        }
    }

    private static void Colour(PostProcessVolume volume)
    {
        if (volume == null || !volume.HasInstantiatedProfile() || !volume.profile.TryGetSettings<ColorGrading>(out var cg)) return;
        if (cg != graded)
        {
            graded = cg; // a fresh copy of the game's profile, with nothing of Lens's in it
            contrastAdded = vibranceAdded = 0f;
            mixerOwn = null;
        }

        float contrast = LensConfig.Contrast;
        if (contrast != contrastAdded)
        {
            cg.contrast.Override(Mathf.Clamp(cg.contrast.value + contrast - contrastAdded, -100f, 100f));
            contrastAdded = contrast;
        }

        float vibrance = LensConfig.Vibrance;
        if (vibrance == vibranceAdded) return;
        var mixer = Mixer(cg);
        if (mixerOwn == null)
        {
            mixerOwn = new float[9];
            mixerOwnSet = new bool[9];
            for (int i = 0; i < 9; i++)
            {
                mixerOwn[i] = mixer[i].value;
                mixerOwnSet[i] = mixer[i].overrideState;
            }
        }
        if (vibrance <= 0f)
        {
            for (int i = 0; i < 9; i++)
            {
                mixer[i].value = mixerOwn[i];
                mixer[i].overrideState = mixerOwnSet[i];
            }
            mixerOwn = null;
        }
        else
        {
            // The game's mixer, then a saturation matrix: each channel pushed away from the pixel's luminance.
            float s = 1f + vibrance / 100f;
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                float sum = 0f;
                for (int k = 0; k < 3; k++)
                    sum += ((row == k ? s : 0f) + (1f - s) * Luma[k]) * mixerOwn[k * 3 + col];
                mixer[row * 3 + col].Override(Mathf.Clamp(sum, -200f, 200f));
            }
        }
        vibranceAdded = vibrance;
    }

    private static FloatParameter[] Mixer(ColorGrading cg) => new[]
    {
        cg.mixerRedOutRedIn, cg.mixerRedOutGreenIn, cg.mixerRedOutBlueIn,
        cg.mixerGreenOutRedIn, cg.mixerGreenOutGreenIn, cg.mixerGreenOutBlueIn,
        cg.mixerBlueOutRedIn, cg.mixerBlueOutGreenIn, cg.mixerBlueOutBlueIn,
    };

    // The game sets one flat ambient colour (RenderSettings.ambientLight, which is the sky colour); as sky, horizon
    // and ground light, the sky keeps it and the other two are darker shades of it. Only flat ambient light changes.
    private static void SkyLight()
    {
        float k = LensConfig.SkyLight;
        if (k > 0f)
        {
            var mode = RenderSettings.ambientMode;
            if (mode != AmbientMode.Trilight)
            {
                if (mode != AmbientMode.Flat) return; // a scene lit some other way
                if (!skyHeld)
                {
                    gameEquator = RenderSettings.ambientEquatorColor;
                    gameGround = RenderSettings.ambientGroundColor;
                    skyHeld = true;
                }
                RenderSettings.ambientMode = AmbientMode.Trilight; // again after a scene load sets it back
            }
            else if (!skyHeld) return; // the game's own trilight
            var sky = RenderSettings.ambientSkyColor;
            Write(ref wroteEquator, Shade(sky, 1f - 0.5f * k), c => RenderSettings.ambientEquatorColor = c);
            Write(ref wroteGround, Shade(sky, 1f - k), c => RenderSettings.ambientGroundColor = c);
        }
        else if (skyHeld)
        {
            skyHeld = false;
            if (RenderSettings.ambientMode == AmbientMode.Trilight) RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientEquatorColor = gameEquator;
            RenderSettings.ambientGroundColor = gameGround;
            wroteEquator = wroteGround = default;
        }
    }

    private static Color Shade(Color c, float f) => new(c.r * f, c.g * f, c.b * f, c.a);

    private static void Write(ref Color wrote, Color c, System.Action<Color> set)
    {
        if (wrote == c) return;
        wrote = c;
        set(c);
    }

    // Each directional light's shadows at least this dark; a changed setting starts from the game's own again.
    private static void ShadowDepth()
    {
        float d = LensConfig.ShadowDepth;
        if (d != strengthSet || d <= 0f)
        {
            foreach (var kv in Strength)
                if (kv.Key != null) kv.Key.shadowStrength = kv.Value;
            Strength.Clear();
            strengthSet = d;
        }
        if (d <= 0f) return;
        foreach (var light in Object.FindObjectsOfType<Light>())
        {
            if (light.type != LightType.Directional || Strength.ContainsKey(light)) continue;
            Strength[light] = light.shadowStrength;
            if (light.shadowStrength < d) light.shadowStrength = d;
        }
        var gone = new List<Light>();
        foreach (var light in Strength.Keys)
            if (light == null) gone.Add(light);
        foreach (var light in gone) Strength.Remove(light);
    }

    private static void SoftParticles()
    {
        if (LensConfig.SoftParticles)
        {
            if (!softHeld)
            {
                gameSoft = QualitySettings.softParticles;
                softHeld = true;
            }
            if (!QualitySettings.softParticles) QualitySettings.softParticles = true;
        }
        else if (softHeld)
        {
            softHeld = false;
            QualitySettings.softParticles = gameSoft;
        }
    }

    // For the render report: what the game has, with Lens's changes in it.
    public static string Report()
    {
        string ambient = RenderSettings.ambientMode == AmbientMode.Trilight
            ? $"trilight, sky {Hex(RenderSettings.ambientSkyColor)}, horizon {Hex(RenderSettings.ambientEquatorColor)}, ground {Hex(RenderSettings.ambientGroundColor)}"
            : $"{RenderSettings.ambientMode}, {Hex(RenderSettings.ambientLight)}";
        var s = $"  Ambient light: {ambient}; fog {(RenderSettings.fog ? $"{RenderSettings.fogMode} at {RenderSettings.fogDensity:0.####}" : "off")}\n";
        var suns = new List<string>();
        foreach (var l in Object.FindObjectsOfType<Light>())
            if (l.type == LightType.Directional && l.isActiveAndEnabled)
                suns.Add($"{l.name} intensity {l.intensity:0.##}, shadows {l.shadows} at strength {l.shadowStrength:0.##}");
        s += $"  Directional lights on: {(suns.Count == 0 ? "none" : string.Join("; ", suns))}\n";
        if (volumes == null) volumes = Object.FindObjectOfType<PostProcessVolumes>();
        if (volumes != null && volumes.Global != null && volumes.Global.HasInstantiatedProfile() && volumes.Global.profile.TryGetSettings<AmbientOcclusion>(out var ao))
            s += $"  Ambient occlusion: {(ao.active ? $"on, {ao.mode.value} at {ao.intensity.value:0.##}" : "off")}\n";
        if (volumes != null && volumes.LocalPlayer != null && volumes.LocalPlayer.HasInstantiatedProfile() && volumes.LocalPlayer.profile.TryGetSettings<ColorGrading>(out var cg))
            s += $"  Colour grading: {cg.gradingMode.value}, tonemapper {cg.tonemapper.value}, contrast {cg.contrast.value:0.#}, saturation {cg.saturation.value:0.#}, " +
                 $"exposure {cg.postExposure.value:0.##}, temperature {cg.temperature.value:0.#}\n";
        var main = Camera.main;
        s += $"  Soft particles: {QualitySettings.softParticles}; main camera HDR: {(main != null ? main.allowHDR.ToString() : "no camera")}\n";
        return s;
    }

    private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
}
