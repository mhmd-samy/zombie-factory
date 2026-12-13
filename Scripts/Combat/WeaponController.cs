using System;
using System.Collections;
using UnityEngine;

namespace ZombieSurvival
{
    public class WeaponController : MonoBehaviour
    {
        [SerializeField] private int damage = 25;
        [SerializeField] private float fireRate = 6f;
        [SerializeField] private float range = 80f;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField] private int magazineSize = 15, startingReserveAmmo = 60, maxReserveAmmo = 150;
        [SerializeField] private float reloadDuration = 1.4f;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private LineRenderer tracerPrefab;
        [SerializeField] private ParticleSystem muzzleFlash;
        [SerializeField] private Light muzzleLight;
        [SerializeField] private GameObject hitImpactPrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shootClip, reloadClip, emptyClip;

        public int CurrentMagazine { get; private set; }
        public int ReserveAmmo { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }
        public event Action<int, int, bool> OnAmmoChanged;
        public event Action OnEnemyHit, OnHeadshot;

        private float nextFireTime, lastEmptyTime, baseRate, baseReload;
        private int baseDmg, baseMag, appliedWave = 1;
        private Coroutine lightRoutine;
        private WaveManager waveManager;
        private AudioClip[] shotClips;
        private AudioClip reloadOutClip, reloadInClip, reloadChargeClip;

        private void Awake()
        {
            baseDmg = damage; baseRate = fireRate; baseMag = magazineSize; baseReload = reloadDuration;
            shotClips = Resources.LoadAll<AudioClip>("Audio/Weapon/Shots");
            reloadOutClip = Resources.Load<AudioClip>("Audio/Weapon/ReloadOut");
            reloadInClip = Resources.Load<AudioClip>("Audio/Weapon/ReloadIn");
            reloadChargeClip = Resources.Load<AudioClip>("Audio/Weapon/ReloadCharge");
            if (emptyClip == null) emptyClip = Resources.Load<AudioClip>("Audio/Weapon/Empty");
        }
        private void OnEnable() { waveManager = FindFirstObjectByType<WaveManager>(); if (waveManager != null) waveManager.OnWaveUpdated += OnWave; }
        private void OnDisable() { if (waveManager != null) waveManager.OnWaveUpdated -= OnWave; }

        private void Start()
        {
            if (aimCamera == null) aimCamera = Camera.main;
            if (muzzleLight != null) muzzleLight.enabled = false;
            CurrentMagazine = magazineSize; ReserveAmmo = startingReserveAmmo; NotifyAmmo();
        }

        private void OnWave(int wave, int _, int __, string ___)
        {
            if (wave <= appliedWave) return;
            appliedWave = wave;
            damage = Mathf.RoundToInt(baseDmg * (1f + (wave - 1) * 0.2f));
            fireRate = baseRate * (1f + (wave - 1) * 0.1f);
            magazineSize = baseMag + (wave - 1) * 3;
            reloadDuration = Mathf.Max(0.8f, baseReload - (wave - 1) * 0.1f);
            CurrentMagazine = magazineSize; ReserveAmmo = Mathf.Min(maxReserveAmmo, ReserveAmmo + 15);
            NotifyAmmo();
        }

        private void Update()
        {
            if (GameManager.Instance?.CurrentState != GameState.Playing || IsReloading) return;
            if (InputHelper.GetReloadDown() && CurrentMagazine < magazineSize && ReserveAmmo > 0) { StartCoroutine(Reload()); return; }
            if (InputHelper.GetFireHeld() && Time.time >= nextFireTime) Shoot();
        }

