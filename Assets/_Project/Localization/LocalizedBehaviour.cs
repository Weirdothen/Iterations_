using UnityEngine;

namespace Iterations.Localization
{
    public abstract class LocalizedBehaviour : MonoBehaviour
    {
        protected virtual void OnEnable() { Loc.Changed += Refresh; Refresh(); }
        protected virtual void OnDisable() => Loc.Changed -= Refresh;
        protected abstract void Refresh();
    }
}
