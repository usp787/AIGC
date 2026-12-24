using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Chooses which hunter model the player sees. Every look is a model under the hunter visual with the same joint
    /// names, so <see cref="HunterPoser"/> drives any of them. Only the chosen model is active. The choice is saved by
    /// name, applied when the room starts and changed from the pause menu. Presentation only: gameplay never reads it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunterLook : MonoBehaviour
    {
        public const string PrefsKey = "AIGC.HunterLook";
        /// <summary>Command-line option that pins a look by name, for comparisons and benchmarks.</summary>
        public const string Argument = "-hunter-look";

        [Serializable]
        public struct Look
        {
            public string Name;
            public Transform Model;
            public BladeTrail Trail;
        }

        public HunterPoser Poser;
        public Look[] Looks = new Look[0];

        /// <summary>The hunter look in the loaded room, or null.</summary>
        public static HunterLook Instance { get; private set; }

        /// <summary>
        /// When set, rooms start with this look instead of the saved one, and switching does not save. Tests pin a look,
        /// so a player's saved choice cannot change what they measure.
        /// </summary>
        public static string Pinned { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void PinFromCommandLine() => Pinned = FromCommandLine(Environment.GetCommandLineArgs()) ?? Pinned;

        public static string FromCommandLine(string[] args)
        {
            int i = Array.IndexOf(args, Argument);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public int Index { get; private set; }
        public string Current => Looks.Length > 0 ? Looks[Index].Name : string.Empty;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // After every Awake, so the poser has bound its serialized model, and before the first pose.
        private void Start()
        {
            string wanted = Pinned ?? PlayerPrefs.GetString(PrefsKey, string.Empty);
            int index = Array.FindIndex(Looks, look => look.Name == wanted);
            Select(index >= 0 ? index : 0, false);
        }

        /// <summary>Switches to the next look and saves it.</summary>
        public void Cycle()
        {
            if (Looks.Length > 1)
                Select((Index + 1) % Looks.Length, true);
        }

        /// <summary>Switches to a look by name. Returns false when there is no such look.</summary>
        public bool Select(string lookName, bool save = true)
        {
            int index = Array.FindIndex(Looks, look => look.Name == lookName);
            if (index < 0)
                return false;
            Select(index, save);
            return true;
        }

        private void Select(int index, bool save)
        {
            if (Looks.Length == 0 || Poser == null)
                return;
            Index = index;
            var chosen = Looks[index];
            for (int i = 0; i < Looks.Length; i++)
            {
                if (Looks[i].Model != null && i != index)
                    Looks[i].Model.gameObject.SetActive(false);
            }
            chosen.Model.gameObject.SetActive(true);
            if (Poser.Model != chosen.Model)
                Poser.Rebind(chosen.Model, chosen.Trail);
            if (save && Pinned == null)
            {
                PlayerPrefs.SetString(PrefsKey, chosen.Name);
                PlayerPrefs.Save();
            }
        }
    }
}
