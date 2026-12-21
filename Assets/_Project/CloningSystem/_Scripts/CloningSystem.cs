using Clone;
using UnityEngine;
using System.Collections;
using Iterations.Events;
using Unity.VisualScripting;

public class CloningSystem : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private GameObject ghostPrefabe;
    [SerializeField] private ParticleSystem spawnEffect;
    [SerializeField] private int firstCloneTime = 5;
    [SerializeField] private int cloneSpawningTime = 5;
    [SerializeField, Range(1, 10)] private int captureEveryNFrames = 2;
    [SerializeField] private int maxRecordTime = 500;

    [Header("events Channels")]
    [SerializeField] private VoidEventChannelSO onLoseTriggered;
    [SerializeField] private VoidEventChannelSO onJumpTriggered;
    [SerializeField] private BoolEventChannelSO GroundedChanged;
    [SerializeField] private FloatEventChannelSO _currentSpawnTimerChangedChannel;

    [Tooltip("the remaining time to spawn a clone")]
    private float _currentSpawnTimer = 0;
    [Tooltip("the carruent time interval between every clone")]
    private float _currentTime;
    private ReplaySystem _system;

    private float _normalizedTimeToSpawn => _currentSpawnTimer / _currentTime;
    private void Awake()
    {
        _system = new ReplaySystem(this, true);
    }

    private void OnEnable()
    {
        if (onLoseTriggered != null) onLoseTriggered.OnEventRaised += HandleOnLoseTriggered;
        if (onJumpTriggered != null) onJumpTriggered.OnEventRaised += RecordPlayerJump;
        if (GroundedChanged != null) GroundedChanged.OnEventRaised += RecordPlayerGrounded;
        
    }

    private void OnDisable()
    {
        if (onLoseTriggered != null) onLoseTriggered.OnEventRaised -= HandleOnLoseTriggered;
        if (onJumpTriggered != null) onJumpTriggered.OnEventRaised -= RecordPlayerJump;
        if (GroundedChanged != null) GroundedChanged.OnEventRaised -= RecordPlayerGrounded;
    }

    private void HandleOnLoseTriggered()
    {
        _system.FinishRun();
    }

    void Start()
    {
        _currentTime = firstCloneTime;
        _currentSpawnTimer = _currentTime;
        _currentTime = cloneSpawningTime;
        _system.StartRun(player, captureEveryNFrames, maxRecordTime);
        //InvokeRepeating("SpawnClone", firstCloneTime, cloneSpawningTime);
    }


    private void Update()
    {
        if(_currentSpawnTimer > 0)
        {
            _currentSpawnTimer -= Time.deltaTime;
            _currentSpawnTimerChangedChannel.RaiseEvent(_normalizedTimeToSpawn);
            if (_currentSpawnTimer <= 0 )
            {
                SpawnClone();
                _currentSpawnTimer = _currentTime;
            }
        }
    }

    public void RecordPlayerJump()
    {
        _system?.NotifyPlayerJump();
    }

    
    public void RecordPlayerGrounded(bool value)
    {
        if (value)
        {
            _system?.NotifyPlayerGrounded();
        }
    }

    void SpawnClone()
    {
        GameObject obj = Instantiate(ghostPrefabe);
        _system.PlayRecording(obj);
        
        StartCoroutine(SpawnEffect(obj));
    }

    IEnumerator SpawnEffect(GameObject obj)
    {
        yield return new WaitForSeconds(.2f);
        obj.GetComponentInChildren<SpriteRenderer>().enabled = true;

        if (spawnEffect != null)
        {
            Instantiate(spawnEffect, obj.transform.position, Quaternion.identity);
        }
    }
}
