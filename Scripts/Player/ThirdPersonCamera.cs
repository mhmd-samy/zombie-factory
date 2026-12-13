using UnityEngine;

namespace ZombieSurvival
{
    public class ThirdPersonCamera : MonoBehaviour
    {
        private static ThirdPersonCamera instance;
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 pivotOffset = new(0f, 1.55f, 0f), shoulderOffset = new(0.6f, 0.25f, 0f);
        [SerializeField] private float distance = 4.2f, sensitivityX = 2.2f, sensitivityY = 1.6f, minPitch = -30f, maxPitch = 60f, collisionRadius = 0.22f, minDistance = 0.9f, titleOrbitSpeed = 8f, shakeDecay = 2.8f, maxShakeOffset = 0.35f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private float yaw, pitch = 15f, trauma, curDist;
        private Camera cam;
        public static void Shake(float amount) { if (instance != null) instance.trauma = Mathf.Clamp01(instance.trauma + amount); }
        public static void Recoil(float kick) { if (instance != null) instance.pitch = Mathf.Clamp(instance.pitch - kick, instance.minPitch, instance.maxPitch); }
        private void Awake() { instance = this; cam = GetComponent<Camera>(); if (cam != null) cam.nearClipPlane = 0.08f; curDist = distance; }
        private void OnDestroy() { if (instance == this) instance = null; }
        private void Start() { if (target != null) yaw = target.eulerAngles.y; }

        private void LateUpdate()
        {
            if (target == null) return;
            GameState state = GameManager.Instance?.CurrentState ?? GameState.Playing;
            if (state == GameState.Title) { yaw += titleOrbitSpeed * Time.unscaledDeltaTime; pitch = 16f; }
            else if (state == GameState.Playing) { Vector2 look = InputHelper.GetLookDelta(); yaw += look.x * sensitivityX; pitch = Mathf.Clamp(pitch - look.y * sensitivityY, minPitch, maxPitch); }

            bool aiming = state == GameState.Playing && InputHelper.GetAimHeld();
            curDist = Mathf.Lerp(curDist, aiming ? Mathf.Max(minDistance + 0.8f, distance * 0.68f) : distance, Time.deltaTime * 10f);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 sh = shoulderOffset + (aiming ? new Vector3(0.22f, 0.05f, 0f) : Vector3.zero);
            Vector3 pivot = target.position + pivotOffset, desired = pivot + rot * (sh + new Vector3(0f, 0f, -curDist)), toCam = desired - pivot;
            float len = toCam.magnitude;
            if (len > 0.001f)
            {
                float closest = len;
                foreach (var hit in Physics.SphereCastAll(pivot, collisionRadius, toCam.normalized, len, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<ZombieAI>() != null) continue;
                    if (hit.collider.GetComponentInParent<ThirdPersonController>() != null) continue;
                    if (hit.distance < closest) closest = hit.distance;
                }
                if (closest < len) desired = pivot + toCam.normalized * Mathf.Max(closest - 0.15f, 0.25f);
            }
            if (trauma > 0f && state == GameState.Playing) { desired += Random.insideUnitSphere * (trauma * trauma * maxShakeOffset); trauma = Mathf.Max(0f, trauma - shakeDecay * Time.deltaTime); }
            if (cam != null && state == GameState.Playing)
            {
                float targetFov = aiming ? 36f : (InputHelper.GetFireHeld() ? 52f : (InputHelper.GetSprintHeld() ? 65f : 60f));
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 8f);
            }
            transform.SetPositionAndRotation(desired, rot);
        }
    }
}
