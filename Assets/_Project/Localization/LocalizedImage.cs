using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Localization
{
    [RequireComponent(typeof(Image))]
    public class LocalizedImage : LocalizedBehaviour
    {
        [SerializeField] private Sprite english;
        [SerializeField] private Sprite arabic;

        protected override void Refresh() =>
            GetComponent<Image>().sprite = Loc.Current == Language.Arabic ? arabic : english;
    }
}
