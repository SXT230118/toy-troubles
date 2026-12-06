using UnityEngine;
using UnityEngine.Rendering;

// nightmare mode, the switch lives on the title screen
// always off when the game starts, the choice only lasts until the game closes
// off means the original house, on means moved furniture, darker look, eerie music
public static class NightmareMode
{
    // current choice, stays across scene loads and restarts but not across launches
    private static bool _enabled;

    // playback speed, below 1 is slower and lower
    public const float MusicPitch = 0.6f;

    // music volume multiplier, 0 mutes the track so only the nightmare ambience plays
    public const float MusicVolume = 0f;

    // low pass cutoff in Hz, lower is duller
    public const float MusicCutoff = 2500f;

    // colour grading shifts added on top of VisualPolish
    public const float SaturationShift = -35f;
    public const float ExposureShift = -0.35f;
    public const float TemperatureShift = -25f;
    public static readonly Color ColorFilter = new Color(0.78f, 0.72f, 1f);

    // vignette that is always on
    public const float VignetteBase = 0.3f;

    // lights blend toward this and get dimmer
    public static readonly Color LightTint = new Color(0.55f, 0.45f, 0.9f);
    public const float LightTintAmount = 0.55f;
    public const float LightDim = 0.45f;

    // fog closes in
    public static readonly Color FogColor = new Color(0.07f, 0.05f, 0.11f);
    public const float FogStart = 4f;
    public const float FogEnd = 22f;

    // toys sit still and glow weakly
    public const float ToyGlowFactor = 0.35f;
    public const float ToySpinFactor = 0.3f;

    // off at the start of every Play, even in the editor with domain reload turned off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnStart()
    {
        _enabled = false;
    }

    // true while nightmare mode is on
    public static bool Enabled
    {
        get
        {
            return _enabled;
        }
        set
        {
            _enabled = value;
        }
    }

    // tints lights, ambient and fog, runs before any Start so later scripts take these as their base
    public static void ApplyLook()
    {
        // every light except toy glow, those do not exist yet
        Light[] lights = Object.FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].color = Color.Lerp(lights[i].color, LightTint, LightTintAmount);
            lights[i].intensity = lights[i].intensity * LightDim;
        }

        // ambient fill darker and cold
        RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, LightTint, 0.4f) * 0.5f;
        RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, LightTint, 0.4f) * 0.5f;
        RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, LightTint, 0.4f) * 0.5f;
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, LightTint, 0.4f) * 0.5f;

        // cats get dark fur and glowing eyes
        CatEnemy[] cats = Object.FindObjectsByType<CatEnemy>();
        for (int c = 0; c < cats.Length; c++)
        {
            if (cats[c].GetComponent<NightmareCat>() == null)
            {
                cats[c].gameObject.AddComponent<NightmareCat>();
            }
        }

        // night sky, a copy of the scene skybox so the asset itself is never changed
        Material sky = RenderSettings.skybox;
        if (sky != null)
        {
            Material night = new Material(sky);
            if (night.HasProperty("_SkyTint"))
            {
                night.SetColor("_SkyTint", new Color(0.06f, 0.07f, 0.16f));
            }

            if (night.HasProperty("_GroundColor"))
            {
                night.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.05f));
            }

            if (night.HasProperty("_Exposure"))
            {
                night.SetFloat("_Exposure", 0.15f);
            }

            if (night.HasProperty("_AtmosphereThickness"))
            {
                night.SetFloat("_AtmosphereThickness", 0.35f);
            }

            RenderSettings.skybox = night;
        }

        // the sun becomes a dim cold moon
        if (RenderSettings.sun != null)
        {
            RenderSettings.sun.color = new Color(0.5f, 0.6f, 1f);
            RenderSettings.sun.intensity = RenderSettings.sun.intensity * 0.5f;
        }

        // seed number in the corner
        if (Object.FindAnyObjectByType<SeedLabel>() == null)
        {
            new GameObject("SeedLabel").AddComponent<SeedLabel>();
        }

        // dark fog closing in
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogStartDistance = FogStart;
        RenderSettings.fogEndDistance = FogEnd;
    }
}
