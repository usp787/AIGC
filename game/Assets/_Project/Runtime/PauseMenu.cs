using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AIGC
{
    /// <summary>
    /// Esc or Start pauses the game and opens a menu with the options windowed, fullscreen, hunter, lighting and quit.
    /// The hunter option switches the hunter's look and keeps the menu open; it only shows in a room with more than one
    /// look. The lighting option switches a stage lighting pass on or off the same way; it only shows in a room with
    /// one. Esc, Start or the UI cancel button (B) resumes. While the menu is open, time stops and every other Player action is
    /// disabled, so the key that confirms an option cannot also attack, jump or dodge. Built at runtime on the session
    /// object.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public const string PauseAction = "Player/Pause";
        public enum Option { Windowed, Fullscreen, Hunter, Lighting, Quit }

        private static readonly Color Normal = new(0.15f, 0.18f, 0.24f, 0.96f);
        private static readonly Color Selected = new(0.72f, 0.53f, 0.24f, 1f);
        private static readonly Color Current = new(1f, 0.8f, 0.45f);

        private readonly List<InputAction> suspended = new();
        private GameObject root;
        private EventSystem events;
        private InputSystemUIInputModule module;
        private Button[] buttons;
        private Text[] labels;
        private RectTransform panel;
        private RectTransform title, hint;
        private InputAction pause;
        private float resumeTimeScale = 1f;
        private Option? chosen;

        public static PauseMenu Instance { get; private set; }
        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>The option the keyboard, gamepad or mouse currently points at, or null.</summary>
        public Option? Highlighted
        {
            get
            {
                var selected = events != null ? events.currentSelectedGameObject : null;
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i].gameObject == selected)
                        return (Option)i;
                }
                return null;
            }
        }

        private void Awake()
        {
            Instance = this;
            Build();
            SceneManager.sceneLoaded += CloseOnLoad;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= CloseOnLoad;
            if (IsOpen)
                Close();
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            // Look the action up lazily: project-wide actions may not exist yet when this object is created.
            pause ??= InputSystem.actions?.FindAction(PauseAction);
            if (pause != null && pause.WasPressedThisFrame())
            {
                if (IsOpen)
                    Close();
                else
                    Open();
            }
            else if (IsOpen && module.cancel != null && module.cancel.action != null && module.cancel.action.WasPressedThisFrame())
                Close();
        }

        public void Open()
        {
            if (IsOpen)
                return;
            chosen = null;
            resumeTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            suspended.Clear();
            var player = InputSystem.actions?.FindActionMap("Player");
            if (player != null)
            {
                foreach (var action in player.actions)
                {
                    if (action.enabled && action != pause)
                    {
                        action.Disable();
                        suspended.Add(action);
                    }
                }
            }

            var current = DisplayModes.IsWindowed ? Option.Windowed : Option.Fullscreen;
            for (int i = 0; i < labels.Length; i++)
            {
                var option = (Option)i;
                labels[i].text = option == current ? $"{option}  (current)" : option.ToString();
                labels[i].color = option == current ? Current : Color.white;
            }
            Layout();
            root.SetActive(true);
            // Start on the current mode, so an accidental confirm changes nothing.
            events.SetSelectedGameObject(buttons[(int)current].gameObject);
        }

        private static bool HasLooks => HunterLook.Instance != null && HunterLook.Instance.Looks.Length > 1;
        private static bool HasStageLighting => StageLighting.Instance != null;

        /// <summary>
        /// Shows the hunter and lighting options only when there is something to switch, and stacks the visible buttons.
        /// </summary>
        private void Layout()
        {
            bool looks = HasLooks;
            buttons[(int)Option.Hunter].gameObject.SetActive(looks);
            if (looks)
                labels[(int)Option.Hunter].text = $"Hunter:  {HunterLook.Instance.Current}";
            bool lighting = HasStageLighting;
            buttons[(int)Option.Lighting].gameObject.SetActive(lighting);
            if (lighting)
                labels[(int)Option.Lighting].text = StageLighting.Instance.On ? "Lighting:  Stage pass" : "Lighting:  Original";
            int count = 0;
            foreach (var button in buttons)
            {
                if (button.gameObject.activeSelf)
                    count++;
            }
            float spacing = 95f;
            float top = (count - 1) * spacing / 2f - 20f;
            int row = 0;
            foreach (var button in buttons)
            {
                if (!button.gameObject.activeSelf)
                    continue;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(0f, top - row * spacing);
                row++;
            }
            float height = 215f + count * spacing;
            panel.sizeDelta = new Vector2(560f, height);
            title.anchoredPosition = new Vector2(0f, height / 2f - 70f);
            hint.anchoredPosition = new Vector2(0f, -height / 2f + 45f);
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            chosen = null;
            root.SetActive(false);
            foreach (var action in suspended)
                action.Enable();
            suspended.Clear();
            Time.timeScale = resumeTimeScale;
        }

        /// <summary>
        /// Requests an option, as a click or a confirm press does. It applies in LateUpdate, after the event system has
        /// finished the frame, because closing the menu disables the event system.
        /// </summary>
        public void Choose(Option option) => chosen = option;

        private void LateUpdate()
        {
            if (!chosen.HasValue)
                return;
            var option = chosen.Value;
            chosen = null;
            if (IsOpen)
                Apply(option);
        }

        private void Apply(Option option)
        {
            switch (option)
            {
                case Option.Windowed:
                    DisplayModes.SetWindowed();
                    StartCoroutine(CenterAfterResize());
                    Close();
                    break;
                case Option.Fullscreen:
                    DisplayModes.SetFullscreen();
                    Close();
                    break;
                case Option.Hunter:
                    // Stays open, so the player can look at the hunter behind the dim and switch again.
                    if (HunterLook.Instance != null)
                        HunterLook.Instance.Cycle();
                    Layout();
                    break;
                case Option.Lighting:
                    // Stays open, so both looks can be compared behind the dim.
                    if (StageLighting.Instance != null)
                        StageLighting.Instance.Toggle();
                    Layout();
                    break;
                default:
                    Close();
                    SessionControls.Quit();
                    break;
            }
        }

        private static IEnumerator CenterAfterResize()
        {
            // The new window size applies at the end of the frame in which it was requested.
            yield return null;
            yield return null;
            DisplayModes.CenterWindow();
        }

        private void CloseOnLoad(Scene scene, LoadSceneMode mode)
        {
            if (IsOpen)
                Close();
        }

        // ------------------------------------------------------------------------------------------------------------
        // Layout

        private void Build()
        {
            root = new GameObject("Pause menu");
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            var eventObject = new GameObject("EventSystem", typeof(EventSystem));
            eventObject.transform.SetParent(root.transform, false);
            events = eventObject.GetComponent<EventSystem>();
            module = eventObject.AddComponent<InputSystemUIInputModule>();

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = Rect(new GameObject("Dim", typeof(Image)), canvasObject.transform, Vector2.zero, Vector2.zero);
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.sizeDelta = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.62f);

            panel = Rect(new GameObject("Panel", typeof(Image)), canvasObject.transform, Vector2.zero, new Vector2(560f, 500f));
            panel.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.12f, 0.95f);
            var titleText = Label("Title", panel, new Vector2(0f, 180f), 54);
            titleText.text = "PAUSED";
            title = titleText.rectTransform;
            var hintText = Label("Hint", panel, new Vector2(0f, -205f), 22);
            hintText.text = "Esc · Start · B    Resume";
            hint = hintText.rectTransform;

            int count = System.Enum.GetValues(typeof(Option)).Length;
            buttons = new Button[count];
            labels = new Text[count];
            for (int i = 0; i < buttons.Length; i++)
            {
                var option = (Option)i;
                var rect = Rect(new GameObject(option.ToString(), typeof(Image), typeof(Button), typeof(EventTrigger)), panel,
                    new Vector2(0f, 75f - i * 95f), new Vector2(440f, 76f));
                var button = rect.GetComponent<Button>();
                var colors = button.colors;
                colors.normalColor = Normal;
                colors.highlightedColor = Selected;
                colors.selectedColor = Selected;
                colors.pressedColor = Color.Lerp(Selected, Color.white, 0.35f);
                colors.colorMultiplier = 1f;
                colors.fadeDuration = 0.06f;
                button.colors = colors;
                button.navigation = new Navigation { mode = Navigation.Mode.Vertical, wrapAround = true };
                button.onClick.AddListener(() => Choose(option));
                // Pointing with the mouse selects the option, so keyboard and mouse share one highlight.
                var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                hover.callback.AddListener(_ => events.SetSelectedGameObject(button.gameObject));
                rect.GetComponent<EventTrigger>().triggers.Add(hover);
                buttons[i] = button;
                labels[i] = Label("Label", rect, Vector2.zero, 32);
                labels[i].text = option.ToString();
            }
        }

        private static RectTransform Rect(GameObject go, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Text Label(string name, Transform parent, Vector2 position, int size)
        {
            var rect = Rect(new GameObject(name, typeof(Text), typeof(Shadow)), parent, position, new Vector2(520f, size * 1.8f));
            var text = rect.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            rect.GetComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
