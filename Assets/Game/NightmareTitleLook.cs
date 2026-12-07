using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// nightmare look on the title screen, fades in and out live when the switch flips
// same tint as a nightmare run: the light, ambient, sky, fog and color grade numbers all come from NightmareMode
// on top of that the menu gets scarier: the light flickers now and then, the vignette pulses like a heartbeat,
// the menu art goes dark and cold and the logo sways slowly
// makes itself in any scene that has the MainMenu, nothing to place
public class NightmareTitleLook : MonoBehaviour
{
    // seconds to fade between the normal and the nightmare look
    public float FadeTime = 1.5f;

    [Header("Scarier extras")]
    // how deep the light dips when it flickers, 0 never flickers
    [Range(0f, 1f)] public float FlickerDepth = 0.6f;
    // seconds between flickers, picked at random in this range
    public Vector2 FlickerGap = new Vector2(3f, 9f);
    // extra vignette at the top of each heartbeat
    [Range(0f, 0.3f)] public float HeartbeatVignette = 0.08f;
    // seconds per heartbeat
    public float HeartbeatSeconds = 1.3f;
    // menu art (logo, buttons) is multiplied by this
    public Color UITint = new Color(0.55f, 0.5f, 0.68f, 1f);
    // logo sway in degrees
    public float LogoSway = 2.5f;
    // the festoon string lights behind the menu turn this color
    public Color FestoonRed = new Color(1f, 0.08f, 0.05f, 1f);
    // how bright the red bulbs glow
    public float FestoonGlow = 2.5f;
    // brightness of the red light each string throws on the wall
    public float FestoonLightIntensity = 2f;
    // fog start and thick distances, as multiples of the camera's distance to the room
    public float FogStartFactor = 0.5f;
    public float FogEndFactor = 2f;

    // camera to the middle of the title room, measured at Start
    private float _roomDistance = 20f;

    // night sky values, the same as NightmareMode.ApplyLook
    private static readonly Color NightSkyTint = new Color(0.06f, 0.07f, 0.16f);
    private static readonly Color NightGround = new Color(0.02f, 0.02f, 0.05f);
    private const float NightSkyExposure = 0.15f;
    private const float NightAtmosphere = 0.35f;
    private static readonly Color MoonColor = new Color(0.5f, 0.6f, 1f);

    // 0 normal, 1 full nightmare
    private float _blend;

    // lights as the scene set them
    private Light[] _lights;
    private Color[] _lightColors;
    private float[] _lightIntensities;

    // ambient and fog as the scene set them
    private Color _ambientSky;
    private Color _ambientEquator;
    private Color _ambientGround;
    private Color _ambientLight;
    private float _ambientIntensity;
    private bool _fog;
    private Color _fogColor;
    private FogMode _fogMode;
    private float _fogStart;
    private float _fogEnd;

    // a copy of the skybox, the asset itself is never changed
    private Material _sky;
    private Color _skyTint;
    private Color _skyGround;
    private float _skyExposure;
    private float _skyAtmosphere;

    // color grade on the title camera
    private UniversalAdditionalCameraData _camData;
    private bool _camPost;
    private VolumeProfile _profile;
    private ColorAdjustments _color;
    private WhiteBalance _white;
    private Vignette _vignette;

    // menu art
    private Graphic[] _graphics;
    private Color[] _graphicColors;
    private RectTransform _logo;
    private Quaternion _logoRotation;

    // festoon bulbs, copies of their materials so the assets are never changed
    private Material[] _festoonMats;
    private Color[] _festoonBase;
    private Color[] _festoonEmission;
    private bool[] _festoonHadEmission;
    private Light[] _festoonLights;

    // flicker state
    private float _nextFlicker;
    private float _flickerLeft;

    // read by NightmareTitleScares
    public float Blend => _blend;
    public bool Flickering => _blend > 0.001f && _flickerLeft > 0f;
    public float RoomDistance => _roomDistance;

    // starts a flicker now, for scares that want the lights to stutter
    public void ForceFlicker(float seconds)
    {
        _flickerLeft = Mathf.Max(_flickerLeft, seconds);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Create();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Create();
    }

    private static void Create()
    {
        if (Object.FindAnyObjectByType<MainMenu>() == null)
        {
            return;
        }

        if (Object.FindAnyObjectByType<NightmareTitleLook>() != null)
        {
            return;
        }

        new GameObject("NightmareTitleLook").AddComponent<NightmareTitleLook>();
    }