        private void Shoot()
        {
            if (CurrentMagazine <= 0)
            {
                if (Time.time - lastEmptyTime > 0.35f) { lastEmptyTime = Time.time; Play(emptyClip != null ? emptyClip : ProceduralAudio.Empty, 0.65f); }
                return;
            }
            nextFireTime = Time.time + 1f / Mathf.Max(0.1f, fireRate);
            CurrentMagazine--; NotifyAmmo();
            if (muzzleFlash != null) muzzleFlash.Play();
            if (muzzleLight != null) { if (lightRoutine != null) StopCoroutine(lightRoutine); lightRoutine = StartCoroutine(FlashLight()); }
            AudioClip shot = (shotClips != null && shotClips.Length > 0) ? shotClips[UnityEngine.Random.Range(0, shotClips.Length)] : (shootClip != null ? shootClip : ProceduralAudio.Gunshot);
            ThirdPersonCamera.Shake(0.11f); ThirdPersonCamera.Recoil(0.5f); Play(shot, 0.72f);
            ZombieAI.AlertNearby(transform.position, 15f);

            Vector3 start = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
            Ray ray = aimCamera != null ? aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)) : new Ray(start, transform.forward);
            Vector3 end = ray.origin + ray.direction * range;

            RaycastHit[] hits = Physics.RaycastAll(ray, range, hitMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            bool foundHit = false;
            RaycastHit hit = default;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.GetComponentInParent<ThirdPersonController>() != null) continue;
                hit = hits[i]; foundHit = true; break;
            }
            if (foundHit)
            {
                end = hit.point;
                var z = hit.collider.GetComponentInParent<ZombieAI>();
                if (z != null)
                {
                    bool hs = z.IsHeadHit(hit.point);
                    z.TakeDamage(hs ? damage * 2 : damage, hs);
                    if (hs) OnHeadshot?.Invoke();
                    else OnEnemyHit?.Invoke();
                }
                else { var b = hit.collider.GetComponentInParent<ExplosiveBarrel>(); if (b != null) { b.TakeDamage(damage); OnEnemyHit?.Invoke(); } }
                if (hitImpactPrefab != null) Destroy(Instantiate(hitImpactPrefab, hit.point, Quaternion.LookRotation(hit.normal)), 1.5f);
            }
            if (tracerPrefab != null) StartCoroutine(Tracer(start, end));
        }

        private IEnumerator FlashLight() { muzzleLight.enabled = true; yield return new WaitForSeconds(0.05f); muzzleLight.enabled = false; }
        private IEnumerator Reload()
        {
            IsReloading = true; ReloadProgress = 0f; NotifyAmmo();
            float elapsed = 0f;
            bool s1 = false, s2 = false;
            if (reloadOutClip != null) Play(reloadOutClip, 0.75f);
            else Play(reloadClip != null ? reloadClip : ProceduralAudio.Reload, 0.75f);
            while (elapsed < reloadDuration)
            {
                elapsed += Time.deltaTime;
                ReloadProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, reloadDuration));
                if (reloadOutClip != null && !s1 && ReloadProgress >= 0.4f) { s1 = true; if (reloadInClip != null) Play(reloadInClip, 0.75f); }
                if (reloadOutClip != null && !s2 && ReloadProgress >= 0.75f) { s2 = true; if (reloadChargeClip != null) Play(reloadChargeClip, 0.75f); }
                yield return null;
            }
            int loaded = Mathf.Min(magazineSize - CurrentMagazine, ReserveAmmo);
            CurrentMagazine += loaded; ReserveAmmo -= loaded; IsReloading = false; ReloadProgress = 0f; NotifyAmmo();
        }

        private IEnumerator Tracer(Vector3 s, Vector3 e) { var t = Instantiate(tracerPrefab); t.positionCount = 2; t.SetPosition(0, s); t.SetPosition(1, e); yield return new WaitForSeconds(0.04f); if (t != null) Destroy(t.gameObject); }
        public bool AddAmmo(int amount) { if (amount <= 0 || ReserveAmmo >= maxReserveAmmo) return false; ReserveAmmo = Mathf.Min(maxReserveAmmo, ReserveAmmo + amount); NotifyAmmo(); return true; }
        private void NotifyAmmo() => OnAmmoChanged?.Invoke(CurrentMagazine, ReserveAmmo, IsReloading);
        private void Play(AudioClip c, float v) { if (audioSource != null && c != null) { audioSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f); audioSource.PlayOneShot(c, v); } }
    }
}
