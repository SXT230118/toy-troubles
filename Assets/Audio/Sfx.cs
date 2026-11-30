using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ToyTroubles.Audio
{
    // Game sound effects. Call Sfx.Play(Sfx.Jump) etc. from anywhere; it starts itself, nothing to place.
    //
    // Every sound is synthesized in code so the game has sound right away. To use a real recording instead,
    // drop a file named after the sound into Assets/Audio/Resources/Sfx/ (for example Sfx/jump.wav or
    // Sfx/pickup.mp3) and it's used automatically.
    //
    // Menu buttons click on press and tick when the controller moves between them, in every scene.
    public class Sfx : MonoBehaviour
    {
        public const string Jump = "jump";
        public const string Land = "land";
        public const string Pickup = "pickup";
        public const string Bank = "bank";
        public const string Caught = "caught";
        public const string Lose = "lose";
        public const string Click = "click";
        public const string Navigate = "navigate";

        [Range(0f, 1f)] public float Volume = 0.8f;

        static Sfx _instance;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        AudioSource[] _voices;
        int _next;
        GameObject _lastSelected;

        // volume 0..1 on top of the overall Volume; pitch 1 = normal
        public static void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (_instance == null) return;
            _instance.PlayInternal(name, volume, pitch);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("Sfx");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<Sfx>();
        }

        void Awake()
        {
            _voices = new AudioSource[8];
            for (int i = 0; i < _voices.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                _voices[i] = s;
            }
            SceneManager.sceneLoaded += (s, m) => HookButtons();
        }

        // the scene open when Play is pressed doesn't always send sceneLoaded in the editor
        void Start() => HookButtons();

        void PlayInternal(string name, float volume, float pitch)
        {
            // the same sound can't stack up within a couple of frames
            if (_lastPlayed.TryGetValue(name, out float last) && Time.unscaledTime - last < 0.04f) return;
            _lastPlayed[name] = Time.unscaledTime;

            AudioClip clip = Get(name);
            if (clip == null) return;
            var src = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, Volume * volume);
        }

        AudioClip Get(string name)
        {
            if (_clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Sfx/" + name);
            if (c == null) c = Synth(name);
            _clips[name] = c;
            return c;
        }

        // ---------- menu buttons ----------

        // every Button in the newly loaded scene clicks when pressed (hidden ones too, like the pause menu's)
        void HookButtons()
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
            {
                if (!b.gameObject.scene.IsValid() || b.GetComponent<SfxHooked>() != null) continue;
                b.gameObject.AddComponent<SfxHooked>();
                b.onClick.AddListener(() => Play(Click));
            }
        }

        // a tick when the controller / keys move the selection
        void Update()
        {
            var es = EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            if (sel != null && _lastSelected != null && sel != _lastSelected && sel.activeInHierarchy)
                Play(Navigate, 0.6f);
            _lastSelected = sel;
        }

        // marks a button that already has the click sound
        class SfxHooked : MonoBehaviour { }

        // ---------- synthesized sounds ----------

        const int Rate = 44100;

        static AudioClip Synth(string name)
        {
            float[] d;
            switch (name)
            {
                case Jump: d = SynthJump(); break;
                case Land: d = SynthLand(); break;
                case Pickup: d = SynthNotes(new[] { 1318.5f, 1975.5f }, 0.07f, 0.5f, 9f, 0.32f); break;
                case Bank: d = SynthNotes(new[] { 523.3f, 659.3f, 784f, 1046.5f, 1568f }, 0.075f, 1.0f, 5f, 0.26f); break;
                case Caught: d = SynthCaught(); break;
                case Lose: d = SynthNotes(new[] { 392f, 329.6f, 261.6f }, 0.22f, 1.1f, 3.5f, 0.3f, triangle: true); break;
                case Click: d = SynthClick(1800f, 0.045f, 0.45f); break;
                case Navigate: d = SynthClick(1200f, 0.03f, 0.3f); break;
                default: Debug.LogWarning("Sfx: no sound called " + name); return null;
            }
            var clip = AudioClip.Create("sfx_" + name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        // springy rising boing
        static float[] SynthJump()
        {
            float dur = 0.2f; var d = new float[(int)(dur * Rate)];
            double ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / dur;
                float f = 260f + 560f * Mathf.Pow(k, 0.6f);
                ph += 2 * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t / 0.005f) * (1f - k) * (1f - k);
                d[i] = (Mathf.Sin((float)ph) + 0.25f * Mathf.Sin((float)ph * 2f)) * env * 0.35f;
            }
            return d;
        }

        // soft cushioned thud
        static float[] SynthLand()
        {
            float dur = 0.16f; var d = new float[(int)(dur * Rate)];
            double ph = 0; float lp = 0f; var rnd = new System.Random(3);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(150f, 55f, t / dur);
                ph += 2 * Mathf.PI * f / Rate;
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.08f; // muffled, like fluff on carpet
                d[i] = Mathf.Sin((float)ph) * Mathf.Exp(-t * 28f) * 0.55f + lp * Mathf.Exp(-t * 45f) * 0.9f;
            }
            return d;
        }

        // bell-like notes one after another
        static float[] SynthNotes(float[] freqs, float gap, float dur, float decay, float amp, bool triangle = false)
        {
            var d = new float[(int)(dur * Rate)];
            for (int n = 0; n < freqs.Length; n++)
            {
                int start = (int)(n * gap * Rate);
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float x = 2f * Mathf.PI * freqs[n] * t;
                    float wave = triangle
                        ? Mathf.Asin(Mathf.Sin(x)) * 0.64f + 0.15f * Mathf.Sin(x * 2f)
                        : Mathf.Sin(x) + 0.35f * Mathf.Sin(x * 2f) * Mathf.Exp(-t * 6f) + 0.12f * Mathf.Sin(x * 3f) * Mathf.Exp(-t * 12f);
                    float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * decay);
                    d[i] += wave * env * amp;
                }
            }
            Soften(d, 0.02f);
            return d;
        }

        // sad wobbly "womp" falling in pitch, with a vacuum suck underneath
        static float[] SynthCaught()
        {
            float dur = 1.0f; var d = new float[(int)(dur * Rate)];
            double ph = 0; float lp = 0f; var rnd = new System.Random(7);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / dur;
                float f = Mathf.Lerp(330f, 90f, Mathf.Pow(k, 0.8f)) * (1f + 0.03f * Mathf.Sin(t * 2f * Mathf.PI * 7f));
                ph += 2 * Mathf.PI * f / Rate;
                float tone = Mathf.Asin(Mathf.Sin((float)ph)) * 0.64f;
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                lp += (noise - lp) * Mathf.Lerp(0.02f, 0.25f, Mathf.Min(1f, k * 3f)); // suck rises then fades
                float toneEnv = Mathf.Min(1f, t / 0.01f) * (1f - k);
                float suckEnv = Mathf.Sin(Mathf.Min(1f, k * 2.5f) * Mathf.PI) * 0.5f;
                d[i] = tone * toneEnv * 0.35f + lp * suckEnv * 0.6f;
            }
            return d;
        }

        // short wooden tick, like tapping a toy block
        static float[] SynthClick(float freq, float dur, float amp)
        {
            var d = new float[(int)(dur * Rate)];
            var rnd = new System.Random(11);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.8f + noise * 0.3f * Mathf.Exp(-t * 400f)) * Mathf.Exp(-t * 90f) * amp;
            }
            return d;
        }

        // fade the last part out so nothing ends with a pop
        static void Soften(float[] d, float tail)
        {
            int n = Mathf.Min(d.Length, (int)(tail * Rate));
            for (int i = 0; i < n; i++) d[d.Length - 1 - i] *= i / (float)n;
        }
    }
}
