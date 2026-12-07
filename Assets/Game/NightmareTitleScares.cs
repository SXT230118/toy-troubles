using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// extra scares on the nightmare title screen, added by NightmareTitleLook, nothing to place
// - red cat eyes open somewhere in the dark, blink, and close again
// - an electric buzz plays while the lights flicker
// - a low boom and a falling music box note when nightmare mode is switched on
// - the title bear turns its head toward the eyes or the shadow
// - a cat shaped shadow walks across the back wall now and then
// the room is built hundreds of units big, so spots are picked on screen and pushed out onto the room behind them
// all sounds are made in code, there are no audio files
public class NightmareTitleScares : MonoBehaviour
{
    [Header("Eyes in the dark")]
    public Color EyeColor = new Color(1f, 0.12f, 0.05f, 1f);
    // seconds between sightings, picked at random in this range
    public Vector2 EyeGap = new Vector2(7f, 16f);
    // one eye's width as a fraction of its distance from the camera
    public float EyeSize = 0.014f;
    // screen spots the eyes can appear at, 0..1 from the bottom left, kept clear of the logo and the switch
    public Vector2[] EyeSpots =
    {
        new Vector2(0.10f, 0.30f), new Vector2(0.22f, 0.20f), new Vector2(0.07f, 0.55f),
        new Vector2(0.32f, 0.33f), new Vector2(0.18f, 0.45f), new Vector2(0.44f, 0.18f),
    };

    [Header("Sound")]
    [Range(0f, 1f)] public float BuzzVolume = 0.25f;
    [Range(0f, 1f)] public float StingVolume = 0.7f;

    [Header("Bear")]
    // most the bear's head turns, in degrees
    public float BearMaxTurn = 60f;
    // how fast the head follows, higher is snappier
    public float BearTurnSpeed = 2.5f;

    [Header("Shadow on the wall")]
    // seconds between crossings, picked at random in this range
    public Vector2 ShadowGap = new Vector2(18f, 30f);
    // seconds to cross the screen
    public float ShadowSeconds = 5f;
    // height of the walk line, 0 bottom to 1 top
    public float ShadowHeight = 0.5f;
    // shadow width as a fraction of the screen width
    public float ShadowSize = 0.22f;
    [Range(0f, 1f)] public float ShadowAlpha = 0.65f;

    private NightmareTitleLook _look;
    private Camera _cam;
    private readonly List<Renderer> _surfaces = new List<Renderer>();
    private Bounds _wall;
    private bool _hasWall;
    private Material _spriteMat;
    private readonly List<Object> _made = new List<Object>();

    // eyes
    private Transform _eyes;
    private Transform[] _eyeShapes;
    private float _eyeOpen;
    private bool _eyesOut;

    // bear
    private Transform _bearHead;
    private float _bearWeight;
    private Vector3 _bearTarget;

    // shadow
    private SpriteRenderer _shadow;
    private bool _shadowOut;

    // sound
    private AudioSource _buzz;
    private AudioSource _sting;
    private AudioClip _stingClip;
    private bool _wasOn;

    void Start()
    {
        _look = GetComponent<NightmareTitleLook>();
        _cam = Camera.main;
        _wasOn = NightmareMode.Enabled;

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            _spriteMat = new Material(spriteShader);
            _made.Add(_spriteMat);
        }

        FindBear();
        GatherSurfaces();
        MakeEyes();
        MakeShadow();
        MakeSounds();

