using UnityEngine;
using UnityEngine.Rendering;

namespace ToyTroubles.Rooms
{
    // Scene-wide look that a prefab can't carry by itself: the ambient fill and which light is the sun
    // (on the Lighting prefab), and the distance fog (on the Outside prefab). Applied whenever the object is
    // enabled, in the editor too, so dragging the prefab into a scene is all it takes.
    [ExecuteAlways]
    public class RoomAtmosphere : MonoBehaviour
    {
        [Header("Ambient")]
        public bool SetAmbient;
        public Color AmbientSky = new Color(0.30f, 0.27f, 0.24f);
        public Color AmbientEquator = new Color(0.22f, 0.19f, 0.16f);
        public Color AmbientGround = new Color(0.11f, 0.09f, 0.08f);
        [Range(0f, 1f)] public float ReflectionIntensity = 0.3f;
        [Tooltip("Directional light used as the sun (shadows, sky)")]
        public Light Sun;

        [Header("Fog")]
        public bool SetFog;
        public Color FogColor = new Color(0.74f, 0.81f, 0.87f);
        public float FogStart = 32f;
        public float FogEnd = 122f;

        void OnEnable() => Apply();

        void OnValidate()
        {
            if (isActiveAndEnabled) Apply();
        }

        public void Apply()
        {
            if (SetAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = AmbientSky;
                RenderSettings.ambientEquatorColor = AmbientEquator;
                RenderSettings.ambientGroundColor = AmbientGround;
                RenderSettings.reflectionIntensity = ReflectionIntensity;
                if (Sun != null) RenderSettings.sun = Sun;
            }
            if (SetFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = FogColor;
                RenderSettings.fogStartDistance = FogStart;
                RenderSettings.fogEndDistance = FogEnd;
            }
        }
    }
}
