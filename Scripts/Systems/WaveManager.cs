using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieSurvival
{
    public class WaveManager : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private ZombieAI zombiePrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private int baseZombiesPerWave = 6;
        [SerializeField] private int additionalZombiesPerWave = 4;
        [SerializeField] private float spawnInterval = 2.0f;
        [SerializeField] private int maxAliveAtOnce = 6;
        [SerializeField] private int countdownSeconds = 3;
        [SerializeField] private float fallbackSpawnRadius = 18f;
        [SerializeField] private PickupItem[] dropPrefabs;
        [SerializeField] private float dropChance = 0.25f;
        [SerializeField] private float pickupSpawnInterval = 8f;
        [SerializeField] private int maxActivePickups = 4;

        public int CurrentWave { get; private set; }
        public int ZombiesRemaining { get; private set; }
        public event Action<int, int, int, string> OnWaveUpdated;

        private bool wavesStarted;
        private int totalWaves = 5, activePickups, activeAlive, spawnIdx;

        private void Start()
        {
            baseZombiesPerWave = 8; additionalZombiesPerWave = 5; maxAliveAtOnce = 8; spawnInterval = 1.8f;
            dropChance = 0.45f; pickupSpawnInterval = 5f; maxActivePickups = 8;
            if (playerTransform == null) playerTransform = FindFirstObjectByType<ThirdPersonController>()?.transform;
            StartCoroutine(PickupLoop());
            if (GameManager.Instance != null) { totalWaves = GameManager.Instance.TargetWavesToWin; GameManager.Instance.OnStateChanged += s => { if (s == GameState.Playing && !wavesStarted) BeginWaves(); }; if (GameManager.Instance.CurrentState == GameState.Playing) BeginWaves(); }
            else BeginWaves();
        }

        private void BeginWaves() { if (!wavesStarted) { wavesStarted = true; StartCoroutine(WaveLoop()); } }

        private IEnumerator WaveLoop()
        {
            for (int wave = 1; wave <= totalWaves; wave++)
            {
                int totalToSpawn = baseZombiesPerWave + (wave - 1) * additionalZombiesPerWave;
                CurrentWave = wave; ZombiesRemaining = totalToSpawn; activeAlive = 0;
                for (int s = Mathf.Max(1, countdownSeconds); s >= 1; s--) { NotifyHUD($"Wave {wave} starts in {s}..."); yield return new WaitForSeconds(1f); }
                NotifyHUD(wave > 1 ? $"WAVE {wave}! WEAPON UPGRADED!" : $"WAVE {wave}!");
                if (playerTransform != null) AudioSource.PlayClipAtPoint(ProceduralAudio.WaveHorn, playerTransform.position, 0.75f);
                yield return new WaitForSeconds(0.8f); NotifyHUD(string.Empty);

                float hpMult = 1f + (wave - 1) * 0.25f, spdMult = 1f + (wave - 1) * 0.07f;
                for (int i = 0; i < totalToSpawn; i++)
                {
                    while (activeAlive >= maxAliveAtOnce) { if (GameManager.Instance?.CurrentState == GameState.Lost) yield break; yield return null; }
                    if (GameManager.Instance != null && (GameManager.Instance.CurrentState == GameState.Lost || GameManager.Instance.CurrentState == GameState.Won)) yield break;
                    if (zombiePrefab != null)
                    {
                        bool isFinalBoss = wave == totalWaves && i == totalToSpawn - 1;
                        float r = UnityEngine.Random.value;
                        ZombieType t = isFinalBoss ? ZombieType.Boss : (wave >= 3 && r < 0.25f) ? ZombieType.Tank : (wave >= 2 && r < 0.6f) ? ZombieType.Runner : ZombieType.Walker;
                        bool isLurker = !isFinalBoss && UnityEngine.Random.value < 0.4f;
                        Vector3 pos = isLurker ? GetPatrolSpawnPos() : GetSpawnPos();
                        Instantiate(zombiePrefab, pos, Quaternion.identity).Initialize(playerTransform, t, hpMult, spdMult, this, isLurker);
                        activeAlive++;
                        if (isFinalBoss)
                        {
                            NotifyHUD("FINAL BOSS APPROACHING!");
                            if (playerTransform != null) AudioSource.PlayClipAtPoint(ProceduralAudio.WaveHorn, playerTransform.position, 0.9f);
                            StartCoroutine(ClearBannerLater(2.5f));
                        }
                    }
                    yield return new WaitForSeconds(spawnInterval);
                }

                while (ZombiesRemaining > 0) { if (GameManager.Instance?.CurrentState == GameState.Lost) yield break; yield return null; }
                if (wave < totalWaves) { NotifyHUD($"Wave {wave} Cleared!"); yield return new WaitForSeconds(1.5f); }
            }
            GameManager.Instance?.WinGame();
        }

        private Vector3 GetPatrolSpawnPos()
        {
            Vector3 pPos = playerTransform != null ? playerTransform.position : Vector3.zero;
            NavMeshPath path = new NavMeshPath();
            for (int tries = 0; tries < 20; tries++)
            {
                float y = UnityEngine.Random.value < 0.35f ? 4.2f : 0.2f;
                Vector2 c = UnityEngine.Random.insideUnitCircle * 18f;
                Vector3 probe = new Vector3(c.x, y, c.y);
                if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 4f, NavMesh.AllAreas)
                    && (hit.position - pPos).sqrMagnitude > 100f
                    && NavMesh.CalculatePath(hit.position, pPos, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete)
                    return hit.position;
            }
            return GetSpawnPos();
        }

        private Vector3 GetSpawnPos()
        {
            if (spawnPoints != null && spawnPoints.Length >= 4)
            {
                int[] order = { 0, 3, 1, 2 };
                Vector3 p = spawnPoints[order[spawnIdx++ % 4]].position;
                return NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : p;
            }
            float a = spawnIdx++ * 2.1f;
            Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * fallbackSpawnRadius;
            return NavMesh.SamplePosition(c, out NavMeshHit h, 5f, NavMesh.AllAreas) ? h.position : c;
        }

        public void NotifyZombieDied(Vector3 pos)
        {
            activeAlive = Mathf.Max(0, activeAlive - 1); ZombiesRemaining = Mathf.Max(0, ZombiesRemaining - 1); NotifyHUD(string.Empty);
            if (dropPrefabs != null && dropPrefabs.Length > 0 && UnityEngine.Random.value <= dropChance)
            {
                var d = ChoosePickup();
                if (d != null) Instantiate(d, pos + Vector3.up * 0.7f, Quaternion.identity);
            }
        }

        private PickupItem ChoosePickup()
        {
            var hp = playerTransform != null ? playerTransform.GetComponent<ThirdPersonController>() : null;
            if (hp != null && hp.CurrentHealth < hp.MaxHealth * 0.7f && UnityEngine.Random.value < 0.75f)
            {
                foreach (var item in dropPrefabs)
                    if (item != null && item.name.IndexOf("Health", StringComparison.OrdinalIgnoreCase) >= 0) return item;
            }
            return dropPrefabs[UnityEngine.Random.Range(0, dropPrefabs.Length)];
        }

        private IEnumerator PickupLoop()
        {
            while (true)
            {
                yield return new WaitForSeconds(pickupSpawnInterval);
                if (GameManager.Instance?.CurrentState != GameState.Playing || dropPrefabs == null || dropPrefabs.Length == 0 || activePickups >= maxActivePickups) continue;
                Vector2 c = UnityEngine.Random.insideUnitCircle * 14f;
                Vector3 center = playerTransform != null ? playerTransform.position : Vector3.zero;
                if (!NavMesh.SamplePosition(center + new Vector3(c.x, 0f, c.y), out NavMeshHit hit, 6f, NavMesh.AllAreas)) continue;
                NavMeshPath pPath = new NavMeshPath();
                if (!NavMesh.CalculatePath(hit.position, center, NavMesh.AllAreas, pPath) || pPath.status != NavMeshPathStatus.PathComplete) continue;
                var p = ChoosePickup();
                if (p == null) continue;
                activePickups++;
                Instantiate(p, hit.position + Vector3.up * 0.75f, Quaternion.identity).OnCollected += () => activePickups = Mathf.Max(0, activePickups - 1);
            }
        }

        private IEnumerator ClearBannerLater(float delay) { yield return new WaitForSeconds(delay); NotifyHUD(string.Empty); }
        private void NotifyHUD(string banner) => OnWaveUpdated?.Invoke(CurrentWave, totalWaves, ZombiesRemaining, banner);
    }
}
