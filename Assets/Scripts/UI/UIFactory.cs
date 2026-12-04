using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StreetLegends.UI
{
    /// <summary>
    /// Code-first uGUI toolkit. The whole interface (menu, HUD, garage, pause) is built
    /// from these primitives at startup, so there are no scene files or prefab assets to
    /// break. Colours, type sizes and spacing follow the same design tokens everywhere.
    /// </summary>
    public static class UIFactory
    {
        // Design tokens (mirror the web dossier: sodium amber on asphalt)
        public static readonly Color Amber = Hex("#FF7A18");
        public static readonly Color AmberSoft = Hex("#FFB067");
        public static readonly Color Asphalt = Hex("#0B0C0E");
        public static readonly Color Panel = Hex("#14161A");
        public static readonly Color PanelLight = Hex("#1D2126");
        public static readonly Color Hairline = Hex("#2A2D33");
        public static readonly Color Signal = Hex("#F5F2EC");
        public static readonly Color Dim = Hex("#8B8378");
        public static readonly Color Brake = Hex("#E23B2E");
        /// <summary>Dark ink used on amber buttons (same value as Asphalt, kept explicit).</summary>
        public static readonly Color AsphaltColor = Asphalt;

        private static Font _font;

        public static Font DefaultFont
        {
            get
            {
                if (_font != null) return _font;

                // Unity 2022 ships LegacyRuntime.ttf; older editors ship Arial.ttf.
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch { }
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                    catch { }
                }
                if (_font == null)
                    _font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans" }, 16);

                return _font;
            }
        }

        public static Color Hex(string html)
        {
            return ColorUtility.TryParseHtmlString(html, out var c) ? c : Color.magenta;
        }

        // ---------------------------------------------------------------- canvas

        public static Canvas CreateCanvas(string name, Transform parent)
        {
            EnsureEventSystem(parent);

            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>
        /// uGUI pointer events require an EventSystem in the scene. Both canvases are
        /// built from code at runtime, so the editor's automatic EventSystem creation
        /// never happens - one is created here exactly once.
        /// </summary>
        private static void EnsureEventSystem(Transform parent)
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            go.transform.SetParent(parent, false);
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
                                         Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image PanelRect(Transform parent, string name, Color color,
                                      Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            var rect = Rect(parent, name, anchorMin, anchorMax, anchoredPos, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // ---------------------------------------------------------------- text

        public static Text Label(Transform parent, string name, string text, float size, TextAnchor anchor,
                                 Color color, FontStyle style = FontStyle.Normal, bool rich = false)
        {
            var rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, size * 1.6f));
            var label = rect.gameObject.AddComponent<Text>();
            label.font = DefaultFont;
            label.text = text;
            label.fontSize = Mathf.RoundToInt(size);
            label.fontStyle = style;
            label.alignment = Core.Localization.Mirror(anchor);
            label.color = color;
            label.raycastTarget = false;
            label.supportRichText = rich;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        public static Text AnchoredLabel(Transform parent, string name, string text, float size,
                                         TextAnchor anchor, Color color, Vector2 anchorMin, Vector2 anchorMax,
                                         Vector2 anchoredPos, Vector2 box, FontStyle style = FontStyle.Normal)
        {
            var rect = Rect(parent, name, anchorMin, anchorMax, anchoredPos, box);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = DefaultFont;
            label.text = text;
            label.fontSize = Mathf.RoundToInt(size);
            label.fontStyle = style;
            label.alignment = Core.Localization.Mirror(anchor);
            label.color = color;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        // ---------------------------------------------------------------- controls

        public static Image Bar(Transform parent, string name, Color fillColor, Color backColor, float height)
        {
            var back = PanelRect(parent, name + "_Back", backColor,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, height));

            var fillRect = Rect(back.transform, name + "_Fill",
                new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(360f, height));
            fillRect.anchorMax = new Vector2(0f, 1f);

            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = fillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            return fill;
        }

        public static void SetFill(Image fill, float value)
        {
            if (fill != null) fill.fillAmount = Mathf.Clamp01(value);
        }

        /// <summary>Standard menu button: sharp corners, mono label, amber wipe on press.</summary>
        public static Button MenuButton(Transform parent, string name, string text, Action onClick,
                                        Vector2 size, bool primary = false, float fontSize = 34f)
        {
            var rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = primary ? Amber : PanelLight;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var colors = button.colors;
            colors.normalColor = primary ? Amber : PanelLight;
            colors.highlightedColor = primary ? AmberSoft : Hex("#262A31");
            colors.pressedColor = primary ? Hex("#C2560A") : Hex("#101317");
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var label = Label(rect, name + "_Label", text, fontSize, TextAnchor.MiddleCenter,
                primary ? Asphalt : Signal, FontStyle.Bold);
            var labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        /// <summary>Round touch control (pedals, nitro, camera, pause).</summary>
        public static TouchButton RoundButton(Transform parent, string name, string caption, float diameter,
                                              Color fill, Color textColor, float fontSize = 30f)
        {
            var rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(diameter, diameter));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = fill;

            var button = rect.gameObject.AddComponent<TouchButton>();
            button.Bind(image);

            if (!string.IsNullOrEmpty(caption))
            {
                var label = Label(rect, name + "_Label", caption, fontSize, TextAnchor.MiddleCenter, textColor, FontStyle.Bold);
                var labelRect = label.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
            }

            return button;
        }

        // ---------------------------------------------------------------- helpers

        public static void SetText(Text label, string value)
        {
            if (label != null && label.text != value) label.text = value;
        }

        public static void Show(GameObject go, bool visible)
        {
            if (go != null && go.activeSelf != visible) go.SetActive(visible);
        }

        /// <summary>Screen-area root that tracks Android notches and rounded corners.</summary>
        public static RectTransform SafeArea(Transform parent, string name)
        {
            var rect = Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.gameObject.AddComponent<SafeAreaFitter>();
            return rect;
        }
    }

    /// <summary>
    /// Applies <c>Screen.safeArea</c> to the RectTransform and keeps it updated when the
    /// resolution changes (rotation, split screen, foldables). Without this the HUD's
    /// steering pads can sit under the notch or the system gesture bar.
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _applied = new Rect(-1f, -1f, -1f, -1f);
        private Vector2 _screen = Vector2.zero;

        private void OnEnable() => Apply();
        private void Update() => Apply();

        private void Apply()
        {
            var safe = Screen.safeArea;
            if (safe == _applied && Screen.width == _screen.x && Screen.height == _screen.y) return;

            _applied = safe;
            _screen = new Vector2(Screen.width, Screen.height);

            var rect = transform as RectTransform;
            if (rect == null || Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// Pointer driven button that reports held state instead of clicks, which is what
    /// driving controls need. Also fires the keyboard-free "touch is active" flag so the
    /// vehicle stops reading editor input.
    /// </summary>
    public sealed class TouchButton : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler,
        UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        private Image _visual;
        private Color _restColor;
        private bool _held;

        public bool Held => _held;
        public event Action<bool> StateChanged;

        public void Bind(Image visual)
        {
            _visual = visual;
            _restColor = visual.color;
        }

        public void SetRestColor(Color color)
        {
            _restColor = color;
            if (!_held && _visual != null) _visual.color = color;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            _held = true;
            Vehicle.VehicleInputState.TouchActive = true;
            if (_visual != null) _visual.color = _restColor * 0.72f;
            StateChanged?.Invoke(true);
        }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData) => Release();

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
        {
            // Dragging off a pedal releases it - standard mobile driving behaviour.
            if (_held) Release();
        }

        private void Release()
        {
            _held = false;
            if (_visual != null) _visual.color = _restColor;
            StateChanged?.Invoke(false);
        }

        private void OnDisable()
        {
            if (_held) Release();
        }
    }
}
