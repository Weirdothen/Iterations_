using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Serialization;

namespace Iterations.CloningSystem
{
    public class FloatingTextPool : MonoBehaviour
    {
        [FormerlySerializedAs("textPrefab")]
        [SerializeField] private FloatingText _textPrefab;
        [FormerlySerializedAs("defaultCapacity")]
        [SerializeField] private int _defaultCapacity = 10;
        [FormerlySerializedAs("maxSize")]
        [SerializeField] private int _maxSize = 30;

        private ObjectPool<FloatingText> _pool;

        public static FloatingTextPool Instance { get; private set; }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            _pool = new ObjectPool<FloatingText>(
                createFunc: () => Instantiate(_textPrefab, transform),
                actionOnGet: text => text.gameObject.SetActive(true),
                actionOnRelease: text => text.gameObject.SetActive(false),
                actionOnDestroy: text => Destroy(text.gameObject),
                collectionCheck: false,
                defaultCapacity: _defaultCapacity,
                maxSize: _maxSize
            );
        }

        public void Spawn(Vector3 position, string message)
        {
            FloatingText text = _pool.Get();
            text.Play(position, message, releasedText => _pool.Release(releasedText));
        }
    }
}
