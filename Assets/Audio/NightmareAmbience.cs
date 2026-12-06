using UnityEngine;

namespace ToyTroubles.Audio
{
    // dark ambience for nightmare mode, all made in code so there are no audio files
    // layers: low dissonant drone, wind, a warped music box that winds down, rare creaks, a faint high whine
    // starts itself and lives across scenes, fades in and out with the nightmare switch
    // quieter while paused or chased, silent once the round is over
    [RequireComponent(typeof(AudioSource))]
    public class NightmareAmbience : MonoBehaviour
    {
        // overall loudness
        [Range(0f, 1f)]
        public float Volume = 0.6f;

        // seconds to fade in or out when the switch flips
        public float FadeTime = 2.5f;

        // one struck music box note, phases keep the pitch exact on long notes
        private struct Note
        {
            public bool active;
            public float inc1;
            public float inc2;
            public float inc3;
            public float ph1;
            public float ph2;
            public float ph3;
            public float time;
            public float pan;
        }

        // music box pitches in Hz, high to low, close neighbours clash on purpose
        private static readonly float[] NoteFreqs = { 740f, 698.5f, 622.3f, 587.3f, 523.3f, 466.2f, 440f };

        // drone pitches in Hz, a close pair beats and a minor second grinds
        private static readonly float[] DroneFreqs = { 55f, 55.6f, 82.1f, 58.27f, 110.4f };
        private static readonly float[] DroneGains = { 1f, 0.8f, 0.45f, 0.3f, 0.12f };

        // main thread values
        private AudioSource _source;
        private int _sampleRate;
        private float _level;
        private float _duck = 1f;

        // read on the audio thread
        private volatile float _amp;
        private volatile float _windCoef;

        // audio thread state
        private System.Random _rng = new System.Random();
        private float _curAmp;
        private float[] _dronePh = new float[5];
        private float _slowPh;
        private float _gustPh;
        private float _windCutPh;
        private float _wind;
        private float _whinePh;
        private float _vibPh;
        private float _whineEnvPh;
        private Note[] _notes = new Note[6];
        private int _nextNoteIn;
        private int _burstLeft;
        private int _burstIndex;
        private int _burstStep;
        private int _creakTime;
        private int _creakLength;
        private int _nextCreakIn;
        private float _creakPh;
        private float _creakVib;

        // make the object once, it stays across scenes
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<NightmareAmbience>() != null)
            {
                return;
            }

