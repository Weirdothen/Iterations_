using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Core
{
    /// <summary>
    /// Lightweight, Canvas-native pooled UI particle burst that renders in all
    /// Canvas Render Modes (including Screen Space - Overlay) and runs in unscaled time.
    /// </summary>
    public class UIParticleBurst : MonoBehaviour
    {
        private const int DEFAULT_POOL_SIZE = 28;
        private const int TEXTURE_SIZE = 32;

        [Header("Particle Setup")]
        [Tooltip("Optional custom particle sprites. If empty, crisp procedural sparkle/confetti sprites are generated.")]
        [SerializeField] private List<Sprite> _particleSprites = new List<Sprite>();
        [SerializeField] private int _poolSize = DEFAULT_POOL_SIZE;
        [SerializeField] private float _duration = 1.25f;
        [SerializeField] private Vector2 _spawnRadius = new Vector2(85f, 32f);
        [SerializeField] private Vector2 _speedRange = new Vector2(140f, 360f);
        [SerializeField] private Vector2 _sizeRange = new Vector2(10f, 22f);
        [SerializeField] private float _gravity = 320f;
        [SerializeField] private float _drag = 2.2f;

        [Header("Colors")]
        [SerializeField] private Color[] _palette = new Color[]
        {
            new Color(1f, 0.84f, 0.28f, 1f),
            new Color(1f, 0.95f, 0.68f, 1f),
            new Color(0.55f, 0.86f, 1f, 1f),
            new Color(1f, 0.68f, 0.25f, 1f)
        };

        private readonly List<ParticleItem> _pool = new List<ParticleItem>();
        private readonly List<Sprite> _runtimeSprites = new List<Sprite>();
        private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();
        private Coroutine _burstCoroutine;
        private bool _isInitialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDisable()
        {
            StopAndClear();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeSprites.Count; i++)
            {
                if (_runtimeSprites[i] != null)
                {
                    Destroy(_runtimeSprites[i]);
                }
            }

            for (int i = 0; i < _runtimeTextures.Count; i++)
            {
                if (_runtimeTextures[i] != null)
                {
                    Destroy(_runtimeTextures[i]);
                }
            }

            _runtimeSprites.Clear();
            _runtimeTextures.Clear();
        }

        public void Play()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            EnsureInitialized();
            StopAndClear();

            for (int i = 0; i < _pool.Count; i++)
            {
                SpawnParticle(_pool[i]);
            }

            _burstCoroutine = StartCoroutine(AnimateParticlesRoutine());
        }

        public void StopAndClear()
        {
            if (_burstCoroutine != null)
            {
                StopCoroutine(_burstCoroutine);
                _burstCoroutine = null;
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                ParticleItem item = _pool[i];
                if (item.Image != null)
                {
                    item.Image.gameObject.SetActive(false);
                }
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _isInitialized = true;

            if (_particleSprites.Count == 0)
            {
                CreateDefaultSprites();
            }

            int count = Mathf.Max(1, _poolSize);
            for (int i = 0; i < count; i++)
            {
                GameObject particleObject = new GameObject($"UIParticle_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                particleObject.layer = gameObject.layer;

                RectTransform rect = particleObject.GetComponent<RectTransform>();
                rect.SetParent(transform, false);
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                Image image = particleObject.GetComponent<Image>();
                image.raycastTarget = false;
                image.maskable = true;
                particleObject.SetActive(false);

                _pool.Add(new ParticleItem
                {
                    Rect = rect,
                    Image = image
                });
            }
        }

        private void SpawnParticle(ParticleItem item)
        {
            if (item.Image == null || item.Rect == null)
            {
                return;
            }

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float speed = Random.Range(_speedRange.x, _speedRange.y);
            Vector2 startPos = new Vector2(
                Random.Range(-_spawnRadius.x, _spawnRadius.x),
                Random.Range(-_spawnRadius.y, _spawnRadius.y)
            );

            item.Position = startPos;
            item.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.75f + 0.45f) * speed;
            item.AngularVelocity = Random.Range(-320f, 320f);
            item.Rotation = Random.Range(0f, 360f);
            item.Lifetime = Random.Range(_duration * 0.65f, _duration);
            item.Elapsed = 0f;
            item.BaseSize = Random.Range(_sizeRange.x, _sizeRange.y);
            item.BaseColor = (_palette != null && _palette.Length > 0)
                ? _palette[Random.Range(0, _palette.Length)]
                : Color.yellow;

            if (_particleSprites.Count > 0)
            {
                item.Image.sprite = _particleSprites[Random.Range(0, _particleSprites.Count)];
            }

            item.Rect.anchoredPosition = item.Position;
            item.Rect.sizeDelta = new Vector2(item.BaseSize, item.BaseSize);
            item.Rect.localRotation = Quaternion.Euler(0f, 0f, item.Rotation);
            item.Rect.localScale = Vector3.zero;
            item.Image.color = item.BaseColor;
            item.Image.gameObject.SetActive(true);
        }

        private IEnumerator AnimateParticlesRoutine()
        {
            bool anyAlive = true;

            while (anyAlive)
            {
                anyAlive = false;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

                for (int i = 0; i < _pool.Count; i++)
                {
                    ParticleItem item = _pool[i];
                    if (item.Image == null || !item.Image.gameObject.activeSelf)
                    {
                        continue;
                    }

                    item.Elapsed += dt;
                    if (item.Elapsed >= item.Lifetime)
                    {
                        item.Image.gameObject.SetActive(false);
                        continue;
                    }

                    anyAlive = true;
                    float t = item.Elapsed / item.Lifetime;

                    item.Velocity *= Mathf.Exp(-_drag * dt);
                    item.Velocity.y -= _gravity * dt;
                    item.Position += item.Velocity * dt;
                    item.Rotation += item.AngularVelocity * dt;

                    float scale = t < 0.15f
                        ? Mathf.Lerp(0.1f, 1.15f, t / 0.15f)
                        : Mathf.Lerp(1.15f, 0.35f, (t - 0.15f) / 0.85f);

                    float alpha = t < 0.6f
                        ? 1f
                        : Mathf.Clamp01(1f - ((t - 0.6f) / 0.4f));

                    item.Rect.anchoredPosition = item.Position;
                    item.Rect.localRotation = Quaternion.Euler(0f, 0f, item.Rotation);
                    item.Rect.localScale = Vector3.one * scale;

                    Color c = item.BaseColor;
                    c.a *= alpha;
                    item.Image.color = c;
                }

                yield return null;
            }

            _burstCoroutine = null;
        }

        private void CreateDefaultSprites()
        {
            _particleSprites.Add(BuildSparkleSprite());
            _particleSprites.Add(BuildConfettiSprite());
        }

        private Sprite BuildSparkleSprite()
        {
            Texture2D tex = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (TEXTURE_SIZE - 1) * 0.5f;
            for (int y = 0; y < TEXTURE_SIZE; y++)
            {
                for (int x = 0; x < TEXTURE_SIZE; x++)
                {
                    float nx = Mathf.Abs(x - half) / half;
                    float ny = Mathf.Abs(y - half) / half;
                    float cross = Mathf.Max(0f, 1f - (nx * 2.4f + ny * 0.45f)) +
                                  Mathf.Max(0f, 1f - (ny * 2.4f + nx * 0.45f));
                    float core = Mathf.Max(0f, 1f - Mathf.Sqrt(nx * nx + ny * ny) * 1.4f);
                    float alpha = Mathf.Clamp01(Mathf.Max(cross, core));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            _runtimeTextures.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TEXTURE_SIZE, TEXTURE_SIZE), new Vector2(0.5f, 0.5f));
            _runtimeSprites.Add(sprite);
            return sprite;
        }

        private Sprite BuildConfettiSprite()
        {
            Texture2D tex = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (TEXTURE_SIZE - 1) * 0.5f;
            for (int y = 0; y < TEXTURE_SIZE; y++)
            {
                for (int x = 0; x < TEXTURE_SIZE; x++)
                {
                    float nx = Mathf.Abs(x - half) / half;
                    float ny = Mathf.Abs(y - half) / half;
                    bool inside = nx <= 0.72f && ny <= 0.42f;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }

            tex.Apply();
            _runtimeTextures.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TEXTURE_SIZE, TEXTURE_SIZE), new Vector2(0.5f, 0.5f));
            _runtimeSprites.Add(sprite);
            return sprite;
        }

        private class ParticleItem
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Position;
            public Vector2 Velocity;
            public float AngularVelocity;
            public float Rotation;
            public float Lifetime;
            public float Elapsed;
            public float BaseSize;
            public Color BaseColor;
        }
    }
}
