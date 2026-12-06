using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToyTroubles.Audio
{
    // Dread while any roomba or cat is chasing the bear: a heartbeat that speeds up the longer the chase goes on,
    // and two slightly detuned low tones that beat against each other. All generated in code, no audio file.
    // The old rumble and hiss are still here but off, they sounded like a computer fan.
    // Starts itself in any scene that has a VacuumEnemy, so nothing needs to be placed in a scene.
    // Fades out while paused and once the game is won or lost.
    [RequireComponent(typeof(AudioSource))]
    public class ChaseNoise : MonoBehaviour
    {
        [Range(0f, 1f)] public float Volume = 0.35f;

        [Tooltip("Seconds to fade in when a chase starts")]
        public float FadeInTime = 0.6f;

        [Tooltip("Seconds to fade out when the chase ends")]
        public float FadeOutTime = 1.8f;

        [Header("Mix")]
        [Range(0f, 1f)] public float Rumble = 0f;
        [Range(0f, 1f)] public float Hiss = 0f;
        [Range(0f, 1f)] public float Drone = 0.3f;
        [Range(0f, 1f)] public float Heart = 0.7f;

        [Tooltip("Heartbeats per minute at the start of a chase and fully built up")]
        public Vector2 HeartRate = new Vector2(78f, 130f);

        [Tooltip("Hiss brightness at the start of a chase and fully built up, in Hz")]
        public Vector2 HissCutoff = new Vector2(350f, 2200f);

        [Tooltip("Seconds of chasing for the hiss to fully open up")]
        public float BuildUpTime = 4f;

        [Tooltip("Low tone pitch in Hz; the second tone sits a little above it so they beat")]
        public float DronePitch = 110f;
        public float DroneBeat = 2.7f;

        // 0 silent .. 1 full chase noise; BackgroundMusic reads this to turn itself down
        public static float Level => _instance != null ? _instance._mix : 0f;
        static ChaseNoise _instance;

        VacuumEnemy[] _enemies;
        CatEnemy[] _cats;
        AudioSource _source;
        float _mix;      // 0 silent .. 1 full chase, main thread
        float _build;    // 0 .. 1 how long this chase has gone on

        // read on the audio thread
        volatile float _amp;
        volatile float _hissCoef;
        volatile float _f1, _f2;
        volatile float _beatPeriod = 0.75f;
        float _beatT;
        int _sampleRate;
        System.Random _rng = new System.Random();
        float _brown, _hissState, _ph1, _ph2, _swellPh, _curAmp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SpawnIfNeeded();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => SpawnIfNeeded();

        static void SpawnIfNeeded()
        {
            if (FindAnyObjectByType<ChaseNoise>() != null) return;
            if (FindAnyObjectByType<VacuumEnemy>() == null && FindAnyObjectByType<CatEnemy>() == null) return;
            new GameObject("ChaseNoise").AddComponent<ChaseNoise>();
        }

        void Awake() => _instance = this;

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Start()
        {
            _enemies = FindObjectsByType<VacuumEnemy>();
            _cats = FindObjectsByType<CatEnemy>();
            _sampleRate = AudioSettings.outputSampleRate;

            // a silent looping clip keeps the source running; the sound is added in OnAudioFilterRead
            _source = GetComponent<AudioSource>();
            _source.clip = AudioClip.Create("ChaseNoiseCarrier", _sampleRate, 1, _sampleRate, false);
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.priority = 1;
            _source.volume = 1f;
            _source.Play();
        }

        void Update()
        {
            bool chased = false;
            if (_enemies != null)
                foreach (var e in _enemies)
                    if (e != null && e.IsChasing) { chased = true; break; }
            // a cat chase gets the same noise
            if (!chased && _cats != null)
                foreach (var c in _cats)
                    if (c != null && c.IsChasing) { chased = true; break; }

            // quiet while paused, and once the round is over
            if (Time.timeScale == 0f) chased = false;
            if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing) chased = false;

            float dt = Time.unscaledDeltaTime;
            float rate = chased ? 1f / Mathf.Max(FadeInTime, 0.01f) : 1f / Mathf.Max(FadeOutTime, 0.01f);
            _mix = Mathf.MoveTowards(_mix, chased ? 1f : 0f, rate * dt);
            _build = chased ? Mathf.Min(1f, _build + dt / Mathf.Max(BuildUpTime, 0.01f))
                            : Mathf.MoveTowards(_build, 0f, dt / Mathf.Max(FadeOutTime, 0.01f));

            // ease in so the start is a creep rather than a jump
            _amp = Volume * _mix * _mix;
            float cutoff = Mathf.Lerp(HissCutoff.x, HissCutoff.y, _build);
            _hissCoef = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Mathf.Max(_sampleRate, 1));
            // heartbeat speeds up as the chase builds
            _beatPeriod = 60f / Mathf.Lerp(HeartRate.x, HeartRate.y, _build);
            _f1 = DronePitch;
            _f2 = DronePitch + DroneBeat;
        }

        // one thump, soft attack and fast decay, a low tone with a higher one on top, zero before it starts
        static float Thump(float t)
        {
            if (t < 0f)
            {
                return 0f;
            }

            float twoPi = 2f * Mathf.PI;
            float env = Mathf.Exp(-t * 20f) * (1f - Mathf.Exp(-t * 400f));
            return env * (Mathf.Sin(twoPi * 80f * t) + 0.4f * Mathf.Sin(twoPi * 160f * t));
        }

        // audio thread
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_sampleRate <= 0) return;
            float twoPi = 2f * Mathf.PI;
            float inc1 = twoPi * _f1 / _sampleRate, inc2 = twoPi * _f2 / _sampleRate;
            float swellInc = twoPi * 0.35f / _sampleRate;
            float amp = _amp, hc = _hissCoef;
            float rumbleMix = Rumble, hissMix = Hiss, droneMix = Drone, heartMix = Heart;
            float period = Mathf.Max(_beatPeriod, 0.2f);
            float dt = 1f / _sampleRate;

            for (int i = 0; i < data.Length; i += channels)
            {
                float white = (float)(_rng.NextDouble() * 2.0 - 1.0);
                _brown = (_brown + 0.02f * white) / 1.02f;        // deep, motor-like rumble
                _hissState += hc * (white - _hissState);           // filtered hiss

                _ph1 += inc1; if (_ph1 > twoPi) _ph1 -= twoPi;
                _ph2 += inc2; if (_ph2 > twoPi) _ph2 -= twoPi;
                _swellPh += swellInc; if (_swellPh > twoPi) _swellPh -= twoPi;

                _curAmp += (amp - _curAmp) * 0.0005f;              // smooth, no clicks
                float swell = 0.8f + 0.2f * Mathf.Sin(_swellPh);

                // heartbeat, a strong thump then a softer one a moment later
                _beatT += dt;
                if (_beatT >= period)
                {
                    _beatT -= period;
                }

                float thump = Thump(_beatT) + 0.6f * Thump(_beatT - 0.2f);

                float s = (thump * heartMix * 1.2f
                           + _brown * 3.5f * rumbleMix
                           + _hissState * 1.5f * hissMix
                           + (Mathf.Sin(_ph1) + Mathf.Sin(_ph2)) * 0.5f * droneMix)
                          * _curAmp * swell;
                s = Mathf.Clamp(s, -1f, 1f);

                for (int c = 0; c < channels; c++) data[i + c] += s;
            }
        }
    }
}
