using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieSurvival
{
    public enum ZombieType { Walker, Runner, Tank, Boss }

    [RequireComponent(typeof(NavMeshAgent), typeof(CapsuleCollider))]
    public class ZombieAI : MonoBehaviour
    {
        [SerializeField] private ZombieType zombieType = ZombieType.Walker;
        [SerializeField] private int baseHealth = 80;
        [SerializeField] private float baseSpeed = 3.5f;
        [SerializeField] private int attackDamage = 20;
        [SerializeField] private float attackRange = 2.35f;
        [SerializeField] private float attackCooldown = 0.95f;
        [SerializeField] private int scoreReward = 100;
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Transform visualRoot, leftArm, rightArm;
        [SerializeField] private Color hitFlashColor = Color.red;
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject modelPrefab;
        [SerializeField] private GameObject runnerModelPrefab;
        [SerializeField] private GameObject tankModelPrefab;

        private NavMeshAgent agent;
        private Collider[] colliders;
        private Transform targetPlayer;
        private ThirdPersonController playerHealth;
        private WaveManager waveManager;
        private int currentHealth, maxHealth;
        private float lastAttackTime = -10f, animPhase, nextGroanTime, hpBarHideTime, nextPatrolTime, normalSpeed;
        private bool isDead, isAlerted = true;
        private MaterialPropertyBlock propBlock;
        private Color originalColor = new(0.28f, 0.55f, 0.25f);
        private Vector3 flankOffset, patrolAnchor;
        private Coroutine flashRoutine;
        private string curAnim;
        private Transform hpBarRoot, hpBarFill, headBone;
        private static Material hpBgMat, hpFillMat;
        private static AudioClip[] groanClips, attackClips, deathClips, hitClips;
        private static bool sfxLoaded;
        private static readonly List<ZombieAI> Active = new();
        public static IReadOnlyList<ZombieAI> AllActive => Active;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int SpeedHash = Animator.StringToHash("Speed"), AttackHash = Animator.StringToHash("Attack"), DieHash = Animator.StringToHash("Die");

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>(); colliders = GetComponentsInChildren<Collider>();
            propBlock = new MaterialPropertyBlock(); animPhase = Random.Range(0f, Mathf.PI * 2f);
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        }


        private void SpawnModel(ZombieType type)
        {
            GameObject prefab = type == ZombieType.Runner && runnerModelPrefab != null ? runnerModelPrefab
                : (type == ZombieType.Tank || type == ZombieType.Boss) && tankModelPrefab != null ? tankModelPrefab
                : modelPrefab;
            if (prefab == null || visualRoot == null) return;
            foreach (Transform c in visualRoot) c.gameObject.SetActive(false);
            var m = Instantiate(prefab, visualRoot);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one * 1.35f;
            bodyRenderer = m.GetComponentInChildren<Renderer>();
            animator = m.GetComponentInChildren<Animator>();
            if (animator != null) { animator.applyRootMotion = false; headBone = animator.GetBoneTransform(HumanBodyBones.Head); }
            var cap = GetComponent<CapsuleCollider>();
            if (cap != null && cap.height < 2.3f) { cap.height = 2.4f; cap.center = new Vector3(0f, 1.2f, 0f); }
        }

        public void Initialize(Transform player, ZombieType type, float healthMult, float speedMult, WaveManager manager, bool startPatrolling = false)
        {
            if (!sfxLoaded)
            {
                sfxLoaded = true;
                groanClips = Resources.LoadAll<AudioClip>("Audio/Zombie/Groan");
                attackClips = Resources.LoadAll<AudioClip>("Audio/Zombie/Attack");
                deathClips = Resources.LoadAll<AudioClip>("Audio/Zombie/Death");
                hitClips = Resources.LoadAll<AudioClip>("Audio/Zombie/Hit");
            }
            targetPlayer = player; playerHealth = player != null ? player.GetComponent<ThirdPersonController>() : null;
            waveManager = manager; zombieType = type;
            SpawnModel(type);

            attackDamage = 12;
            float th = 1f, ts = 1f, scale = 1f;
            if (type == ZombieType.Walker) originalColor = Color.white;
            else if (type == ZombieType.Runner) { th = 0.75f; ts = 1.35f; scale = 0.92f; scoreReward = 140; originalColor = new Color(1f, 0.65f, 0.55f); }
            else if (type == ZombieType.Tank) { th = 2.0f; ts = 0.85f; scale = 1.38f; attackDamage = 18; scoreReward = 250; originalColor = new Color(0.75f, 0.65f, 1f); }
            else { th = 4.5f; ts = 0.95f; scale = 1.32f; attackDamage = 26; scoreReward = 1000; originalColor = new Color(1f, 0.35f, 0.35f); }

            SetColor(originalColor);
            maxHealth = currentHealth = Mathf.Max(1, Mathf.RoundToInt(baseHealth * th * healthMult));
            nextGroanTime = Time.time + Random.Range(3f, 9f);
            BuildHpBar();
            if (type == ZombieType.Boss && hpBarRoot != null) { hpBarRoot.localScale = new Vector3(1.1f, 0.14f, 1f); hpBarRoot.gameObject.SetActive(true); hpBarHideTime = float.MaxValue; }
            normalSpeed = baseSpeed * ts * speedMult * Random.Range(0.9f, 1.12f);
            isAlerted = !startPatrolling;
            patrolAnchor = transform.position;
            agent.speed = isAlerted ? normalSpeed : normalSpeed * 0.42f;
            agent.radius = 0.25f;
            agent.avoidancePriority = Random.Range(20, 80);
            agent.stoppingDistance = 1.9f;
            float a = Active.Count * 2.1f + Random.Range(-0.3f, 0.3f);
            flankOffset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.2f;
            transform.localScale = type == ZombieType.Boss ? new Vector3(1.75f, 1.32f, 1.75f) : Vector3.one * scale;
        }

        public static void AlertNearby(Vector3 noisePos, float radius)
        {
            float rSq = radius * radius;
            for (int i = 0; i < Active.Count; i++)
            {
                var z = Active[i];
                if (z != null && !z.isDead && !z.isAlerted && (z.transform.position - noisePos).sqrMagnitude <= rSq)
                    z.Alert();
            }
        }

        public void Alert()
        {
            if (isAlerted || isDead) return;
            isAlerted = true;
            if (agent != null) agent.speed = normalSpeed;
            PlayZombieSfx(groanClips, ProceduralAudio.ZombieGroan, 0.55f);
        }

        private void Update()
        {
            if (isDead || targetPlayer == null) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) { if (agent.isOnNavMesh) agent.isStopped = true; return; }
            if (agent.isOnNavMesh)
            {
                agent.isStopped = false;
                if (!agent.isOnOffMeshLink)
                {
                    float dist = Vector3.Distance(transform.position, targetPlayer.position);
                    if (!isAlerted)
                    {
                        if (dist <= 11f) Alert();
                        else if (Time.time >= nextPatrolTime)
                        {
                            nextPatrolTime = Time.time + Random.Range(3f, 6f);
                            Vector2 r = Random.insideUnitCircle * 5.5f;
                            if (NavMesh.SamplePosition(patrolAnchor + new Vector3(r.x, 0f, r.y), out NavMeshHit ph, 3f, NavMesh.AllAreas))
                                agent.SetDestination(ph.position);
                        }
                    }
                    else
                    {
                        bool diffFloor = Mathf.Abs(targetPlayer.position.y - transform.position.y) > 0.6f;
                        float flankWeight = diffFloor ? 0f : Mathf.Clamp01((dist - 2.5f) / 6f);
                        if (dist > 1.9f || diffFloor)
                        {
                            Vector3 dest = targetPlayer.position + flankOffset * flankWeight;
                            if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                                agent.SetDestination(hit.position);
                            else
                                agent.SetDestination(targetPlayer.position);
                        }
                        else
                        {
                            agent.ResetPath();
                            Vector3 awayFromPlayer = transform.position - targetPlayer.position; awayFromPlayer.y = 0f;
                            if (awayFromPlayer.sqrMagnitude > 0.001f && dist < 1.85f)
                                agent.Move(awayFromPlayer.normalized * (1.85f - dist) * 4f * Time.deltaTime);
                        }
                    }

                    if (Mathf.Abs(agent.velocity.y) < 0.25f)
                    {
                        foreach (var other in Active)
                        {
                            if (other == this || other == null || other.isDead) continue;
                            Vector3 away = transform.position - other.transform.position; away.y = 0f;
                            float sepDist = away.magnitude;
                            if (sepDist > 0.001f && sepDist < 1.2f) agent.Move(away.normalized * (1.2f - sepDist) * 2f * Time.deltaTime);
                        }
                    }
                }
            }

            float speed = agent.isOnOffMeshLink ? agent.speed : agent.velocity.magnitude;
            if (animator != null)
            {
                if (Time.time - lastAttackTime < 0.7f) PlayAnim("Z_Attack");
                else if (speed > 0.2f) PlayAnim(zombieType == ZombieType.Runner ? "Z_Run_InPlace" : "Z_Walk_InPlace");
                else PlayAnim("Z_Idle");
            }
            else
            {
                float t = Time.time * (zombieType == ZombieType.Runner ? 9f : 5.5f) + animPhase, b = Mathf.Clamp01(speed / 2f);
                if (visualRoot != null) { visualRoot.localRotation = Quaternion.Euler(8f * b, 0f, Mathf.Sin(t) * 6f * b); visualRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(t)) * 0.08f * b, 0f); }
                float aw = Mathf.Sin(t * 1.2f) * 14f * b;
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-15f + aw, 0f, 0f);
                if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-15f - aw, 0f, 0f);
            }

            if (hpBarRoot != null && hpBarRoot.gameObject.activeSelf)
            {
                if (Time.time > hpBarHideTime) hpBarRoot.gameObject.SetActive(false);
                else if (Camera.main != null) hpBarRoot.rotation = Quaternion.LookRotation(hpBarRoot.position - Camera.main.transform.position, Vector3.up);
            }

            Vector3 d = targetPlayer.position - transform.position;
            if (Time.time >= nextGroanTime && d.sqrMagnitude < 256f)
            {
                nextGroanTime = Time.time + Random.Range(5f, 11f);
                PlayZombieSfx(groanClips, ProceduralAudio.ZombieGroan, 0.35f);
            }
            if (isAlerted && new Vector2(d.x, d.z).magnitude <= attackRange && Mathf.Abs(d.y) < 2.2f)
            {
                Vector3 dir = new(d.x, 0f, d.z);
                if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
                if (Time.time - lastAttackTime >= attackCooldown)
                {
                    lastAttackTime = Time.time;
                    if (animator != null) PlayAnim("Z_Attack");
                    PlayZombieSfx(attackClips, null, 0.6f);
                    (playerHealth ??= targetPlayer.GetComponent<ThirdPersonController>())?.TakeDamage(attackDamage);
                }
            }
        }

        public bool IsHeadHit(Vector3 hitPoint)
        {
            float s = transform.localScale.y;
            if (headBone != null)
            {
                Vector3 headCenter = headBone.position + Vector3.up * (0.08f * s);
                return Vector3.Distance(hitPoint, headCenter) <= 0.32f * s && hitPoint.y >= headBone.position.y - 0.08f * s;
            }
            return hitPoint.y >= transform.position.y + 1.95f * s;
        }

        public void TakeDamage(int amount, bool headshot = false)
        {
            if (isDead || amount <= 0) return;
            if (!isAlerted) Alert();
            currentHealth -= amount;
            if (headshot && currentHealth <= 0) scoreReward += 50;
            if (hpBarRoot != null && hpBarFill != null && maxHealth > 0)
            {
                float ratio = Mathf.Clamp01((float)currentHealth / maxHealth);
                hpBarRoot.gameObject.SetActive(ratio > 0f);
                hpBarHideTime = zombieType == ZombieType.Boss ? float.MaxValue : Time.time + 2.5f;
                hpBarFill.localScale = new Vector3(Mathf.Max(0.001f, ratio * 0.96f), 0.72f, 1f);
                hpBarFill.localPosition = new Vector3((ratio - 1f) * 0.48f, 0f, -0.01f);
            }
            if (agent != null && agent.isOnNavMesh && targetPlayer != null)
            {
                Vector3 kb = transform.position - targetPlayer.position; kb.y = 0f;
                if (kb.sqrMagnitude > 0.001f) agent.Move(kb.normalized * 0.22f);
            }
            PlayZombieSfx(hitClips, ProceduralAudio.ZombieHit, 0.55f);
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine());
            if (currentHealth <= 0) StartCoroutine(DieRoutine());
        }

        private IEnumerator FlashRoutine() { SetColor(hitFlashColor); yield return new WaitForSeconds(0.08f); SetColor(originalColor); }
        private void SetColor(Color c) { if (bodyRenderer == null) return; bodyRenderer.GetPropertyBlock(propBlock); propBlock.SetColor(BaseColorId, c); propBlock.SetColor(LegacyColorId, c); bodyRenderer.SetPropertyBlock(propBlock); }

        private void PlayAnim(string state) { if (curAnim != state) { curAnim = state; animator.CrossFadeInFixedTime(state, 0.15f); } }

        private void BuildHpBar()
        {
            if (hpBarRoot != null) return;
            Shader unlit = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (hpBgMat == null) { hpBgMat = new Material(unlit) { color = new Color(0.08f, 0.08f, 0.1f) }; }
            if (hpFillMat == null) { hpFillMat = new Material(unlit) { color = new Color(0.9f, 0.22f, 0.2f) }; }

            var root = new GameObject("HPBar");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            root.transform.localScale = new Vector3(0.85f, 0.11f, 1f);

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(root.transform, false);
            bg.GetComponent<Renderer>().sharedMaterial = hpBgMat;

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(fill.GetComponent<Collider>());
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(0.96f, 0.72f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = hpFillMat;

            hpBarRoot = root.transform;
            hpBarFill = fill.transform;
            root.SetActive(false);
        }

        private void PlayZombieSfx(AudioClip[] pool, AudioClip fallback, float vol)
        {
            AudioClip clip = (pool != null && pool.Length > 0) ? pool[Random.Range(0, pool.Length)] : fallback;
            if (clip == null) return;
            var go = new GameObject("ZombieSFX");
            go.transform.position = transform.position;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = vol; s.pitch = Random.Range(0.9f, 1.12f); s.spatialBlend = 0.65f; s.minDistance = 4f; s.maxDistance = 28f;
            s.Play();
            Destroy(go, clip.length + 0.1f);
        }

        private IEnumerator DieRoutine()
        {
            if (isDead) yield break;
            isDead = true;
            PlayZombieSfx(deathClips, null, 0.65f);
            if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);
            if (agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
            agent.enabled = false;
            foreach (Collider c in colliders) if (c != null) c.enabled = false;
            GameManager.Instance?.RegisterKill(scoreReward);
            waveManager?.NotifyZombieDied(transform.position);

            if (animator != null) { PlayAnim("Z_FallingBack"); yield return new WaitForSeconds(1.3f); }
            else
            {
                Quaternion sr = transform.rotation, er = sr * Quaternion.Euler(-85f, 0f, 0f); Vector3 sp = transform.position;
                for (float t = 0f; t < 0.45f; t += Time.deltaTime) { float p = t / 0.45f; transform.rotation = Quaternion.Slerp(sr, er, p); transform.position = Vector3.Lerp(sp, sp + Vector3.down * 0.25f, p); yield return null; }
                yield return new WaitForSeconds(0.35f);
            }
            Destroy(gameObject);
        }
    }
}
