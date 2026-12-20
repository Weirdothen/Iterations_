using UnityEngine;

namespace Iterations.Localization
{
    public class LanguageSelector : MonoBehaviour
    {
        // Hook these to the two buttons' OnClick
        public void SelectEnglish() => Loc.SetLanguage(Language.English);
        public void SelectArabic() => Loc.SetLanguage(Language.Arabic);
    }
}