            GameObject holder = new GameObject("NightmareAmbience");
            DontDestroyOnLoad(holder);
            holder.AddComponent<NightmareAmbience>();
        }

        void Start()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            _nextNoteIn = _sampleRate * 3;
            _nextCreakIn = _sampleRate * 8;

            // a silent looping clip keeps the source running, the sound is added in OnAudioFilterRead
            _source = GetComponent<AudioSource>();
            _source.clip = AudioClip.Create("NightmareAmbienceCarrier", _sampleRate, 1, _sampleRate, false);
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.priority = 1;
            _source.volume = 1f;
            _source.Play();
        }

        void Update()
        {
            // unscaled so it still fades while paused
            float dt = Time.unscaledDeltaTime;
            float target = NightmareMode.Enabled ? 1f : 0f;
            _level = Mathf.MoveTowards(_level, target, dt / Mathf.Max(FadeTime, 0.01f));

            // quieter while paused, silent when the round ends, lower while a chase noise is playing
            float duck = 1f;
            if (Time.timeScale == 0f)
            {
                duck = 0.35f;
            }

            if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing)
            {
                duck = 0f;
            }

            duck = duck * Mathf.Lerp(1f, 0.35f, ChaseNoise.Level);
            _duck = Mathf.Lerp(_duck, duck, 1f - Mathf.Exp(-3f * dt));

            // squared so the start is a creep
            _amp = Volume * _level * _level * _duck;

            // wind brightness drifts slowly, set once per frame
            float cutoff = 450f + 350f * Mathf.Sin(_windCutPh);
            _windCoef = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Mathf.Max(_sampleRate, 1));
        }

        // random float in a range, audio thread safe
        private float RandomRange(float min, float max)
        {
            return min + (float)_rng.NextDouble() * (max - min);
        }

        // starts one music box note
        private void StartNote(float freq)
        {
            for (int n = 0; n < _notes.Length; n++)
            {
                if (_notes[n].active)
                {
                    continue;
                }

                float twoPi = 2f * Mathf.PI;
                _notes[n].active = true;
                _notes[n].time = 0f;
                _notes[n].ph1 = 0f;
                _notes[n].ph2 = 0f;
                _notes[n].ph3 = 0f;

                // 1, 2.76 and 5.4 times the pitch sound like a small metal comb
                _notes[n].inc1 = twoPi * freq / _sampleRate;
                _notes[n].inc2 = twoPi * freq * 2.76f / _sampleRate;
                _notes[n].inc3 = twoPi * freq * 5.4f / _sampleRate;
                _notes[n].pan = RandomRange(-0.8f, 0.8f);
                return;
            }
        }

        // audio thread
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_sampleRate <= 0)
            {
                return;
            }

            float amp = _amp;

            // nothing to make while silent, but keep the amount smooth
            if (amp <= 0.0001f && _curAmp <= 0.0001f)
            {
                _curAmp = 0f;
                return;
            }

            float twoPi = 2f * Mathf.PI;
            float dt = 1f / _sampleRate;
            float windCoef = _windCoef;

            for (int i = 0; i < data.Length; i += channels)
            {
                _curAmp += (amp - _curAmp) * 0.0004f;

                // slow swell shared by the drone, gusts for the wind, whine comes and goes
                _slowPh += twoPi * 0.07f * dt;
                _gustPh += twoPi * 0.11f * dt;
                _windCutPh += twoPi * 0.05f * dt;
                _whineEnvPh += twoPi * 0.043f * dt;
                _vibPh += twoPi * 0.4f * dt;

                if (_slowPh > twoPi)
                {
                    _slowPh -= twoPi;
                }

                if (_gustPh > twoPi)
                {
                    _gustPh -= twoPi;
                }

                if (_windCutPh > twoPi)
                {
                    _windCutPh -= twoPi;
                }

                if (_whineEnvPh > twoPi)
                {
                    _whineEnvPh -= twoPi;
                }

                if (_vibPh > twoPi)
                {
                    _vibPh -= twoPi;
                }

                // drone, five low tones
                float drone = 0f;
                for (int k = 0; k < _dronePh.Length; k++)
                {
                    _dronePh[k] += twoPi * DroneFreqs[k] * dt;
                    if (_dronePh[k] > twoPi)
                    {
                        _dronePh[k] -= twoPi;
                    }

                    drone += Mathf.Sin(_dronePh[k]) * DroneGains[k];
                }

                drone = drone * 0.22f * (0.65f + 0.35f * Mathf.Sin(_slowPh));

                // wind, noise through a moving low pass with gusts
                float white = (float)(_rng.NextDouble() * 2.0 - 1.0);
                _wind += windCoef * (white - _wind);
                // kept very quiet, louder sounded like a computer fan
                float wind = _wind * 0.15f * (0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(_gustPh)));

                // thin high whine that fades in and out and wavers
                _whinePh += twoPi * (1480f + 30f * Mathf.Sin(_vibPh)) * dt;
                if (_whinePh > twoPi)
                {
                    _whinePh -= twoPi;
                }

                float whineEnv = Mathf.Max(0f, Mathf.Sin(_whineEnvPh));
                float whine = Mathf.Sin(_whinePh) * whineEnv * whineEnv * whineEnv * 0.018f;

                // creak, a slow falling groan, now and then
                float creak = 0f;
                _nextCreakIn--;
                if (_creakLength == 0 && _nextCreakIn <= 0)
                {
                    _creakLength = Mathf.RoundToInt(RandomRange(0.9f, 1.6f) * _sampleRate);
                    _creakTime = 0;
                    _nextCreakIn = Mathf.RoundToInt(RandomRange(14f, 30f) * _sampleRate);
                }

                if (_creakLength > 0)
                {
                    float p = (float)_creakTime / _creakLength;
                    _creakVib += twoPi * 9f * dt;
                    float freq = Mathf.Lerp(140f, 72f, p) + 6f * Mathf.Sin(_creakVib);
                    _creakPh += twoPi * freq * dt;
                    if (_creakPh > twoPi)
                    {
                        _creakPh -= twoPi;
                    }

                    float env = Mathf.Sin(Mathf.PI * p);
                    float tone = Mathf.Sin(_creakPh) + 0.5f * Mathf.Sin(_creakPh * 2f) + 0.33f * Mathf.Sin(_creakPh * 3f);
                    creak = tone * env * env * 0.09f * (0.6f + 0.4f * Mathf.Sin(_creakPh * 0.37f));
                    _creakTime++;
                    if (_creakTime >= _creakLength)
                    {
                        _creakLength = 0;
                    }
                }

                // music box, single notes now and then, sometimes a short run that winds down and goes flat
                _nextNoteIn--;
                if (_nextNoteIn <= 0)
                {
                    if (_burstLeft > 0)
                    {
                        _burstLeft--;
                        _burstIndex = Mathf.Min(_burstIndex + 1, NoteFreqs.Length - 1);
                        _burstStep++;
                        StartNote(NoteFreqs[_burstIndex] * Mathf.Pow(0.985f, _burstStep));
                        _nextNoteIn = Mathf.RoundToInt(RandomRange(0.45f, 0.75f) * _sampleRate * (1f + 0.12f * _burstStep));
                    }
                    else
                    {
                        _burstIndex = _rng.Next(0, 4);
                        _burstStep = 0;
                        StartNote(NoteFreqs[_burstIndex]);
                        _nextNoteIn = Mathf.RoundToInt(RandomRange(2.5f, 8f) * _sampleRate);

                        // two in five become a run of 2 to 4 more notes
                        if (_rng.NextDouble() < 0.4)
                        {
                            _burstLeft = _rng.Next(2, 5);
                            _nextNoteIn = Mathf.RoundToInt(0.55f * _sampleRate);
                        }
                    }
                }

                float left = 0f;
                float right = 0f;
                for (int n = 0; n < _notes.Length; n++)
                {
                    if (!_notes[n].active)
                    {
                        continue;
                    }

                    _notes[n].time += dt;
                    _notes[n].ph1 += _notes[n].inc1;
                    _notes[n].ph2 += _notes[n].inc2;
                    _notes[n].ph3 += _notes[n].inc3;
                    if (_notes[n].ph1 > twoPi)
                    {
                        _notes[n].ph1 -= twoPi;
                    }

                    if (_notes[n].ph2 > twoPi)
                    {
                        _notes[n].ph2 -= twoPi;
                    }

                    if (_notes[n].ph3 > twoPi)
                    {
                        _notes[n].ph3 -= twoPi;
                    }

                    float decay = Mathf.Exp(-_notes[n].time * 2.6f);
                    if (decay < 0.002f)
                    {
                        _notes[n].active = false;
                        continue;
                    }

                    float voice = (Mathf.Sin(_notes[n].ph1) + 0.35f * Mathf.Sin(_notes[n].ph2) + 0.12f * Mathf.Sin(_notes[n].ph3)) * decay * 0.2f;
                    left += voice * (1f - _notes[n].pan) * 0.7f;
                    right += voice * (1f + _notes[n].pan) * 0.7f;
                }

                // mix, then squeeze peaks softly so nothing clips
                float bed = (drone + wind * 0.5f + whine + creak) * _curAmp;
                float outLeft = bed + left * _curAmp;
                float outRight = bed + right * _curAmp;
                outLeft = outLeft / (1f + Mathf.Abs(outLeft));
                outRight = outRight / (1f + Mathf.Abs(outRight));

                if (channels >= 2)
                {
                    data[i] += outLeft;
                    data[i + 1] += outRight;
                    for (int c = 2; c < channels; c++)
                    {
                        data[i + c] += (outLeft + outRight) * 0.5f;
                    }
                }
                else
                {
                    data[i] += (outLeft + outRight) * 0.5f;
                }
            }
        }
    }
}
