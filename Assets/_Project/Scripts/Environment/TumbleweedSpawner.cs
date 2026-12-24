using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Object-pooled ambient tumbleweed spawner.
    /// Spawns a tumbleweed across varied wind-swept desert paths at random intervals
    /// between 60 and 90 seconds (configurable in Inspector).
    /// </summary>
    public class TumbleweedSpawner : MonoBehaviour, IAmbientWorldEvent
    {
        [Serializable]
        public struct WindTrajectory
        {
            public string label;
            public Vector3 startPoint;
            public Vector3 midControlPoint;
            public Vector3 endPoint;
        }

        [Header("Pool & Prefab")]
        [SerializeField] private TumbleweedController tumbleweedPrefab;
        [SerializeField] private int poolSize = 2;
        [SerializeField] private Terrain desertTerrain;

        [Header("Timing (60s - 90s random interval)")]
        [SerializeField] private float minIntervalSeconds = 60f;
        [SerializeField] private float maxIntervalSeconds = 90f;
        [SerializeField] private bool randomizeInitialDelay = true;

        [Header("Motion Variation")]
        [SerializeField] private float minSpeed = 2.4f;
        [SerializeField] private float maxSpeed = 4.1f;
        [SerializeField] private float minScale = 0.65f;
        [SerializeField] private float maxScale = 1.05f;

        [Header("Trajectories")]
        [SerializeField] private WindTrajectory[] trajectories;

        private readonly Queue<TumbleweedController> _pool = new Queue<TumbleweedController>();
        private float _timer;
        private float _nextInterval;
        private int _lastTrajectoryIndex = -1;
        private bool _enabled = true;

        public string EventName => "Desert Tumbleweed";
        public bool IsActive => _enabled;

        private void Awake()
        {
            EnsureDefaultTrajectories();
            WarmPool();
            ScheduleNext(isInitial: true);
        }

        private void EnsureDefaultTrajectories()
        {
            if (trajectories != null && trajectories.Length > 0) return;

            trajectories = new[]
            {
                new WindTrajectory
                {
                    label = "Near Trail Left-to-Right",
                    startPoint = new Vector3(-22f, 0f, 13f),
                    midControlPoint = new Vector3(0f, 0f, 16.5f),
                    endPoint = new Vector3(24f, 0f, 14f)
                },
                new WindTrajectory
                {
                    label = "Mid Trail Diagonal Drift",
                    startPoint = new Vector3(-28f, 0f, 22f),
                    midControlPoint = new Vector3(-2f, 0f, 25.5f),
                    endPoint = new Vector3(28f, 0f, 19f)
                },
                new WindTrajectory
                {
                    label = "Foreground Breeze Right-to-Left",
                    startPoint = new Vector3(22f, 0f, 10.5f),
                    midControlPoint = new Vector3(1f, 0f, 13.0f),
                    endPoint = new Vector3(-22f, 0f, 11.5f)
                },
                new WindTrajectory
                {
                    label = "Far Desert Crossing",
                    startPoint = new Vector3(-34f, 0f, 34f),
                    midControlPoint = new Vector3(3f, 0f, 31f),
                    endPoint = new Vector3(34f, 0f, 36f)
                }
            };
        }

        private void WarmPool()
        {
            if (tumbleweedPrefab == null) return;
            for (int i = 0; i < Mathf.Max(1, poolSize); i++)
            {
                TumbleweedController instance = Instantiate(tumbleweedPrefab, transform);
                instance.name = $"Tumbleweed_Pooled_{i}";
                instance.gameObject.SetActive(false);
                _pool.Enqueue(instance);
            }
        }

        private void Update()
        {
            if (!_enabled) return;

            _timer += Time.deltaTime;
            if (_timer >= _nextInterval)
            {
                TriggerNow();
                ScheduleNext(isInitial: false);
            }
        }

        private void ScheduleNext(bool isInitial)
        {
            _timer = 0f;
            float low = Mathf.Max(5f, minIntervalSeconds);
            float high = Mathf.Max(low + 1f, maxIntervalSeconds);
            _nextInterval = randomizeInitialDelay || !isInitial
                ? UnityEngine.Random.Range(low, high)
                : low;
        }

        public void EnableEvent() => _enabled = true;
        public void DisableEvent() => _enabled = false;

        public void TriggerNow()
        {
            if (_pool.Count == 0 || trajectories == null || trajectories.Length == 0) return;

            int idx = PickTrajectoryIndex();
            WindTrajectory path = trajectories[idx];

            // Slight random lateral/depth jitter so no two crossings look identical
            Vector3 jitterStart = new Vector3(0f, 0f, UnityEngine.Random.Range(-1.5f, 1.5f));
            Vector3 jitterMid = new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f));
            Vector3 jitterEnd = new Vector3(0f, 0f, UnityEngine.Random.Range(-1.5f, 1.5f));

            float speed = UnityEngine.Random.Range(minSpeed, maxSpeed);
            float scale = UnityEngine.Random.Range(minScale, maxScale);

            TumbleweedController tw = _pool.Dequeue();
            tw.Launch(
                path.startPoint + jitterStart,
                path.midControlPoint + jitterMid,
                path.endPoint + jitterEnd,
                speed,
                scale,
                desertTerrain,
                ReturnToPool
            );
        }

        private int PickTrajectoryIndex()
        {
            if (trajectories.Length == 1) return 0;
            int idx;
            int guard = 0;
            do
            {
                idx = UnityEngine.Random.Range(0, trajectories.Length);
                guard++;
            } while (idx == _lastTrajectoryIndex && guard < 8);
            _lastTrajectoryIndex = idx;
            return idx;
        }

        private void ReturnToPool(TumbleweedController tw)
        {
            if (tw != null)
            {
                _pool.Enqueue(tw);
            }
        }
    }
}