        StartCoroutine(EyesLoop());
        StartCoroutine(ShadowLoop());
    }

    void OnDestroy()
    {
        foreach (Object made in _made)
        {
            if (made != null) Destroy(made);
        }
    }

    private float Blend => _look != null ? _look.Blend : 0f;
    private bool FullyOn => Blend >= 0.99f;

    // ---------- setup ----------

    private void FindBear()
    {
        IdleCycler idle = FindAnyObjectByType<IdleCycler>();
        if (idle == null)
        {
            return;
        }

        foreach (Transform t in idle.GetComponentsInChildren<Transform>())
        {
            if (t.name.ToLower() == "head")
            {
                _bearHead = t;
                break;
            }
        }
    }

    // everything in the title room the eyes and shadow can sit on, the bear left out so nothing lands on it
    private void GatherSurfaces()
    {
        Scene title = SceneManager.GetActiveScene();
        Transform bear = _bearHead != null ? _bearHead.root : null;
        foreach (Renderer part in FindObjectsByType<Renderer>())
        {
            if (part.gameObject.scene != title || part is ParticleSystemRenderer)
            {
                continue;
            }

            if (bear != null && part.transform.IsChildOf(bear))
            {
                continue;
            }

            _surfaces.Add(part);
        }

        // back wall, the farthest thing straight ahead
        if (_cam == null)
        {
            return;
        }

        Ray ahead = _cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float far = 0f;
        foreach (Renderer part in _surfaces)
        {
            if (part.bounds.IntersectRay(ahead, out float d) && d > far)
            {
                far = d;
                _wall = part.bounds;
                _hasWall = true;
            }
        }
    }

    // nearest room surface along a ray, falls back to the room distance
    private float SurfaceDistance(Ray ray)
    {
        float best = float.MaxValue;
        foreach (Renderer part in _surfaces)
        {
            if (part != null && part.bounds.IntersectRay(ray, out float d) && d > 0.01f && d < best)
            {
                best = d;
            }
        }

        return best < float.MaxValue ? best : (_look != null ? _look.RoomDistance : 20f);
    }

    private SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, Color color, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (_spriteMat != null) sr.sharedMaterial = _spriteMat;
        return sr;
    }

    private Sprite MakeSpriteAsset(Texture2D tex)
    {
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        // one unit wide, so the transform scale is the world width
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        _made.Add(tex);
        _made.Add(sprite);
        return sprite;
    }

    // ---------- 1. eyes ----------

    private void MakeEyes()
    {
        Sprite eye = MakeSpriteAsset(EyeTexture());
        Sprite halo = MakeSpriteAsset(HaloTexture());

        _eyes = new GameObject("NightmareTitleEyes").transform;
        _eyes.SetParent(transform, false);
        _eyeShapes = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            Transform holder = new GameObject(i == 0 ? "Left" : "Right").transform;
            holder.SetParent(_eyes, false);
            // eyes sit 1.7 eye widths apart, tilted in a little like a glare
            holder.localPosition = new Vector3(i == 0 ? -0.85f : 0.85f, 0f, 0f);
            holder.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -10f : 10f);

            SpriteRenderer glow = MakeSprite("Glow", holder, halo, new Color(EyeColor.r, EyeColor.g, EyeColor.b, 0.35f), 0);
            glow.transform.localScale = new Vector3(3f, 3f, 1f);
            MakeSprite("Eye", holder, eye, EyeColor, 1);
            _eyeShapes[i] = holder;
        }

        _eyes.gameObject.SetActive(false);
    }

    // almond cat eye, white with a dark slit, tinted by the sprite color
    private static Texture2D EyeTexture()
    {
        const int w = 64;
        const int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float v = (y + 0.5f) / h * 2f - 1f;
                // pointed ends, round middle
                float edge = Mathf.Pow(Mathf.Max(0f, 1f - u * u), 0.75f);
                float inside = Mathf.Clamp01((edge - Mathf.Abs(v)) * 12f);
                // slit pupil, thin and tall
                float slit = Mathf.Clamp01((0.12f * edge - Mathf.Abs(u)) * 30f);
                float bright = Mathf.Lerp(1f, 0.15f, slit);
                tex.SetPixel(x, y, new Color(bright, bright, bright, inside));
            }
        }

        return tex;
    }

    // soft round glow
    private static Texture2D HaloTexture()
    {
        const int s = 64;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f;
                float dy = (y + 0.5f) / s * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }

        return tex;
    }

    private IEnumerator EyesLoop()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(EyeGap.x, EyeGap.y));
            if (!FullyOn || _shadowOut || _cam == null || EyeSpots.Length == 0)
            {
                continue;
            }

            // pick a spot and push it out onto the room
            Vector2 spot = EyeSpots[Random.Range(0, EyeSpots.Length)];
            Ray ray = _cam.ViewportPointToRay(new Vector3(spot.x, spot.y, 0f));
            float d = SurfaceDistance(ray) * 0.97f;
            _eyes.position = ray.GetPoint(d);
            _eyes.localScale = Vector3.one * (d * EyeSize);
            _bearTarget = _eyes.position;
            _eyesOut = true;
            _eyes.gameObject.SetActive(true);

            // open slowly, stare, blink, glance, stare, close
            yield return TweenEyes(0f, 1f, 0.6f);
            yield return new WaitForSecondsRealtime(Random.Range(1.2f, 2.5f));
            yield return TweenEyes(1f, 0f, 0.07f);
            yield return new WaitForSecondsRealtime(0.08f);
            yield return TweenEyes(0f, 1f, 0.1f);

            Vector3 start = _eyes.position;
            Vector3 glance = start + _cam.transform.right * (d * EyeSize * (Random.value < 0.5f ? -1.5f : 1.5f));
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                _eyes.position = Vector3.Lerp(start, glance, Mathf.SmoothStep(0f, 1f, t));
                _bearTarget = _eyes.position;
                yield return null;
            }

            yield return new WaitForSecondsRealtime(Random.Range(0.8f, 1.6f));
            yield return TweenEyes(1f, 0f, 0.15f);

            _eyes.gameObject.SetActive(false);
            _eyesOut = false;
        }
    }

    private IEnumerator TweenEyes(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(seconds, 0.01f))
        {
            _eyeOpen = Mathf.Lerp(from, to, t);
            yield return null;
        }

        _eyeOpen = to;
    }

    // ---------- 2 and 3. buzz and sting ----------

    private void MakeSounds()
    {
        _buzz = gameObject.AddComponent<AudioSource>();
        _buzz.clip = BuzzClip();
        _buzz.loop = true;
        _buzz.playOnAwake = false;
        _buzz.spatialBlend = 0f;
        _buzz.volume = 0f;
        _made.Add(_buzz.clip);

        _sting = gameObject.AddComponent<AudioSource>();
        _sting.playOnAwake = false;
        _sting.spatialBlend = 0f;
        _stingClip = StingClip();
        _made.Add(_stingClip);
    }

    // one second of failing bulb: a rough 120 Hz mains hum with random crackles, loops cleanly
    private static AudioClip BuzzClip()
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        float[] data = new float[rate];
        System.Random rng = new System.Random(7);
        float crackle = 0f;
        float smooth = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;
            float hum = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t)) * 0.25f + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.2f;
            smooth += (hum - smooth) * 0.2f;

            if (rng.NextDouble() < 0.0015) crackle = 1f;
            crackle *= 0.995f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * crackle;

            data[i] = smooth * 0.8f + noise * 0.6f;
        }

        AudioClip clip = AudioClip.Create("NightmareBuzz", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // four seconds: a deep falling boom with a thump, then three music box notes going flat
    private static AudioClip StingClip()
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        float[] data = new float[rate * 4];
        System.Random rng = new System.Random(3);
        float boomPhase = 0f;
        float thump = 0f;
        float[] noteStart = { 0.35f, 0.95f, 1.7f };
        float[] noteFreq = { 740f * 0.99f, 698.5f * 0.97f, 622.3f * 0.94f };
        float peak = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;

            // boom, pitch sinks from 85 Hz to 30 Hz
            float freq = 30f + 55f * Mathf.Exp(-t * 1.2f);
            boomPhase += 2f * Mathf.PI * freq / rate;
            float boom = Mathf.Sin(boomPhase) * Mathf.Exp(-t * 1.1f);

            // thump, low passed noise in the first moment
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            thump += (white - thump) * 0.05f;
            float hit = thump * Mathf.Exp(-t * 18f) * 3f;

            // music box notes, the metal comb partials
            float box = 0f;
            for (int n = 0; n < noteStart.Length; n++)
            {
                float nt = t - noteStart[n];
                if (nt < 0f) continue;
                float f = noteFreq[n];
                float decay = Mathf.Exp(-nt * 2.4f);
                box += (Mathf.Sin(2f * Mathf.PI * f * nt) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * nt)
                        + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 5.4f * nt)) * decay * 0.25f;
            }

            float s = boom * 0.9f + hit + box;
            data[i] = s;
            peak = Mathf.Max(peak, Mathf.Abs(s));
        }

        // normalise so nothing clips
        float gain = peak > 0f ? 0.9f / peak : 1f;
        for (int i = 0; i < data.Length; i++) data[i] *= gain;

        AudioClip clip = AudioClip.Create("NightmareSting", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void UpdateSounds()
    {
        // sting the moment the switch goes on, with a stutter of the lights
        bool on = NightmareMode.Enabled;
        if (on && !_wasOn)
        {
            _sting.PlayOneShot(_stingClip, StingVolume);
            if (_look != null) _look.ForceFlicker(0.7f);
        }

        _wasOn = on;

        // buzz follows the flicker, wavering
        bool flickering = _look != null && _look.Flickering;
        float target = flickering ? BuzzVolume * Random.Range(0.6f, 1f) : 0f;
        _buzz.volume = Mathf.MoveTowards(_buzz.volume, target, Time.unscaledDeltaTime * 4f);
        if (flickering && !_buzz.isPlaying)
        {
            _buzz.time = Random.Range(0f, 0.9f);
            _buzz.Play();
        }
        else if (!flickering && _buzz.isPlaying && _buzz.volume <= 0.001f)
        {
            _buzz.Stop();
        }
    }

    // ---------- 5. shadow ----------

    private void MakeShadow()
    {
        Sprite cat = MakeSpriteAsset(CatTexture());
        _shadow = MakeSprite("NightmareTitleShadow", transform, cat, new Color(0f, 0f, 0f, 0f), 0);
        _shadow.gameObject.SetActive(false);
    }

    // side view cat walking right, soft edged like a shadow
    private static Texture2D CatTexture()
    {
        const int w = 256;
        const int h = 128;
        float[] a = new float[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float v = (float)y / h;
                bool fill = false;

                // body
                float bx = (u - 0.5f) / 0.27f;
                float by = (v - 0.45f) / 0.14f;
                fill |= bx * bx + by * by < 1f;

                // head
                float hx = (u - 0.8f) / 0.085f;
                float hy = (v - 0.62f) / 0.17f;
                fill |= hx * hx + hy * hy < 1f;

                // ears, two triangles on top of the head
                fill |= InTriangle(u, v, 0.74f, 0.72f, 0.77f, 0.92f, 0.8f, 0.74f);
                fill |= InTriangle(u, v, 0.81f, 0.74f, 0.85f, 0.93f, 0.87f, 0.7f);

                // legs
                fill |= Box(u, v, 0.30f, 0.04f, 0.34f, 0.4f);
                fill |= Box(u, v, 0.38f, 0.04f, 0.42f, 0.4f);
                fill |= Box(u, v, 0.60f, 0.04f, 0.64f, 0.4f);
                fill |= Box(u, v, 0.67f, 0.04f, 0.71f, 0.4f);

                // tail, a thick curve up from the back
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    float tx = Mathf.Lerp(0.25f, 0.06f, t) + 0.05f * Mathf.Sin(t * 3f);
                    float ty = Mathf.Lerp(0.5f, 0.92f, t * t);
                    float dx = (u - tx) * w;
                    float dy = (v - ty) * h;
                    fill |= dx * dx + dy * dy < 36f;
                }

                a[y * w + x] = fill ? 1f : 0f;
            }
        }

        // two soft blur passes
        a = Blur(a, w, h);
        a = Blur(a, w, h);

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(1f, 1f, 1f, a[i]);
        tex.SetPixels(pixels);
        return tex;
    }

    private static bool Box(float u, float v, float x0, float y0, float x1, float y1)
    {
        return u >= x0 && u <= x1 && v >= y0 && v <= y1;
    }

    private static bool InTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    private static float[] Blur(float[] src, int w, int h)
    {
        float[] dst = new float[src.Length];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                int count = 0;
                for (int oy = -2; oy <= 2; oy++)
                {
                    for (int ox = -2; ox <= 2; ox++)
                    {
                        int sx = x + ox;
                        int sy = y + oy;
                        if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                        sum += src[sy * w + sx];
                        count++;
                    }
                }

                dst[y * w + x] = sum / count;
            }
        }

        return dst;
    }

    private IEnumerator ShadowLoop()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(ShadowGap.x, ShadowGap.y));
            if (!FullyOn || _eyesOut || _cam == null)
            {
                continue;
            }

            // walks either way, the lights stutter as it starts
            bool right = Random.value < 0.5f;
            if (_look != null) _look.ForceFlicker(0.4f);
            _shadowOut = true;
            _shadow.gameObject.SetActive(true);

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(ShadowSeconds, 0.5f))
            {
                if (!FullyOn) break;

                float x = right ? Mathf.Lerp(-0.2f, 1.2f, t) : Mathf.Lerp(1.2f, -0.2f, t);
                // a small bob in step with the walk
                float y = ShadowHeight + 0.008f * Mathf.Abs(Mathf.Sin(t * ShadowSeconds * 6f));
                Ray ray = _cam.ViewportPointToRay(new Vector3(x, y, 0f));
                float d = _hasWall && _wall.IntersectRay(ray, out float hit) ? hit : (_look != null ? _look.RoomDistance : 20f);
                d *= 0.995f;

                // world width that covers ShadowSize of the screen at this distance
                float screenWidth = 2f * d * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * _cam.aspect;
                float size = screenWidth * ShadowSize;
                _shadow.transform.position = ray.GetPoint(d);
                _shadow.transform.rotation = _cam.transform.rotation;
                _shadow.transform.localScale = new Vector3(right ? size : -size, size, size);

                // fades in and out at the screen edges
                float edge = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 6f);
                _shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * edge);
                _bearTarget = _shadow.transform.position;
                yield return null;
            }

            _shadow.gameObject.SetActive(false);
            _shadowOut = false;
        }
    }

    // ---------- per frame ----------

    void Update()
    {
        UpdateSounds();

        // eyes face the camera, shut at once if nightmare goes off
        if (_eyes != null && _eyes.gameObject.activeSelf && _cam != null)
        {
            _eyes.rotation = _cam.transform.rotation;
            float open = FullyOn ? _eyeOpen : 0f;
            foreach (Transform eye in _eyeShapes)
            {
                eye.localScale = new Vector3(1f, Mathf.Max(open, 0.001f), 1f);
            }
        }

        // the bear looks while something is out
        bool watching = FullyOn && (_eyesOut || _shadowOut);
        _bearWeight = Mathf.MoveTowards(_bearWeight, watching ? 1f : 0f, Time.unscaledDeltaTime * BearTurnSpeed * 0.5f);
    }

    // after the Animator, so the turn sits on top of the idle animation
    void LateUpdate()
    {
        if (_bearHead == null || _cam == null || _bearWeight <= 0.001f)
        {
            return;
        }

        // the title bear faces the camera, so turn from there toward the target, around the world up axis
        Vector3 toCam = _cam.transform.position - _bearHead.position;
        Vector3 toTarget = _bearTarget - _bearHead.position;
        toCam.y = 0f;
        toTarget.y = 0f;
        if (toCam.sqrMagnitude < 0.0001f || toTarget.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float angle = Mathf.Clamp(Vector3.SignedAngle(toCam, toTarget, Vector3.up), -BearMaxTurn, BearMaxTurn);
        float eased = Mathf.SmoothStep(0f, 1f, _bearWeight);
        _bearHead.rotation = Quaternion.AngleAxis(angle * eased, Vector3.up) * _bearHead.rotation;
    }
}
