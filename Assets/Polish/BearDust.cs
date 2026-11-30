using UnityEngine;
using ToyTroubles.Player;

namespace ToyTroubles.Polish
{
    // Little dust puffs: a ring when the bear lands from a jump or fall, and small kicks behind
    // the feet while sprinting. BearController adds this by itself.
    [RequireComponent(typeof(BearController))]
    public class BearDust : MonoBehaviour
    {
        public Color dustColor = new Color(0.86f, 0.8f, 0.72f, 0.65f);
        [Tooltip("Puffs on landing after at least this long in the air")]
        public float minAirTime = 0.2f;
        [Tooltip("Seconds between sprint puffs")]
        public float sprintPuffEvery = 0.09f;

        BearController _bear;
        CharacterController _cc;
        ParticleSystem _ps;
        bool _wasGrounded = true;
        float _airTime, _fallSpeed, _nextSprintPuff;

        void Awake()
        {
            _bear = GetComponent<BearController>();
            _cc = GetComponent<CharacterController>();

            var go = new GameObject("Dust Puffs");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startColor = dustColor;
            main.gravityModifier = -0.02f; // drifts up a touch
            main.maxParticles = 120;
            var em = _ps.emission;
            em.enabled = false; // only Emit() calls
            var shape = _ps.shape;
            shape.enabled = false;
            var size = _ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));
            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var limit = _ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.02f;
            limit.dampen = 0.12f; // puffs slow down and hang
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = PolishUtil.SeeThrough(PolishUtil.SoftDot, "BearDust");
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            _ps.Play();
        }

        void LateUpdate()
        {
            if (Time.timeScale <= 0f) return;
            bool grounded = _bear.Grounded;
            Vector3 v = _cc != null ? _cc.velocity : Vector3.zero;

            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _fallSpeed = Mathf.Max(_fallSpeed, -v.y);
            }
            else if (!_wasGrounded)
            {
                if (_airTime >= minAirTime)
                {
                    float strength = Mathf.Clamp01(_fallSpeed / 3f);
                    Landing(strength);
                    ToyTroubles.Audio.Sfx.Play(ToyTroubles.Audio.Sfx.Land, Mathf.Lerp(0.15f, 0.35f, strength), Random.Range(0.92f, 1.06f));
                }
                _airTime = 0f;
                _fallSpeed = 0f;
            }
            _wasGrounded = grounded;

            // sprinting: faster than halfway between walk and run speed
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float runThreshold = (_bear.MoveSpeed + _bear.SprintSpeed) * 0.5f;
            if (grounded && flat.magnitude > runThreshold && Time.time >= _nextSprintPuff)
            {
                _nextSprintPuff = Time.time + sprintPuffEvery;
                Vector3 back = -flat.normalized;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, back) * Random.Range(-0.04f, 0.04f);
                    Emit(transform.position + back * 0.05f + side + Vector3.up * 0.02f,
                         back * Random.Range(0.08f, 0.2f) + Vector3.up * Random.Range(0.04f, 0.12f),
                         Random.Range(0.6f, 0.9f));
                }
            }
        }

        // ring of puffs pushed outward along the ground; harder landings make a bigger ring
        void Landing(float strength)
        {
            int n = Mathf.RoundToInt(Mathf.Lerp(8f, 16f, strength));
            float speed = Mathf.Lerp(0.25f, 0.55f, strength);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.5f) / n * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(transform.position + outward * 0.06f + Vector3.up * 0.02f,
                     outward * speed * Random.Range(0.7f, 1.2f) + Vector3.up * Random.Range(0.03f, 0.1f),
                     Mathf.Lerp(0.8f, 1.2f, strength));
            }
        }

        void Emit(Vector3 pos, Vector3 vel, float sizeMul)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = Random.Range(0.05f, 0.09f) * sizeMul,
                applyShapeToPosition = false
            };
            _ps.Emit(p, 1);
        }
    }
}
