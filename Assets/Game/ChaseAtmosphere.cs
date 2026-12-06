using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// tints the house red and darkens the edges while a roomba or cat chases the bear
// put on GameRules, finds roombas, lights and the global volume by itself
public class ChaseAtmosphere : MonoBehaviour
{
    [Header("Look while chased")]

    // light color blends toward this
    public Color chaseTint = new Color(1f, 0.25f, 0.2f);

    // how far lights blend toward the tint, 0 to 1
    [Range(0f, 1f)]
    public float tintAmount = 0.6f;

    // lights get this much dimmer while chased, 1 means no change
    [Range(0.2f, 1f)]
    public float dimFactor = 0.75f;

    // vignette strength while chased
    [Range(0f, 1f)]
    public float vignetteAmount = 0.45f;

    // pulse speed of the vignette, 0 for steady
    public float pulseSpeed = 4f;

    [Header("Fatigue")]

    // seconds of one chase before the effect starts weakening
    public float weakenAfterSeconds = 5f;

    // seconds it takes to reach the weakest level
    public float weakenOverSeconds = 8f;

    // weakest strength during a long chase, 1 means no weakening
    [Range(0f, 1f)]
    public float weakestStrength = 0.4f;

    [Header("Timing")]

    // how fast the look fades in and out
    public float fadeSpeed = 3f;

    // roombas in the scene
    private VacuumEnemy[] _enemies;

    // cats in the scene
    private CatEnemy[] _cats;

    // all lights and their starting values
    private Light[] _lights;
    private Color[] _baseColors;
    private float[] _baseIntensities;

    // ambient color at start
    private Color _baseAmbient;

    // vignette override on the global volume
    private Vignette _vignette;

    // 0 calm, 1 fully chased
    private float _blend;

    // seconds the current chase has lasted
    private float _chaseSeconds;

    void Start()
    {
        // find roombas and lights
        _enemies = FindObjectsByType<VacuumEnemy>();
        _cats = FindObjectsByType<CatEnemy>();

        // toy glow lights pulse on their own, so the chase look leaves them out
        List<Light> kept = new List<Light>();
        foreach (Light found in FindObjectsByType<Light>())
        {
            if (found.GetComponentInParent<Collectible>() != null)
            {
                continue;
            }

            kept.Add(found);
        }

        _lights = kept.ToArray();

        // remember starting light values
        _baseColors = new Color[_lights.Length];
        _baseIntensities = new float[_lights.Length];
        for (int i = 0; i < _lights.Length; i++)
        {
            _baseColors[i] = _lights[i].color;
            _baseIntensities[i] = _lights[i].intensity;
        }

        _baseAmbient = RenderSettings.ambientLight;

        // vignette lives on a global volume, add one if the profile has none
        Volume volume = FindAnyObjectByType<Volume>();
        if (volume != null && volume.profile != null)
        {
            if (!volume.profile.TryGet(out _vignette))
            {
                _vignette = volume.profile.Add<Vignette>(true);
            }

            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.color.value = Color.black;
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = 0f;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.6f;
        }
    }

    void Update()
    {
        // any roomba chasing right now
        bool chased = false;
        for (int i = 0; i < _enemies.Length; i++)
        {
            if (_enemies[i] != null && _enemies[i].IsChasing)
            {
                chased = true;
                break;
            }
        }

        // a cat chase counts too
        for (int i = 0; i < _cats.Length; i++)
        {
            if (_cats[i] != null && _cats[i].IsChasing)
            {
                chased = true;
                break;
            }
        }

        // calm down once the bear wins
        if (GameManager.Instance != null && GameManager.Instance.Current == GameManager.State.Won)
        {
            chased = false;
        }

        // time spent in the current chase
        if (chased)
        {
            _chaseSeconds += Time.unscaledDeltaTime;
        }
        else
        {
            _chaseSeconds = 0f;
        }

        // long chases get weaker so the red does not wear on the eyes
        float fatigue = Mathf.Clamp01((_chaseSeconds - weakenAfterSeconds) / weakenOverSeconds);
        float strength = Mathf.Lerp(1f, weakestStrength, fatigue);

        // fade toward target, unscaled so it works while paused
        float target = 0f;
        if (chased)
        {
            target = strength;
        }

        _blend = Mathf.MoveTowards(_blend, target, fadeSpeed * Time.unscaledDeltaTime);

        // lights shift to red and dim
        for (int i = 0; i < _lights.Length; i++)
        {
            if (_lights[i] == null)
            {
                continue;
            }

            Color tinted = Color.Lerp(_baseColors[i], chaseTint, tintAmount);
            _lights[i].color = Color.Lerp(_baseColors[i], tinted, _blend);
            _lights[i].intensity = Mathf.Lerp(_baseIntensities[i], _baseIntensities[i] * dimFactor, _blend);
        }

        // ambient shifts too
        RenderSettings.ambientLight = Color.Lerp(_baseAmbient, _baseAmbient * chaseTint, _blend);

        // vignette pulses
        if (_vignette != null)
        {
            float pulse = 1f;
            if (pulseSpeed > 0f)
            {
                pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            }

            // nightmare mode keeps a vignette on even when calm
            float baseVignette = 0f;
            if (NightmareMode.Enabled)
            {
                baseVignette = NightmareMode.VignetteBase;
            }

            _vignette.intensity.value = Mathf.Max(baseVignette, vignetteAmount * _blend * pulse);
        }
    }

    // put values back when leaving the scene
    void OnDestroy()
    {
        RenderSettings.ambientLight = _baseAmbient;
    }
}
