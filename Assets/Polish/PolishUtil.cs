using UnityEngine;

namespace ToyTroubles.Polish
{
    // Shared bits for the runtime-made effects (sunbeams, dust): soft textures and a see-through material.
    // Sprites/Default is in the project's always-included shaders, so this also works in builds.
    public static class PolishUtil
    {
        static Texture2D _softDot;
        static Texture2D _softBand;

        // round dot that fades to clear at the edge, for dust and puffs
        public static Texture2D SoftDot
        {
            get
            {
                if (_softDot != null) return _softDot;
                const int n = 32;
                _softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    _softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
                _softDot.Apply();
                return _softDot;
            }
        }

        // clear at both sides, solid in the middle; u runs across a beam's face
        public static Texture2D SoftBand
        {
            get
            {
                if (_softBand != null) return _softBand;
                const int n = 64;
                _softBand = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftBand" };
                for (int x = 0; x < n; x++)
                {
                    float a = Mathf.Sin((x + 0.5f) / n * Mathf.PI);
                    _softBand.SetPixel(x, 0, new Color(1f, 1f, 1f, a * a));
                }
                _softBand.Apply();
                return _softBand;
            }
        }

        // alpha-blended, unlit, uses vertex / particle color
        public static Material SeeThrough(Texture2D tex, string name)
        {
            var shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name, mainTexture = tex };
            return m;
        }
    }
}
