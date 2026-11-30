using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ToyTroubles.Polish
{
    // Fades to black before a scene change and back in after, instead of hard cuts.
    // Lives across scenes and makes itself, nothing to place. Use ScreenFader.Load(...) instead of
    // SceneManager.LoadScene(...) to get the fade out; every scene fades in either way.
    public class ScreenFader : MonoBehaviour
    {
        public static float FadeOutTime = 0.35f;
        public static float FadeInTime = 0.6f;

        static ScreenFader _instance;
        Image _black;
        bool _loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("ScreenFader");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ScreenFader>();
        }

        public static void Load(string sceneName) => Begin(() => SceneManager.LoadScene(sceneName));
        public static void Load(int buildIndex) => Begin(() => SceneManager.LoadScene(buildIndex));

        static void Begin(System.Action load)
        {
            // the game stays frozen behind the fade; time runs again once the next scene loads
            System.Action go = () => { Time.timeScale = 1f; load(); };
            if (_instance == null) { go(); return; }
            if (_instance._loading) return; // already on its way, ignore double presses
            _instance.StartCoroutine(_instance.FadeOutThenLoad(go));
        }

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000; // over every other UI
            var img = new GameObject("Black").AddComponent<Image>();
            img.transform.SetParent(transform, false);
            img.color = Color.black;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _black = img;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // a new scene starts black and fades in (Update does the fading, so it never sticks black)
        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            _loading = false;
            _pendingLoad = null;
            SetAlpha(1f);
        }

        System.Action _pendingLoad;

        IEnumerator FadeOutThenLoad(System.Action load)
        {
            _loading = true;
            _pendingLoad = load;
            yield break;
        }

        // unscaled time: the pause and end screens set timeScale to 0
        void Update()
        {
            float a = _black.color.a;
            if (_loading)
            {
                a = Mathf.MoveTowards(a, 1f, Time.unscaledDeltaTime / FadeOutTime);
                SetAlpha(a);
                if (a >= 1f && _pendingLoad != null)
                {
                    var load = _pendingLoad;
                    _pendingLoad = null;
                    _loading = false; // the load happens at the end of this frame; the new scene then fades in
                    load();
                }
            }
            else if (a > 0f)
            {
                // the first frames of a scene can take a long time; cap the step so the fade is still seen
                float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                SetAlpha(Mathf.MoveTowards(a, 0f, dt / FadeInTime));
            }
            _black.enabled = _black.color.a > 0.001f;
        }

        void SetAlpha(float a)
        {
            var c = _black.color; c.a = a; _black.color = c;
        }
    }
}
