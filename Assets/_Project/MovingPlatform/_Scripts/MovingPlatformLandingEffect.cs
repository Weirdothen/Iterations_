using System.Collections.Generic;
using Controller;
using DG.Tweening;
using UnityEngine;

namespace KajoGames.Iterations.MovingPlatformSystems
{
    [RequireComponent(typeof(MovingPlatform), typeof(BoxCollider2D))]
    public class MovingPlatformLandingEffect : MonoBehaviour
    {
        private const float DETECTION_HEIGHT = 0.2f;
        private const float HORIZONTAL_INSET = 0.05f;
        private const float MAX_RELATIVE_ASCENDING_VELOCITY = 0.5f;
        private const float VERTICAL_DIP_BOOST = 0.08f;
        private const int SPRING_VIBRATO = 6;
        private const float SPRING_ELASTICITY = 0.55f;

        [Header("References")]
        [SerializeField] private Transform _visuals;

        [Header("Effect")]
        [SerializeField] private float _dipDepth = 0.28f;
        [SerializeField] private Vector2 _squashAmount = new Vector2(0.14f, 0.22f);
        [SerializeField] private float _tiltAngle = 4f;
        [SerializeField] private float _duration = 0.28f;
        [SerializeField] private string _cloneTag = "Clone";

        private readonly List<Collider2D> _hits = new List<Collider2D>(8);
        private HashSet<Collider2D> _previousOccupants = new HashSet<Collider2D>();
        private HashSet<Collider2D> _currentOccupants = new HashSet<Collider2D>();

        private MovingPlatform _platform;
        private BoxCollider2D _collider;
        private ContactFilter2D _contactFilter;
        private Vector3 _initialLocalPos;
        private Vector3 _initialLocalScale;
        private Quaternion _initialLocalRot;
        private Sequence _sequence;

        private void Awake()
        {
            _platform = GetComponent<MovingPlatform>();
            _collider = GetComponent<BoxCollider2D>();

            if (_visuals == null)
            {
                _visuals = transform.Find("visuals");
            }

            if (_visuals != null && _visuals != transform)
            {
                _initialLocalPos = _visuals.localPosition;
                _initialLocalScale = _visuals.localScale;
                _initialLocalRot = _visuals.localRotation;
            }
            else
            {
                _visuals = null;
            }

            _contactFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = false
            };
        }

        private void FixedUpdate()
        {
            if (_visuals == null)
            {
                return;
            }

            Bounds bounds = _collider.bounds;
            Vector2 boxSize = new Vector2(Mathf.Max(0.05f, bounds.size.x - (HORIZONTAL_INSET * 2f)), DETECTION_HEIGHT);
            Vector2 boxCenter = new Vector2(bounds.center.x, bounds.max.y + (DETECTION_HEIGHT * 0.5f));

            _hits.Clear();
            _currentOccupants.Clear();

            int count = Physics2D.OverlapBox(boxCenter, boxSize, transform.eulerAngles.z, _contactFilter, _hits);
            bool hasLanded = false;
            float landingX = bounds.center.x;

            for (int i = 0; i < count; i++)
            {
                Collider2D candidate = _hits[i];
                if (candidate == null || candidate == _collider || !IsPlayerOrClone(candidate))
                {
                    continue;
                }

                bool isNew = !_previousOccupants.Contains(candidate);
                if (isNew && !IsLanding(candidate))
                {
                    continue;
                }

                _currentOccupants.Add(candidate);
                if (isNew)
                {
                    hasLanded = true;
                    landingX = candidate.bounds.center.x;
                }
            }

            (_previousOccupants, _currentOccupants) = (_currentOccupants, _previousOccupants);

            if (hasLanded)
            {
                PlayLandingEffect(landingX);
            }
        }

        private void OnDisable()
        {
            KillAndResetVisuals();
            _previousOccupants.Clear();
            _currentOccupants.Clear();
        }

        private void OnDestroy()
        {
            KillAndResetVisuals();
        }

        public void PlayLandingEffect(float worldLandingX)
        {
            if (_visuals == null)
            {
                return;
            }

            KillAndResetVisuals();

            float dip = _dipDepth + (Mathf.Abs(_platform.Velocity.y) * VERTICAL_DIP_BOOST);
            float side = worldLandingX >= _collider.bounds.center.x ? 1f : -1f;
            Vector3 scalePunch = new Vector3(
                _initialLocalScale.x * _squashAmount.x,
                -_initialLocalScale.y * _squashAmount.y,
                0f);

            Vector3 rotPunch = new Vector3(0f, 0f, -side * _tiltAngle);
            _sequence = DOTween.Sequence()
                .Join(_visuals.DOPunchPosition(Vector3.down * dip, _duration, SPRING_VIBRATO, SPRING_ELASTICITY))
                .Join(_visuals.DOPunchScale(scalePunch, _duration, SPRING_VIBRATO, SPRING_ELASTICITY))
                .Join(_visuals.DOPunchRotation(rotPunch, _duration, SPRING_VIBRATO, SPRING_ELASTICITY))
                .OnComplete(ResetVisuals);
        }

        private bool IsPlayerOrClone(Collider2D candidate)
        {
            return (!string.IsNullOrEmpty(_cloneTag) && candidate.CompareTag(_cloneTag))
                || candidate.TryGetComponent<PlayerController>(out _);
        }

        private bool IsLanding(Collider2D candidate)
        {
            Rigidbody2D body = candidate.attachedRigidbody;
            if (body == null || body.bodyType != RigidbodyType2D.Dynamic)
            {
                return true;
            }

            return body.linearVelocity.y - _platform.Velocity.y <= MAX_RELATIVE_ASCENDING_VELOCITY;
        }

        private void KillAndResetVisuals()
        {
            if (_sequence != null && _sequence.IsActive())
            {
                _sequence.Kill();
            }

            _sequence = null;
            ResetVisuals();
        }

        private void ResetVisuals()
        {
            if (_visuals == null)
            {
                return;
            }

            _visuals.localPosition = _initialLocalPos;
            _visuals.localScale = _initialLocalScale;
            _visuals.localRotation = _initialLocalRot;
        }
    }
}
