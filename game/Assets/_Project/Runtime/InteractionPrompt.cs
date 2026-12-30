using UnityEngine;
using UnityEngine.UI;

namespace AIGC
{
    /// <summary>The label over the player's head that says what the interact key does here. Built at runtime.</summary>
    [DefaultExecutionOrder(1000)] // After the camera has moved.
    public sealed class InteractionPrompt : MonoBehaviour
    {
        /// <summary>Height over the centre of the player's visual, which may be larger than the body.</summary>
        private const float Rise = 1.3f;
        private const float FadeSeconds = 0.12f;
        /// <summary>Smallest distance to the side of the screen.</summary>
        private const float Margin = 16f;

        private RectTransform screen, plate;
        private CanvasGroup group;
        private Text label;

        public static InteractionPrompt Instance { get; private set; }
        /// <summary>The text on screen, or an empty string.</summary>
        public string Shown => group.alpha > 0f ? label.text : "";
        /// <summary>Left and right end of the label, as shares of the screen's width.</summary>
        public Vector2 Span { get; private set; }

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void LateUpdate()
        {
            var item = Interaction.Current;
            var camera = Camera.main;
            bool show = item != null && item.Visitor != null && camera != null && !string.IsNullOrEmpty(item.Prompt);
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            if (!show)
                return;
            string text = $"{Interaction.Keys}    {item.Prompt}";
            if (label.text != text)
            {
                label.text = text;
                plate.sizeDelta = new Vector2(label.preferredWidth + 44f, 46f);
            }
            // Anchors instead of pixels, so the canvas scale does not matter.
            Vector2 place = camera.WorldToViewportPoint(item.Visitor.Visual.TransformPoint(Vector3.up * Rise));
            // At the end of a room the player stands close to the side of the screen.
            float half = plate.sizeDelta.x / 2f / screen.rect.width, margin = Margin / screen.rect.width;
            place.x = Mathf.Clamp(place.x, half + margin, 1f - half - margin);
            plate.anchorMin = plate.anchorMax = place;
            Span = new Vector2(place.x - half, place.x + half);
        }

        private void Build()
        {
            var canvasObject = new GameObject("Interaction prompt", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            screen = canvasObject.GetComponent<RectTransform>();
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Over the HUD, under the room fade.
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = canvasObject.GetComponent<CanvasGroup>();
            group.alpha = 0f;

            var back = new GameObject("Plate", typeof(Image));
            back.transform.SetParent(canvasObject.transform, false);
            plate = back.GetComponent<RectTransform>();
            plate.pivot = new Vector2(0.5f, 0f);
            plate.anchoredPosition = Vector2.zero;
            var image = back.GetComponent<Image>();
            image.color = new Color(0.05f, 0.05f, 0.09f, 0.78f);
            image.raycastTarget = false;

            var words = new GameObject("Label", typeof(Text));
            words.transform.SetParent(plate, false);
            var rect = words.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            label = words.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 26;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, 0.94f, 0.82f);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
