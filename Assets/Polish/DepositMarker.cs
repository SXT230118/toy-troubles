using UnityEngine;

namespace ToyTroubles.Polish
{
    // Bobbing, spinning yellow arrow over the toy drop-off (DepositZone), plus a soft glow on the floor
    // under it. Only shows while the bear is carrying toys. Starts itself for every DepositZone, nothing to place.
    public class DepositMarker : MonoBehaviour
    {
        public Color arrowColor = new Color(1f, 0.82f, 0.25f, 1f);
        public Color glowColor = new Color(1f, 0.85f, 0.35f, 0.45f);
        [Tooltip("Arrow height in metres")]
        public float arrowSize = 0.4f;
        [Tooltip("Gap between the top of the drop-off zone and the arrow tip")]
        public float hoverHeight = 0.25f;
        public float bobAmount = 0.08f;
        public float bobSpeed = 2.5f;
        public float spinSpeed = 90f;
        [Tooltip("Show even when the bear isn't carrying anything")]
        public bool alwaysShow = false;

        DepositZone _zone;
        Transform _arrow, _glow;
        Material _arrowMat, _glowMat;
        Vector3 _arrowBase;
        float _glowSize;
        float _shown; // 0 hidden, 1 fully shown

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => CreateIfNeeded();
            CreateIfNeeded();
        }

        static void CreateIfNeeded()
        {
            foreach (var zone in FindObjectsByType<DepositZone>())
            {
                if (zone.GetComponentInChildren<DepositMarker>() != null) continue;
                var go = new GameObject("Drop-off Marker");
                go.transform.SetParent(zone.transform, false);
                go.AddComponent<DepositMarker>()._zone = zone;
            }
        }

        void Start()
        {
            if (_zone == null) _zone = GetComponentInParent<DepositZone>();
            Bounds b = _zone.GetComponent<Collider>().bounds;

            _arrowMat = PolishUtil.SeeThrough(Texture2D.whiteTexture, "DropOffArrow");
            _arrow = new GameObject("Arrow").transform;
            _arrow.SetParent(transform, false);
            _arrow.gameObject.AddComponent<MeshFilter>().sharedMesh = ArrowMesh();
            var mr = _arrow.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _arrowMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrowBase = new Vector3(b.center.x, b.max.y + hoverHeight, b.center.z);
            _arrow.position = _arrowBase;
            _arrow.localScale = Vector3.one * arrowSize;

            // flat glow on the floor, lying under the zone
            _glowMat = PolishUtil.SeeThrough(PolishUtil.SoftDot, "DropOffGlow");
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "Floor Glow";
            _glow = glow.transform;
            _glow.SetParent(transform, false);
            _glow.SetPositionAndRotation(new Vector3(b.center.x, b.min.y + 0.01f, b.center.z), Quaternion.Euler(90f, 0f, 0f));
            _glowSize = Mathf.Max(b.size.x, b.size.z) * 1.1f;
            var gr = glow.GetComponent<Renderer>();
            gr.sharedMaterial = _glowMat;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;

            Apply(0f);
        }

        void Update()
        {
            var toys = CollectibleManager.Instance;
            bool playing = GameManager.Instance == null || GameManager.Instance.Current == GameManager.State.Playing;
            bool want = playing && (alwaysShow || (toys != null && toys.Carried > 0));
            _shown = Mathf.MoveTowards(_shown, want ? 1f : 0f, Time.deltaTime * 3f);
            Apply(_shown);
            if (_shown <= 0f) return;

            float t = Time.time;
            _arrow.position = _arrowBase + Vector3.up * (Mathf.Sin(t * bobSpeed) * bobAmount);
            _arrow.rotation = Quaternion.Euler(0f, t * spinSpeed, 0f);
            // pops in with a little overshoot
            float pop = _shown < 1f ? Mathf.Sin(_shown * Mathf.PI * 0.75f) / Mathf.Sin(Mathf.PI * 0.75f) : 1f;
            _arrow.localScale = Vector3.one * arrowSize * pop;
            float pulse = 1f + 0.08f * Mathf.Sin(t * bobSpeed * 1.3f);
            _glow.localScale = new Vector3(_glowSize * pulse, _glowSize * pulse, 1f);
        }

        void Apply(float k)
        {
            if (_arrow == null) return;
            _arrow.gameObject.SetActive(k > 0f);
            _glow.gameObject.SetActive(k > 0f);
            _arrowMat.color = new Color(1f, 1f, 1f, k);
            _glowMat.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * k);
        }

        // flat, chunky down-pointing arrow with some thickness; tip at the pivot, 1 unit tall.
        // Unlit and double-sided, shaded by vertex colour: faces bright, sides darker
        Mesh ArrowMesh()
        {
            Vector2[] o =
            {
                new Vector2(-0.17f, 1f), new Vector2(0.17f, 1f), new Vector2(0.17f, 0.48f),
                new Vector2(0.4f, 0.48f), new Vector2(0f, 0f), new Vector2(-0.4f, 0.48f), new Vector2(-0.17f, 0.48f)
            };
            const float half = 0.09f;
            Color face = arrowColor;
            Color side = new Color(arrowColor.r * 0.7f, arrowColor.g * 0.6f, arrowColor.b * 0.4f, 1f);
            var v = new System.Collections.Generic.List<Vector3>();
            var c = new System.Collections.Generic.List<Color>();
            var tri = new System.Collections.Generic.List<int>();

            foreach (float z in new[] { half, -half })
            {
                int b0 = v.Count;
                foreach (var p in o) { v.Add(new Vector3(p.x, p.y, z)); c.Add(face); }
                tri.AddRange(new[] { b0 + 0, b0 + 1, b0 + 2, b0 + 0, b0 + 2, b0 + 6, b0 + 5, b0 + 3, b0 + 4 });
            }
            for (int i = 0; i < o.Length; i++)
            {
                int j = (i + 1) % o.Length, b0 = v.Count;
                v.Add(new Vector3(o[i].x, o[i].y, half)); v.Add(new Vector3(o[j].x, o[j].y, half));
                v.Add(new Vector3(o[j].x, o[j].y, -half)); v.Add(new Vector3(o[i].x, o[i].y, -half));
                for (int k = 0; k < 4; k++) c.Add(side);
                tri.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
            }
            var m = new Mesh { name = "DropOffArrow" };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
