using LightSide;
using UnityEngine;

namespace Iterations.Localization
{
    [RequireComponent(typeof(UniText))]
    public class LocalizedText : LocalizedBehaviour
    {
        [SerializeField] private string key;
        [SerializeField] private string[] args; // fills {0}, {1}...

        public void SetArgs(params string[] values) { args = values; Refresh(); }

        protected override void Refresh()
        {
            var value = Loc.Get(key);
            if (args != null && args.Length > 0) value = string.Format(value, args);
            GetComponent<UniText>().Text = value;
        }
    }
}
