using UnityEngine;

namespace ToyTroubles.Audio
{
    // Loops the background music in every scene. It starts itself when the game starts, so nothing
    // has to be placed in a scene; put one in a scene yourself to change its settings there.
    // The track lives at Assets/Audio/Resources/Music/whimsy.mp3.
    [RequireComponent(typeof(AudioSource))]
    public class BackgroundMusic : MonoBehaviour
    {
        const string DefaultTrack = "Music/whimsy"; // path inside a Resources folder, no extension

        [Tooltip("Leave empty to use Music/whimsy from Resources")]
        public AudioClip Track;

        [Range(0f, 1f)] public float Volume = 0.35f;

        [Tooltip("Seconds to fade in at the start")]
        public float FadeInTime = 2f;

        public static BackgroundMusic Instance { get; private set; }

        AudioSource _source;
        float _fade;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateIfMissing()
        {
            if (Instance != null || FindAnyObjectByType<BackgroundMusic>() != null) return;
            new GameObject("BackgroundMusic").AddComponent<BackgroundMusic>();
        }

        void Awake()
        {
            // one player for the whole game, so the music keeps going between scenes
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (Track == null) Track = Resources.Load<AudioClip>(DefaultTrack);
            if (Track == null)
            {
                Debug.LogWarning($"BackgroundMusic: no track assigned and none at Resources/{DefaultTrack}");
                return;
            }

            _source = GetComponent<AudioSource>();
            _source.clip = Track;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f; // 2D: same volume wherever the camera is
            _source.priority = 0;
            _source.volume = FadeInTime > 0f ? 0f : Volume;
            _source.Play();
        }

        void Update()
        {
            if (_source == null) return;
            if (_fade < 1f && FadeInTime > 0f) _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / FadeInTime);
            else _fade = 1f;
            _source.volume = Volume * _fade;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
