using System.Collections.Generic;
using UnityEngine;

namespace ToyTroubles.Polish
{
    // Soft shafts of sunlight with floating dust coming in through every window the sun shines into.
    // Starts itself in any scene with a "House/Windows" group, nothing to place. The bright patches on
    // the floor come from the scene's own Sun light; this adds the visible beam and dust in the air.
    public class SunBeams : MonoBehaviour
    {
        [Tooltip("Beam color; alpha is how strong the beam is at the window")]
        public Color beamColor = new Color(1f, 0.88f, 0.65f, 0.11f);
        [Tooltip("Dust specks per window")]
        public int dustPerWindow = 35;
        public Color dustColor = new Color(1f, 0.93f, 0.78f, 0.7f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => CreateIfNeeded();
            CreateIfNeeded();
        }

        static void CreateIfNeeded()
        {
            if (FindAnyObjectByType<SunBeams>() != null) return;
            if (GameObject.Find("House/Windows") == null) return;
            // no sunshine at night
            if (NightmareMode.Enabled) return;
            new GameObject("SunBeams").AddComponent<SunBeams>();
        }

        void Start()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
            if (sun == null) return;
            Vector3 dir = sun.transform.forward;
            if (dir.y > -0.05f) return; // sun at or below the horizon

            var floors = new List<Bounds>();
            var floorRoot = GameObject.Find("House/Floors");
            if (floorRoot != null)
                foreach (var r in floorRoot.GetComponentsInChildren<Renderer>()) floors.Add(r.bounds);

            var beamMat = PolishUtil.SeeThrough(PolishUtil.SoftBand, "SunBeam");
            var dustMat = PolishUtil.SeeThrough(PolishUtil.SoftDot, "SunDust");

            foreach (Transform win in GameObject.Find("House/Windows").transform)
            {
                Transform glass = win.Find("Glass");
                if (glass == null || !glass.gameObject.activeInHierarchy) continue;
                var gr = glass.GetComponent<Renderer>();
                if (gr == null) continue;
                Bounds g = gr.bounds;

                // the glass is thin along x or z; find which way light passes through it
                bool alongX = g.size.x < g.size.z;
                Vector3 normal = alongX ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(normal, dir) < 0f) normal = -normal; // the side the light goes into
                if (Vector3.Dot(normal, dir) < 0.1f) continue;        // sun skims along the wall

                // only windows where the light lands inside the house
                Vector3 inside = g.center + normal * 1.2f;
                bool overFloor = floors.Count == 0;
                foreach (var f in floors)
                    if (inside.x > f.min.x && inside.x < f.max.x && inside.z > f.min.z && inside.z < f.max.z) { overFloor = true; break; }
                if (!overFloor) continue;

                BuildBeam(win, g, alongX, dir, beamMat, dustMat);
            }
        }

        void BuildBeam(Transform win, Bounds g, bool alongX, Vector3 dir, Material beamMat, Material dustMat)
        {
            // window corners, just inside the glass
            Vector3 c = g.center + (alongX ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z))) * 0.25f;
            Vector3 side = alongX ? new Vector3(0, 0, g.extents.z) : new Vector3(g.extents.x, 0, 0);
            Vector3 up = new Vector3(0, g.extents.y, 0);
            // shrink a touch so the beam sits inside the frame
            side *= 0.92f; up *= 0.92f;
            Vector3[] near = { c - side - up, c + side - up, c + side + up, c - side + up };

            // each corner travels with the sunlight until it hits something (floor, wall, furniture)
            var far = new Vector3[4];
            float avgLen = 0f;
            for (int i = 0; i < 4; i++)
            {
                float maxLen = near[i].y / -dir.y; // reaches floor height
                float len = Physics.Raycast(near[i], dir, out RaycastHit hit, maxLen, ~0, QueryTriggerInteraction.Ignore)
                    ? hit.distance : maxLen;
                far[i] = near[i] + dir * len;
                avgLen += len / 4f;
            }

            var go = new GameObject("SunBeam " + win.name);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "SunBeam" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            Color nearCol = beamColor, farCol = new Color(beamColor.r, beamColor.g, beamColor.b, 0f);
            // four long faces of the light shaft
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, b = verts.Count;
                verts.Add(near[i]); verts.Add(near[j]); verts.Add(far[j]); verts.Add(far[i]);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                cols.Add(nearCol); cols.Add(nearCol); cols.Add(farCol); cols.Add(farCol);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = beamMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // dust drifting inside the shaft
            var dust = new GameObject("Dust");
            dust.transform.SetParent(go.transform, false);
            Vector3 centre = (near[0] + near[2]) * 0.5f + dir * avgLen * 0.5f;
            dust.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(dir, Vector3.up));
            var ps = dust.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = dustColor;
            main.maxParticles = dustPerWindow;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true; // keeps drifting on the pause screen
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = dustPerWindow / 7f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            float w = (alongX ? g.size.z : g.size.x) * 0.8f;
            shape.scale = new Vector3(w, g.size.y * 0.8f, avgLen * 0.8f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.03f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = dust.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = dustMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
        }
    }
}
