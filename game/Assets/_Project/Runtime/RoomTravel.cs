using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AIGC
{
    /// <summary>
    /// Takes the player from one room to another: fades out, loads the room, puts the player at the chosen entry and
    /// fades in. Lives on the session object. The entry is kept after the arrival, so a retry starts where the player
    /// came in. Health and enemies are not carried over; every room starts as authored.
    /// </summary>
    public sealed class RoomTravel : MonoBehaviour
    {
        public const float FadeOut = 0.6f, FadeIn = 0.5f;

        private Image cover;

        public static RoomTravel Instance { get; private set; }
        /// <summary>True from the start of the fade out until the new room is on screen.</summary>
        public static bool Busy { get; private set; }
        /// <summary>The entry the player last arrived at, or null for the room's own spawn.</summary>
        public static string Entry { get; private set; }

        /// <summary>How much of the picture is covered, from 0 to 1.</summary>
        public float Cover => cover.color.a;

        private void Awake()
        {
            Instance = this;
            Busy = false;
            Entry = null;
            BuildCover();
            SceneManager.sceneLoaded += Arrive;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Arrive;
            if (Instance != this)
                return;
            Instance = null;
            Busy = false;
        }

        /// <summary>Makes the next room start at its own spawn. For switches that do not follow a path.</summary>
        public static void Forget() => Entry = null;

        /// <summary>Starts the way to another room. Returns false when that room is not available.</summary>
        public bool Go(string scene, string entry)
        {
            if (Busy || !CanReach(scene))
                return false;
            Busy = true;
            StartCoroutine(Travel(scene, entry));
            return true;
        }

        public static bool CanReach(string scene)
        {
            if (string.IsNullOrEmpty(scene))
                return false;
            if (Application.CanStreamedLevelBeLoaded(scene))
                return true;
#if UNITY_EDITOR
            return System.IO.File.Exists(EditorPath(scene));
#else
            return false;
#endif
        }

        private IEnumerator Travel(string scene, string entry)
        {
            yield return Fade(1f, FadeOut);
            Entry = entry;
            yield return Load(scene);
            // The first frames after a load are long. Keep them covered, so the fade in runs at full speed.
            yield return null;
            yield return null;
            Busy = false;
            yield return Fade(0f, FadeIn);
        }

        private static AsyncOperation Load(string scene)
        {
#if UNITY_EDITOR
            // Pressing Play in a room that is not in the shared build list still leads to its neighbours.
            if (!Application.CanStreamedLevelBeLoaded(scene))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(EditorPath(scene),
                    new LoadSceneParameters(LoadSceneMode.Single));
#endif
            return SceneManager.LoadSceneAsync(scene);
        }

#if UNITY_EDITOR
        private static string EditorPath(string scene) => $"Assets/_Project/Scenes/{scene}.unity";
#endif

        // Runs after every Awake in the new room and before its first frame, also after a retry.
        private static void Arrive(Scene scene, LoadSceneMode mode)
        {
            if (string.IsNullOrEmpty(Entry))
                return;
            var motor = FindAnyObjectByType<PlayerMotor>();
            if (motor == null)
                return;
            foreach (var entry in FindObjectsByType<RoomEntry>(FindObjectsInactive.Exclude))
            {
                if (entry.Id != Entry)
                    continue;
                entry.Place(motor);
                return;
            }
        }

        private IEnumerator Fade(float target, float seconds)
        {
            // Unscaled, so opening the pause menu during the fade cannot leave the game half covered.
            while (!Mathf.Approximately(cover.color.a, target))
            {
                float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds;
                SetCover(Mathf.MoveTowards(cover.color.a, target, step));
                yield return null;
            }
        }

        private void SetCover(float amount)
        {
            cover.color = new Color(0.02f, 0.02f, 0.04f, amount);
            cover.enabled = amount > 0f;
        }

        private void BuildCover()
        {
            var canvasObject = new GameObject("Room fade", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Over the HUD and under the pause menu.
            canvas.sortingOrder = 90;
            var image = new GameObject("Cover", typeof(Image));
            image.transform.SetParent(canvasObject.transform, false);
            var rect = image.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            cover = image.GetComponent<Image>();
            cover.raycastTarget = false;
            SetCover(0f);
        }
    }
}
