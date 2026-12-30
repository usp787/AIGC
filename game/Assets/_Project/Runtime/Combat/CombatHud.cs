using UnityEngine;
using UnityEngine.UI;

namespace AIGC
{
    /// <summary>
    /// Screen overlay built at runtime: player health, objective, controls and a result banner. It makes room while a
    /// <see cref="RevealCamera"/> shows something.
    /// </summary>
    [RequireComponent(typeof(CombatRoom))]
    public sealed class CombatHud : MonoBehaviour
    {
        public const string Controls =
            "Move  A/D · stick    Jump  Space · A    Attack  J/Enter/Click · X    Dodge  K · B    Use  " + Interaction.Keys + "    Retry  R · View    Room  Tab · R3    Pause  Esc · Menu    Stats  F3";

        [SerializeField] private Color full = new(0.22f, 0.96f, 0.86f);
        [SerializeField] private Color empty = new(0.08f, 0.12f, 0.18f, 0.85f);

        private CombatRoom room;
        private RevealCamera view;
        private CanvasGroup group;
        private Image[] pips;
        private Text objective;
        private Text banner;
        private string shownObjective;
        private int shownHealth = -1;

        /// <summary>How visible the overlay is, from 0 to 1.</summary>
        public float Alpha => group.alpha;

        private void Awake()
        {
            room = GetComponent<CombatRoom>();
            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = canvasObject.GetComponent<CanvasGroup>();
            view = FindAnyObjectByType<RevealCamera>();
            var root = canvasObject.transform;

            int max = room.Player != null ? room.Player.Health.Max : 0;
            pips = new Image[max];
            for (int i = 0; i < max; i++)
            {
                var pip = Rect(new GameObject($"Health {i + 1}", typeof(Image)), root, new Vector2(0f, 1f));
                pip.sizeDelta = new Vector2(44f, 22f);
                pip.anchoredPosition = new Vector2(48f + i * 54f, -44f);
                pips[i] = pip.GetComponent<Image>();
            }

            objective = Label("Objective", root, new Vector2(0.5f, 1f), new Vector2(0f, -40f), 30, TextAnchor.UpperCenter);
            banner = Label("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), 84, TextAnchor.MiddleCenter);
            Label("Controls", root, new Vector2(0.5f, 0f), new Vector2(0f, 34f), 22, TextAnchor.LowerCenter).text = Controls;
        }

        private static RectTransform Rect(GameObject go, Transform parent, Vector2 anchor)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            return rect;
        }

        private static Text Label(string name, Transform parent, Vector2 anchor, Vector2 position, int size, TextAnchor alignment)
        {
            var rect = Rect(new GameObject(name, typeof(Text), typeof(Shadow)), parent, anchor);
            rect.sizeDelta = new Vector2(1800f, size * 2.4f);
            rect.anchoredPosition = position;
            var text = rect.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = alignment;
            text.color = new Color(0.92f, 0.97f, 1f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.GetComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private void LateUpdate()
        {
            // Gone early on the way there, and back only at the end of the return.
            if (view != null)
                group.alpha = Mathf.Clamp01(1f - 3f * view.Share);
            if (room.Player != null && room.Player.Health.Current != shownHealth)
            {
                shownHealth = room.Player.Health.Current;
                for (int i = 0; i < pips.Length; i++)
                    pips[i].color = i < shownHealth ? full : empty;
            }

            string text = room.Objective;
            if (text != shownObjective)
            {
                shownObjective = text;
                objective.text = text;
                banner.text = room.PlayerDefeated ? "DEFEATED" : room.Completed ? "ROOM CLEAR" : "";
            }
        }
    }
}
