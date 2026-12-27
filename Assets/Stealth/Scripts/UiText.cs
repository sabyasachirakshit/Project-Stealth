using UnityEngine;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// Text that speaks the language chosen in the settings.
    public class UiText : Text
    {
        /// Used instead of the normal one while the language is English.
        public Font latin;
        string english = "";
        bool ready;
        /// Hindi and Bengali letters are small and full of detail, so they are drawn this much bigger.
        public float grow = 1.32f;
        int plain, applied;

        public override string text
        {
            get => base.text;
            set
            {
                value = value ?? "";
                if (ready && value == english) return;
                english = value;
                Show();
            }
        }

        void Show()
        {
            ready = true;
            Font f = Loc.Current == Language.English && latin ? latin : Loc.Font;
            if (font != f) font = f;
            if (fontSize != applied) plain = fontSize; // somebody chose a new size
            applied = Loc.Current == Language.English ? plain : Mathf.RoundToInt(plain * (plain >= 36 ? Mathf.Min(grow, 1.1f) : grow));
            if (fontSize != applied) fontSize = applied;
            base.text = Loc.T(english);
        }

        protected override void OnEnable() { base.OnEnable(); Loc.Changed += Show; if (ready) Show(); }
        protected override void OnDisable() { Loc.Changed -= Show; base.OnDisable(); }
    }
}
