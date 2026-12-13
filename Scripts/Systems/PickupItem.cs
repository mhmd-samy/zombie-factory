using System;
using System.Collections;
using UnityEngine;

namespace ZombieSurvival
{
    public enum PickupType { Health, Ammo }

    public class PickupItem : MonoBehaviour
    {
        [SerializeField] private PickupType pickupType = PickupType.Health;
        [SerializeField] private int amount = 30;
        [SerializeField] private float respawnSeconds = 15f, rotateSpeed = 90f, bobHeight = 0.15f, bobSpeed = 2.5f;
        [SerializeField] private GameObject collectVfxPrefab;
        [SerializeField] private AudioClip pickupClip;

        public event Action OnCollected;
        private Vector3 startPos;
        private Collider triggerCol;
        private Renderer[] renderers;
        private bool available = true;

        private void Awake()
        {
            startPos = transform.position;
            triggerCol = GetComponent<Collider>();
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            renderers = BuildModel().GetComponentsInChildren<Renderer>();
        }

        private Transform BuildModel()
        {
            var root = new GameObject("PickupModel").transform;
            root.SetParent(transform, false);
            Shader std = Shader.Find("Standard");
            if (pickupType == PickupType.Health)
            {
                var white = MakeMat(std, new Color(0.94f, 0.96f, 0.98f), 0.35f, false);
                var red = MakeMat(std, new Color(0.95f, 0.14f, 0.14f), 0.3f, true);
                var dark = MakeMat(std, new Color(0.2f, 0.22f, 0.25f), 0.4f, false);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.56f, 0.38f, 0.22f), white);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.23f, 0f), new Vector3(0.22f, 0.06f, 0.08f), dark);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.24f, 0.075f, 0.245f), red);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.075f, 0.24f, 0.245f), red);
            }
            else
            {
                var olive = MakeMat(std, new Color(0.24f, 0.33f, 0.18f), 0.25f, false);
                var lid = MakeMat(std, new Color(0.18f, 0.24f, 0.14f), 0.3f, false);
                var brass = MakeMat(std, new Color(0.95f, 0.76f, 0.2f), 0.75f, true);
                Part(root, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.58f, 0.30f, 0.28f), olive);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.62f, 0.07f, 0.32f), lid);
                Part(root, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.60f, 0.06f, 0.295f), brass);
                for (int i = -1; i <= 1; i++)
                    Part(root, PrimitiveType.Cylinder, new Vector3(i * 0.11f, 0.23f, 0f), new Vector3(0.055f, 0.07f, 0.055f), brass);
            }
            return root;
        }

        private static void Part(Transform p, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material MakeMat(Shader s, Color c, float gloss, bool glow)
        {
            var m = new Material(s) { color = c };
            m.SetFloat("_Glossiness", gloss);
            if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.65f); }
            return m;
        }

        private void Update()
        {
            if (!available) return;
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            transform.position = startPos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!available) return;
            bool ok = pickupType == PickupType.Health
                ? (other.GetComponentInParent<ThirdPersonController>()?.Heal(amount) ?? false)
                : (other.GetComponentInParent<WeaponController>()?.AddAmmo(amount) ?? false);
            if (!ok) return;
            if (collectVfxPrefab != null) Destroy(Instantiate(collectVfxPrefab, transform.position, Quaternion.identity), 2f);
            AudioSource.PlayClipAtPoint(pickupClip != null ? pickupClip : ProceduralAudio.Pickup, transform.position, 0.7f);
            OnCollected?.Invoke();
            if (respawnSeconds > 0f) StartCoroutine(Respawn()); else Destroy(gameObject);
        }

        private IEnumerator Respawn() { SetState(false); yield return new WaitForSeconds(respawnSeconds); SetState(true); }
        private void SetState(bool s) { available = s; if (triggerCol != null) triggerCol.enabled = s; foreach (var r in renderers) if (r != null) r.enabled = s; }
    }
}