    void Start()
    {
        _lights = FindObjectsByType<Light>();
        _lightColors = new Color[_lights.Length];
        _lightIntensities = new float[_lights.Length];
        for (int i = 0; i < _lights.Length; i++)
        {
            _lightColors[i] = _lights[i].color;
            _lightIntensities[i] = _lights[i].intensity;
        }

        _ambientSky = RenderSettings.ambientSkyColor;
        _ambientEquator = RenderSettings.ambientEquatorColor;
        _ambientGround = RenderSettings.ambientGroundColor;
        _ambientLight = RenderSettings.ambientLight;
        _ambientIntensity = RenderSettings.ambientIntensity;
        _fog = RenderSettings.fog;
        _fogColor = RenderSettings.fogColor;
        _fogMode = RenderSettings.fogMode;
        _fogStart = RenderSettings.fogStartDistance;
        _fogEnd = RenderSettings.fogEndDistance;

        MeasureRoom();
        SetUpFestoons();
        SetUpSky();
        SetUpGrade();
        SetUpMenuArt();

        _nextFlicker = Random.Range(FlickerGap.x, FlickerGap.y);

        // eyes, buzz, sting, the bear looking and the shadow on the wall
        gameObject.AddComponent<NightmareTitleScares>();

        // start already dark if the switch was left on
        _blend = NightmareMode.Enabled ? 1f : 0f;
        Apply();
    }

    // distance from the camera to the middle of everything drawn in the title scene
    private void MeasureRoom()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Scene title = SceneManager.GetActiveScene();
        bool found = false;
        Bounds all = default;
        foreach (Renderer part in FindObjectsByType<Renderer>())
        {
            if (part.gameObject.scene != title || part is ParticleSystemRenderer)
            {
                continue;
            }

            if (found)
            {
                all.Encapsulate(part.bounds);
            }
            else
            {
                all = part.bounds;
                found = true;
            }
        }

