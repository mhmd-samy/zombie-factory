using System.Collections;
using UnityEngine;

namespace ZombieSurvival
{
    public class ExplosiveBarrel : MonoBehaviour
    {
        [SerializeField] private int health = 40, explosionDamage = 130;
        [SerializeField] private float explosionRadius = 6.5f, respawnSeconds = 25f;
        [SerializeField] private GameObject explosionVfxPrefab;

        private int currentHealth;
        private bool exploded;
        private Renderer[] renderers;
        private Collider[] colliders;

        private static AudioClip explosionClip;

        private void Awake()
        {
            currentHealth = health; renderers = GetComponentsInChildren<Renderer>(); colliders = GetComponentsInChildren<Collider>();
            if (explosionClip == null) explosionClip = Resources.Load<AudioClip>("Audio/Weapon/Explosion");
        }

        public void TakeDamage(int amount)
        {
            if (exploded || amount <= 0) return;
            if ((currentHealth -= amount) <= 0)
            {
                exploded = true;
                if (explosionVfxPrefab != null) Destroy(Instantiate(explosionVfxPrefab, transform.position + Vector3.up * 0.6f, Quaternion.identity), 2f);
                var clip = explosionClip != null ? explosionClip : ProceduralAudio.Explosion;
                var sfx = new GameObject("ExplosionSFX");
                sfx.transform.position = transform.position;
                var src = sfx.AddComponent<AudioSource>();
                src.clip = clip; src.volume = 1f; src.spatialBlend = 0.25f; src.minDistance = 12f; src.maxDistance = 65f;
                src.Play();
                Destroy(sfx, clip != null ? clip.length + 0.1f : 2f);
                ThirdPersonCamera.Shake(0.45f);
                foreach (Collider hit in Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Ignore))
                    hit.GetComponentInParent<ZombieAI>()?.TakeDamage(explosionDamage);
                if (respawnSeconds > 0f) StartCoroutine(Respawn()); else Destroy(gameObject);
            }
        }

        private IEnumerator Respawn() { SetState(false); yield return new WaitForSeconds(respawnSeconds); currentHealth = health; exploded = false; SetState(true); }
        private void SetState(bool a) { foreach (var r in renderers) if (r != null) r.enabled = a; foreach (var c in colliders) if (c != null) c.enabled = a; }
    }
}
