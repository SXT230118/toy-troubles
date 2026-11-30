using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyTroubles.Polish
{
    // Win / lose screen in the same style as the pause menu: the toy-block play and home buttons and
    // the handwritten font, borrowed from the pause menu and timer already in the scene.
    // GameManager calls EndScreen.Show(...); it returns null if the art can't be found, and
    // GameManager then falls back to its plain screen.
    public class EndScreen : MonoBehaviour
    {
        static readonly Color Cream = new Color(0.98f, 0.92f, 0.89f, 1f);
        static readonly Color SelectedTint = new Color(1f, 0.82f, 0.45f, 1f);
        const float SelectedScale = 1.15f;
        const float InputDelay = 0.4f; // a held jump button can't press Play Again straight away

        Button _again, _home;
        RectTransform _content;
        TMP_Text _headline;
        float _shownAt;
        bool _pressed;

        public static EndScreen Show(bool won, string headline, string message, string details, Action playAgain, Action home)
        {
            var pause = FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
            Sprite play = SpriteOf(pause != null ? pause.resumeButton : null);
            Sprite house = null;
            if (pause != null && pause.pausePanel != null)
                foreach (var b in pause.pausePanel.GetComponentsInChildren<Button>(true))
                    if (b.name == "quit") house = SpriteOf(b.gameObject);
            if (play == null || house == null) return null;

            TMP_FontAsset font = null;
            foreach (var t in FindObjectsByType<TMP_Text>())
                if (t.font != null && t.font.name.ToLower().Contains("handwritten")) { font = t.font; break; }

            var go = new GameObject("EndScreen");
            var screen = go.AddComponent<EndScreen>();
            screen.Build(won, headline, message, details, play, house, font, playAgain, home);
            return screen;
        }

        static Sprite SpriteOf(GameObject button)
        {
            if (button == null) return null;
            foreach (var img in button.GetComponentsInChildren<Image>(true))
                if (img.sprite != null) return img.sprite;
            return null;
        }

        void Build(bool won, string headline, string message, string details, Sprite play, Sprite house,
                   TMP_FontAsset font, Action playAgain, Action home)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // dim the game behind, same as the pause menu
            var dim = NewRect("Dim", transform);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

            _content = NewRect("Content", transform);
            Stretch(_content);

            Color headColor = won ? new Color(1f, 0.85f, 0.45f) : new Color(1f, 0.55f, 0.5f);
            _headline = Text("Headline", headline, 150, headColor, font, new Vector2(0, 270), new Vector2(1600, 200));
            Text("Message", message, 60, Cream, font, new Vector2(0, 135), new Vector2(1500, 90));
            if (!string.IsNullOrEmpty(details))
                Text("Details", details, 44, new Color(Cream.r, Cream.g, Cream.b, 0.85f), font, new Vector2(0, 65), new Vector2(1500, 70));

            _again = BlockButton("Play Again", play, new Vector2(-170, -110), font, playAgain);
            _home = BlockButton("Home", house, new Vector2(170, -110), font, home);

            Nav(_again, _home);
            Nav(_home, _again);

            EnsureEventSystem();
            EventSystem.current?.SetSelectedGameObject(_again.gameObject);

            _shownAt = Time.unscaledTime;
            StartCoroutine(PopIn());
        }

        // content drops in with a little bounce
        IEnumerator PopIn()
        {
            var group = _content.gameObject.AddComponent<CanvasGroup>();
            const float time = 0.45f;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                float k = t / time;
                float s = 1f + 2.70158f * Mathf.Pow(k - 1f, 3f) + 1.70158f * Mathf.Pow(k - 1f, 2f); // ease-out-back
                _content.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, s);
                group.alpha = Mathf.Clamp01(k * 2f);
                yield return null;
            }
            _content.localScale = Vector3.one;
            group.alpha = 1f;
        }

        void Update()
        {
            var es = EventSystem.current;
            bool ready = !_pressed && Time.unscaledTime - _shownAt >= InputDelay;
            if (_again != null) _again.interactable = ready;
            if (_home != null) _home.interactable = ready;

            // any controller / arrow input brings back a lost selection (a mouse click on empty space clears it)
            if (es != null && es.currentSelectedGameObject == null)
            {
                var pad = Gamepad.current;
                var keys = Keyboard.current;
                bool nav = (pad != null && (pad.dpad.ReadValue() != Vector2.zero || pad.leftStick.ReadValue().magnitude > 0.5f))
                           || (keys != null && (keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame));
                if (nav) es.SetSelectedGameObject(_again.gameObject);
            }

            // selected block grows, headline bobs
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            float k = 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime);
            foreach (var b in new[] { _again, _home })
            {
                float target = b.gameObject == sel ? SelectedScale : 1f;
                b.transform.localScale = Vector3.Lerp(b.transform.localScale, Vector3.one * target, k);
            }
            if (_headline != null)
                _headline.rectTransform.anchoredPosition = new Vector2(0, 270 + Mathf.Sin(Time.unscaledTime * 2.2f) * 8f);
        }

        Button BlockButton(string label, Sprite sprite, Vector2 pos, TMP_FontAsset font, Action onClick)
        {
            var rt = NewRect(label, _content);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(220, 220);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = Color.white;
            c.highlightedColor = SelectedTint;
            c.selectedColor = SelectedTint;
            c.pressedColor = new Color(0.85f, 0.7f, 0.4f);
            c.disabledColor = Color.white; // the input delay shouldn't grey the buttons out
            btn.colors = c;
            btn.onClick.AddListener(() =>
            {
                if (_pressed || Time.unscaledTime - _shownAt < InputDelay) return;
                _pressed = true; // no double presses during the fade
                ToyTroubles.Audio.Sfx.Play(ToyTroubles.Audio.Sfx.Click);
                onClick?.Invoke();
            });
            // the mouse picks the same way the controller does
            var trigger = rt.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => EventSystem.current?.SetSelectedGameObject(btn.gameObject));
            trigger.triggers.Add(enter);

            var t = Text("Label", label, 46, Cream, font, Vector2.zero, new Vector2(300, 70), rt);
            t.rectTransform.anchoredPosition = new Vector2(0, -150);
            return btn;
        }

        TMP_Text Text(string name, string text, float size, Color color, TMP_FontAsset font, Vector2 pos, Vector2 box, Transform parent = null)
        {
            var rt = NewRect(name, parent != null ? parent : _content);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static void Nav(Selectable s, Selectable other)
        {
            s.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = other,
                selectOnRight = other
            };
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
