using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ToyTroubles.Player;

namespace ToyTroubles.Polish
{
    // Warm storybook color grading plus a shallow depth of field focused on the bear, so the house
    // looks toy-sized (like a tilt-shift photo). Starts itself in any scene with the bear, nothing to place.
    // Changes only the scene's runtime copy of the volume profile; the profile asset is never touched.
    // Tweak the numbers on the "VisualPolish" object while playing to try looks out.
    public class VisualPolish : MonoBehaviour
    {
        [Header("Color grading")]
        [Tooltip("Brightness in stops")]
        public float exposure = 0.1f;
        [Range(-100f, 100f)] public float contrast = 10f;
        [Range(-100f, 100f)] public float saturation = 15f;
        [Tooltip("Multiplied over the whole image")]
        public Color colorFilter = new Color(1f, 0.97f, 0.92f);
        [Tooltip("Positive is warmer")]
        [Range(-100f, 100f)] public float temperature = 8f;

        [Header("Depth of field (focus follows the bear)")]
        public bool depthOfField = true;
        [Tooltip("Longer lens = shallower focus, more toy-like")]
        [Range(10f, 200f)] public float focalLength = 45f;
        [Tooltip("Lower = blurrier background and foreground")]
        [Range(1f, 32f)] public float aperture = 14f;
        [Tooltip("How fast the focus catches up when the camera distance changes")]
        public float focusSpeed = 8f;

        ColorAdjustments _color;
        WhiteBalance _white;
        DepthOfField _dof;
        Transform _bear;
        float _focus = -1f;
        float _dofWeight; // 0 = no blur (intro cutscene), 1 = full depth of field

        [Tooltip("Seconds for the blur to ease in after the intro cutscene")]
        public float dofFadeInTime = 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => CreateIfNeeded();
            CreateIfNeeded();
        }

        static void CreateIfNeeded()
        {
            if (FindAnyObjectByType<VisualPolish>() != null) return;
            if (FindAnyObjectByType<BearController>() == null) return;
            new GameObject("VisualPolish").AddComponent<VisualPolish>();
        }

        void Start()
        {
            var bear = FindAnyObjectByType<BearController>();
            if (bear != null) _bear = bear.transform;

            Volume volume = FindAnyObjectByType<Volume>();
            if (volume == null || volume.sharedProfile == null)
            {
                Debug.LogWarning("VisualPolish: no global Volume in the scene, skipping");
                enabled = false;
                return;
            }
            VolumeProfile p = volume.profile; // runtime copy
            _color = Get<ColorAdjustments>(p);
            _white = Get<WhiteBalance>(p);
            _dof = Get<DepthOfField>(p);
            Apply();
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c)) c = p.Add<T>();
            c.active = true;
            return c;
        }

        void Apply()
        {
            // nightmare mode shifts the grade colder, darker and greyer
            float exposureNow = exposure;
            float saturationNow = saturation;
            Color filterNow = colorFilter;
            float temperatureNow = temperature;
            if (NightmareMode.Enabled)
            {
                exposureNow = exposure + NightmareMode.ExposureShift;
                saturationNow = saturation + NightmareMode.SaturationShift;
                filterNow = colorFilter * NightmareMode.ColorFilter;
                temperatureNow = temperature + NightmareMode.TemperatureShift;
            }

            _color.postExposure.Override(exposureNow);
            _color.contrast.Override(contrast);
            _color.saturation.Override(saturationNow);
            _color.colorFilter.Override(filterNow);
            _white.temperature.Override(temperatureNow);

            _dof.active = depthOfField && _dofWeight > 0.001f;
            _dof.mode.Override(DepthOfFieldMode.Bokeh);
            _dof.focalLength.Override(focalLength);
            // eased in by opening the aperture from fully sharp (f/32) to the chosen one
            _dof.aperture.Override(Mathf.Lerp(32f, aperture, _dofWeight * _dofWeight));
        }

        void LateUpdate()
        {
            if (_color == null) return;
            // the intro camera flies far from the bear, so focusing on the bear blurs the whole shot
            float target = IntroSequence.Playing ? 0f : 1f;
            float step = dofFadeInTime > 0f ? Time.unscaledDeltaTime / dofFadeInTime : 1f;
            _dofWeight = IntroSequence.Playing ? 0f : Mathf.MoveTowards(_dofWeight, target, step);
            Apply(); // picks up inspector tweaks while playing

            Camera cam = Camera.main;
            if (!depthOfField || cam == null || _bear == null) return;
            // aim a little above the feet, at the bear's middle
            float d = Vector3.Distance(cam.transform.position, _bear.position + Vector3.up * 0.2f);
            _focus = _focus < 0f ? d : Mathf.Lerp(_focus, d, 1f - Mathf.Exp(-focusSpeed * Time.unscaledDeltaTime));
            _dof.focusDistance.Override(Mathf.Max(0.1f, _focus));
        }
    }
}
