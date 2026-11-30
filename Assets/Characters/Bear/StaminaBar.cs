using UnityEngine;
using UnityEngine.UI;

namespace ToyTroubles.Player
{
    // Small stamina bar at the bottom of the screen for the BearController's sprint.
    // BearController adds this by itself (ShowStaminaBar), so nothing needs to be set up in a scene.
    // Builds its own overlay canvas; shows while stamina is used, fades out once full again,
    // and hides while the bear is disabled (intro, pause).
    [RequireComponent(typeof(BearController))]
    public class StaminaBar : MonoBehaviour
    {
        public Vector2 Size = new Vector2(260f, 10f);
        public float BottomMargin = 56f;
        public Color FillColor = new Color(1f, 0.93f, 0.78f, 1f);
        public Color ExhaustedColor = new Color(0.95f, 0.38f, 0.32f, 1f);
        public Color BackgroundColor = new Color(0f, 0f, 0f, 0.45f);
        [Tooltip("Seconds the full bar stays up before fading")]
        public float HideDelay = 0.6f;
        public float FadeSpeed = 4f;

        BearController _bear;
        GameObject _canvasObject;
        CanvasGroup _group;
        RectTransform _fill;
        Image _fillImage;
        float _fullSince;

        void Start()
        {
            _bear = GetComponent<BearController>();
            Build();
        }

        void Build()
        {
            _canvasObject = new GameObject("StaminaBarCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = _canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = _canvasObject.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var back = NewImage("Background", _canvasObject.transform, BackgroundColor);
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0.5f, 0f);
            back.sizeDelta = Size;
            back.anchoredPosition = new Vector2(0f, BottomMargin);

            _fill = NewImage("Fill", back, FillColor);
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = Vector2.one;
            _fill.offsetMin = _fill.offsetMax = Vector2.zero;
            _fillImage = _fill.GetComponent<Image>();
        }

        static RectTransform NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        void Update()
        {
            if (_group == null || _bear == null) return;

            float s = _bear.Stamina01;
            _fill.anchorMax = new Vector2(s, 1f);
            _fillImage.color = _bear.Exhausted ? ExhaustedColor : FillColor;

            if (s < 0.999f) _fullSince = Time.unscaledTime;
            bool show = _bear.isActiveAndEnabled && _bear.UseStamina
                        && Time.unscaledTime - _fullSince < HideDelay;
            _group.alpha = Mathf.MoveTowards(_group.alpha, show ? 1f : 0f, FadeSpeed * Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            if (_canvasObject != null) Destroy(_canvasObject);
        }
    }
}