        if (found)
        {
            _roomDistance = Mathf.Max(1f, Vector3.Distance(cam.transform.position, all.center));
        }
    }

    // finds the festoon string lights (SM_LPI_Light_Festoon_01) and gives each a red light, off until nightmare
    // runs after _lights is filled, so these red lights are not tinted like the room light
    private void SetUpFestoons()
    {
        Scene title = SceneManager.GetActiveScene();
        System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();
        System.Collections.Generic.List<Light> glows = new System.Collections.Generic.List<Light>();

        foreach (Renderer part in FindObjectsByType<Renderer>())
        {
            if (part.gameObject.scene != title || !IsFestoon(part.transform))
            {
                continue;
            }

            // .materials makes copies for this renderer only
            mats.AddRange(part.materials);

            // red light in the middle of the string, reaching about as far as the string is long
            Bounds b = part.bounds;
            GameObject holder = new GameObject("NightmareFestoonGlow");
            holder.transform.SetParent(transform, false);
            holder.transform.position = b.center;
            Light glow = holder.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = FestoonRed;
            glow.range = Mathf.Max(b.size.magnitude * 1.2f, 1f);
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
            glows.Add(glow);
        }

        _festoonMats = mats.ToArray();
        _festoonLights = glows.ToArray();
        _festoonBase = new Color[_festoonMats.Length];
        _festoonEmission = new Color[_festoonMats.Length];
        _festoonHadEmission = new bool[_festoonMats.Length];
        for (int i = 0; i < _festoonMats.Length; i++)
        {
            Material m = _festoonMats[i];
            _festoonBase[i] = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
            _festoonEmission[i] = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            _festoonHadEmission[i] = m.IsKeywordEnabled("_EMISSION");
        }
    }

    private static bool IsFestoon(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            if (t.name.Contains("Festoon"))
            {
                return true;
            }
        }

        return false;
    }

    // red bulbs and their glow, they stutter with the room light
    private void ApplyFestoons(float w, float flicker)
    {
        for (int i = 0; i < _festoonMats.Length; i++)
        {
            Material m = _festoonMats[i];
            if (m == null)
            {
                continue;
            }

            // white and yellow bulbs times red read red, the dark cable stays dark
            Color baseColor = Color.Lerp(_festoonBase[i], _festoonBase[i] * FestoonRed, w);
            baseColor.a = _festoonBase[i].a;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);

            // glow only where the emission map says so, so the cable does not light up
            if (m.HasProperty("_EmissionColor") && m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null)
            {
                Color red = FestoonRed * FestoonGlow * flicker;
                m.SetColor("_EmissionColor", Color.Lerp(_festoonEmission[i], red, w));
                if (w > 0.001f || _festoonHadEmission[i]) m.EnableKeyword("_EMISSION");
                else m.DisableKeyword("_EMISSION");
            }
        }

        // URP point lights fade with distance squared and the room is hundreds of units big,
        // so intensity is scaled by range squared: FestoonLightIntensity is what a wall a quarter range away gets
        for (int i = 0; i < _festoonLights.Length; i++)
        {
            float quarter = _festoonLights[i].range * 0.25f;
            _festoonLights[i].enabled = w > 0.001f;
            _festoonLights[i].intensity = FestoonLightIntensity * quarter * quarter * w * flicker;
        }
    }

    private void SetUpSky()
    {
        if (RenderSettings.skybox == null)
        {
            return;
        }

        _sky = new Material(RenderSettings.skybox);
        _skyTint = _sky.HasProperty("_SkyTint") ? _sky.GetColor("_SkyTint") : Color.white;
        _skyGround = _sky.HasProperty("_GroundColor") ? _sky.GetColor("_GroundColor") : Color.white;
        _skyExposure = _sky.HasProperty("_Exposure") ? _sky.GetFloat("_Exposure") : 1f;
        _skyAtmosphere = _sky.HasProperty("_AtmosphereThickness") ? _sky.GetFloat("_AtmosphereThickness") : 1f;
        RenderSettings.skybox = _sky;
    }

    // the title camera has post effects off, turning them on would also switch on the project's default
    // bloom and tonemapping, so this volume holds those neutral and the normal look stays exactly the same
    private void SetUpGrade()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            _camData = cam.GetUniversalAdditionalCameraData();
            _camPost = _camData.renderPostProcessing;
        }

        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _color = _profile.Add<ColorAdjustments>();
        _white = _profile.Add<WhiteBalance>();
        _vignette = _profile.Add<Vignette>();

        if (!_camPost)
        {
            _profile.Add<Bloom>().intensity.Override(0f);
            _profile.Add<Tonemapping>().mode.Override(TonemappingMode.None);
            _profile.Add<MotionBlur>().intensity.Override(0f);
            _profile.Add<FilmGrain>().intensity.Override(0f);
            _profile.Add<ChromaticAberration>().intensity.Override(0f);
            _profile.Add<LensDistortion>().intensity.Override(0f);
        }

        _vignette.color.Override(Color.black);
        _vignette.smoothness.Override(0.4f);

        GameObject holder = new GameObject("NightmareTitleVolume");
        holder.transform.SetParent(transform, false);
        Volume volume = holder.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 1f;
        volume.sharedProfile = _profile;
    }

    // only the title scene's own art, objects that live across scenes (the ScreenFader's black cover) are left alone
    private void SetUpMenuArt()
    {
        Scene title = SceneManager.GetActiveScene();
        System.Collections.Generic.List<Graphic> mine = new System.Collections.Generic.List<Graphic>();
        foreach (Graphic graphic in FindObjectsByType<Graphic>(FindObjectsInactive.Include))
        {
            if (graphic.gameObject.scene == title)
            {
                mine.Add(graphic);
            }
        }

        _graphics = mine.ToArray();
        _graphicColors = new Color[_graphics.Length];
        for (int i = 0; i < _graphics.Length; i++)
        {
            _graphicColors[i] = _graphics[i].color;
            if (_logo == null && _graphics[i].name == "Logo")
            {
                _logo = _graphics[i].rectTransform;
                _logoRotation = _logo.localRotation;
            }
        }
    }

    void Update()
    {
        // unscaled so it still fades if time is paused
        float step = FadeTime > 0f ? Time.unscaledDeltaTime / FadeTime : 1f;
        _blend = Mathf.MoveTowards(_blend, NightmareMode.Enabled ? 1f : 0f, step);
        Apply();
    }

    // light multiplier, 1 most of the time, a short broken stutter now and then
    private float Flicker()
    {
        float dt = Time.unscaledDeltaTime;
        if (_flickerLeft > 0f)
        {
            _flickerLeft -= dt;
            // fast noise gives a buzzing, failing bulb
            float noise = Mathf.PerlinNoise(Time.unscaledTime * 28f, 0.37f);
            return Mathf.Lerp(1f - FlickerDepth, 1f, noise * noise);
        }

        _nextFlicker -= dt;
        if (_nextFlicker <= 0f)
        {
            _flickerLeft = Random.Range(0.15f, 0.6f);
            _nextFlicker = Random.Range(FlickerGap.x, FlickerGap.y);
        }

        return 1f;
    }

    private void Apply()
    {
        float w = _blend;
        float flicker = w > 0f ? Mathf.Lerp(1f, Flicker(), w) : 1f;

        // lights, tinted and dimmed like ApplyLook, the sun becomes a cold moon
        for (int i = 0; i < _lights.Length; i++)
        {
            if (_lights[i] == null)
            {
                continue;
            }

            Color nightColor = Color.Lerp(_lightColors[i], NightmareMode.LightTint, NightmareMode.LightTintAmount);
            float nightIntensity = _lightIntensities[i] * NightmareMode.LightDim;
            // the sun is the title room's only light, so it is dimmed once, not again like the House's moon
            if (_lights[i] == RenderSettings.sun)
            {
                nightColor = MoonColor;
            }

            _lights[i].color = Color.Lerp(_lightColors[i], nightColor, w);
            _lights[i].intensity = Mathf.Lerp(_lightIntensities[i], nightIntensity, w) * flicker;
        }

        ApplyFestoons(w, flicker);

        // ambient, darker and cold, intensity covers a skybox lit scene
        RenderSettings.ambientSkyColor = Color.Lerp(_ambientSky, Color.Lerp(_ambientSky, NightmareMode.LightTint, 0.4f) * 0.5f, w);
        RenderSettings.ambientEquatorColor = Color.Lerp(_ambientEquator, Color.Lerp(_ambientEquator, NightmareMode.LightTint, 0.4f) * 0.5f, w);
        RenderSettings.ambientGroundColor = Color.Lerp(_ambientGround, Color.Lerp(_ambientGround, NightmareMode.LightTint, 0.4f) * 0.5f, w);
        RenderSettings.ambientLight = Color.Lerp(_ambientLight, Color.Lerp(_ambientLight, NightmareMode.LightTint, 0.4f) * 0.5f, w);
        RenderSettings.ambientIntensity = Mathf.Lerp(_ambientIntensity, _ambientIntensity * 0.5f, w);

        // night sky
        if (_sky != null)
        {
            if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", Color.Lerp(_skyTint, NightSkyTint, w));
            if (_sky.HasProperty("_GroundColor")) _sky.SetColor("_GroundColor", Color.Lerp(_skyGround, NightGround, w));
            if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", Mathf.Lerp(_skyExposure, NightSkyExposure, w));
            if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(_skyAtmosphere, NightAtmosphere, w));
        }

        // fog closes in from far away
        if (w > 0.001f)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = NightmareMode.FogColor;
            // the title room is built hundreds of units big, so the House's fog distances would bury it
            // fog is scaled to how far the room is: it starts halfway there and is thick at twice the distance
            RenderSettings.fogStartDistance = Mathf.Lerp(_roomDistance * 10f, _roomDistance * FogStartFactor, w);
            RenderSettings.fogEndDistance = Mathf.Lerp(_roomDistance * 20f, _roomDistance * FogEndFactor, w);
        }
        else
        {
            RenderSettings.fog = _fog;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
        }

        // color grade, the same shifts a nightmare run adds
        if (_camData != null)
        {
            _camData.renderPostProcessing = _camPost || w > 0.001f;
        }

        if (_color != null)
        {
            _color.postExposure.Override(NightmareMode.ExposureShift * w);
            _color.saturation.Override(NightmareMode.SaturationShift * w);
            _color.colorFilter.Override(Color.Lerp(Color.white, NightmareMode.ColorFilter, w));
            _white.temperature.Override(NightmareMode.TemperatureShift * w);

            // heartbeat, two quick beats then a rest
            float beat = Mathf.Repeat(Time.unscaledTime / Mathf.Max(HeartbeatSeconds, 0.1f), 1f);
            float pulse = Mathf.Exp(-beat * 30f) + 0.6f * Mathf.Exp(-Mathf.Abs(beat - 0.22f) * 30f);
            _vignette.intensity.Override((NightmareMode.VignetteBase + HeartbeatVignette * pulse) * w);
        }

        // menu art goes dark and cold
        for (int i = 0; i < _graphics.Length; i++)
        {
            if (_graphics[i] == null)
            {
                continue;
            }

            // only the color changes, the live alpha stays whatever other scripts set it to
            Color tinted = _graphicColors[i] * Color.Lerp(Color.white, UITint, w);
            tinted.a = _graphics[i].color.a;
            _graphics[i].color = tinted;
        }

        // logo sways like it is hanging loose
        if (_logo != null)
        {
            float t = Time.unscaledTime;
            float angle = (Mathf.Sin(t * 0.6f) + 0.3f * Mathf.Sin(t * 1.7f)) * LogoSway * w;
            _logo.localRotation = _logoRotation * Quaternion.Euler(0f, 0f, angle);
        }
    }

    void OnDestroy()
    {
        if (_profile != null) Destroy(_profile);
        if (_sky != null) Destroy(_sky);
        if (_festoonMats != null)
        {
            foreach (Material m in _festoonMats)
            {
                if (m != null) Destroy(m);
            }
        }
    }
}
