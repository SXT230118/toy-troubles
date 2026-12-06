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

        [Header("Muffled (pause menu)")]
        [Tooltip("Low-pass cutoff while muffled, in Hz. Lower = more muffled, like hearing it through a wall")]
        public float MuffledCutoff = 700f;

        [Tooltip("Volume multiplier while muffled")]
        [Range(0f, 1f)] public float MuffledVolume = 0.6f;

        [Tooltip("Seconds to slide in or out of the muffled sound")]
        public float MuffleTime = 0.3f;

        // Set true while the game is paused; the music keeps playing but sounds far away.
        public bool Muffled;

        [Header("Roomba chase")]
        [Tooltip("Music volume multiplier while the chase noise is fully in. It slides with the noise's own fade")]
        [Range(0f, 1f)] public float ChaseVolume = 0.35f;

        [Header("Victory")]
        [Tooltip("Leave empty to use Music/victory from Resources")]
        public AudioClip VictoryTrack;

        [Range(0f, 1f)] public float VictoryVolume = 0.5f;

        [Tooltip("Seconds into the victory track to start from, to skip its slow intro")]
        public float VictoryStartTime = 10f;

        [Tooltip("Seconds to crossfade between the background music and the victory music")]
        public float VictoryCrossfade = 0.6f;

        public static BackgroundMusic Instance { get; private set; }

        // Safe to call even when there's no music player in the scene.
        public static void SetMuffled(bool muffled)
        {
            if (Instance != null) Instance.Muffled = muffled;
        }

        // Fades the background music out and the victory music in. Undone when a scene loads (Restart).
        public static void PlayVictory()
        {
            if (Instance == null || Instance._victorySource == null || Instance._victorySource.clip == null) return;
            Instance._victory = true;
            Instance.Muffled = false;
            var src = Instance._victorySource;
            src.Stop();
            src.Play();
            src.time = Mathf.Clamp(Instance.VictoryStartTime, 0f, Mathf.Max(0f, src.clip.length - 0.1f));
        }

        const string DefaultVictoryTrack = "Music/victory";
        const float OpenCutoff = 22000f;
        AudioSource _source;
        AudioSource _victorySource; // on a child so the pause low-pass doesn't touch it
        AudioLowPassFilter _lowPass;
        float _fade;
        float _muffle;   // 0 = clear, 1 = fully muffled
        bool _victory;
        float _victoryMix; // 0 = background music, 1 = victory music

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
            SetUpVictory();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;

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

            _lowPass = GetComponent<AudioLowPassFilter>();
            if (_lowPass == null) _lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.cutoffFrequency = OpenCutoff;

            _source.Play();
        }

        void SetUpVictory()
        {
            if (VictoryTrack == null) VictoryTrack = Resources.Load<AudioClip>(DefaultVictoryTrack);
            if (VictoryTrack == null) return;
            var go = new GameObject("VictoryMusic");
            go.transform.SetParent(transform, false);
            _victorySource = go.AddComponent<AudioSource>();
            _victorySource.clip = VictoryTrack;
            _victorySource.loop = true;
            _victorySource.playOnAwake = false;
            _victorySource.spatialBlend = 0f;
            _victorySource.priority = 0;
            _victorySource.volume = 0f;
        }

        // Restart reloads the scene; go back to the normal music.
        void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            _victory = false;
            Muffled = false;
        }

        void UpdateVictory()
        {
            if (_victorySource == null) return;
            float step = VictoryCrossfade > 0f ? Time.unscaledDeltaTime / VictoryCrossfade : 1f;
            _victoryMix = Mathf.MoveTowards(_victoryMix, _victory ? 1f : 0f, step);
            _victorySource.volume = VictoryVolume * _victoryMix;
            if (!_victory && _victoryMix <= 0f && _victorySource.isPlaying) _victorySource.Stop();
        }

        // 0 normal, 1 full nightmare sound
        float _nightmare;

        void Update()
        {
            UpdateVictory();
            if (_source == null) return;
            // unscaled time: the pause menu sets timeScale to 0
            if (_fade < 1f && FadeInTime > 0f) _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / FadeInTime);
            else _fade = 1f;

            float step = MuffleTime > 0f ? Time.unscaledDeltaTime / MuffleTime : 1f;
            _muffle = Mathf.MoveTowards(_muffle, Muffled ? 1f : 0f, step);

            // slide the cutoff on a log scale so the change sounds even, not sudden at the end
            // nightmare mode eases in and out so flipping the switch does not click
            _nightmare = Mathf.MoveTowards(_nightmare, NightmareMode.Enabled ? 1f : 0f, Time.unscaledDeltaTime * 1.5f);
            _source.pitch = Mathf.Lerp(1f, NightmareMode.MusicPitch, _nightmare);

            // open cutoff gets duller in nightmare mode
            float openCutoff = Mathf.Lerp(OpenCutoff, NightmareMode.MusicCutoff, _nightmare);
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(openCutoff), Mathf.Log(Mathf.Max(MuffledCutoff, 10f)), _muffle));
            if (_lowPass != null) _lowPass.cutoffFrequency = cutoff;

            float chase = Mathf.Lerp(1f, ChaseVolume, ChaseNoise.Level);
            _source.volume = Volume * _fade * Mathf.Lerp(1f, MuffledVolume, _muffle) * chase * (1f - _victoryMix) * Mathf.Lerp(1f, NightmareMode.MusicVolume, _nightmare);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }
}
