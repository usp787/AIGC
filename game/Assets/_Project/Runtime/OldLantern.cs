using UnityEngine;

namespace AIGC
{
    /// <summary>A lantern the player lights once with the interact key. It burns until the room is loaded again.</summary>
    public sealed class OldLantern : Interactable
    {
        public GameObject Unlit;
        public GameObject Lit;
        public string Label = "Light the lantern";

        public bool Burning { get; private set; }

        public override string Prompt => Label;
        protected override bool Usable => !Burning;

        public override void Use()
        {
            Burning = true;
            Unlit.SetActive(false);
            Lit.SetActive(true);
        }
    }
}
