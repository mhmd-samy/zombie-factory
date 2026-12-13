using System;
using UnityEngine;

namespace ZombieSurvival
{
    [RequireComponent(typeof(CharacterController))]
    public class ThirdPersonController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 5.5f, sprintSpeed = 8.5f, rotationSpeed = 14f, jumpHeight = 1.4f, gravity = -20f;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private bool faceCameraForward = true;
        [SerializeField] private Transform bodyVisual, leftLeg, rightLeg, leftArm, rightArm;
        [SerializeField] private float stepFrequency = 2.6f, bobAmplitude = 0.06f, limbSwingAngle = 32f;
        [SerializeField] private Animator animator;
        [SerializeField] private int maxHealth = 100;
        [SerializeField] private float hitInvulnerabilitySeconds = 0.5f;
        [SerializeField] private AudioSource audioSource;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead { get; private set; }
        public event Action<int, int> OnHealthChanged;
        public event Action OnDamaged;

        private CharacterController controller;
        private Vector3 verticalVelocity, bodyBasePos;
        private float gaitTime, speedNorm, lastHitTime = -10f, nextStepTime;
        private Light torchLight;
        private AudioClip[] groundWalk, groundRun, metalWalk, metalRun;
        private static readonly int SpeedHash = Animator.StringToHash("Speed"), GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int JumpHash = Animator.StringToHash("Jump"), FreeFallHash = Animator.StringToHash("FreeFall"), MotionHash = Animator.StringToHash("MotionSpeed");

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            groundWalk = Resources.LoadAll<AudioClip>("Audio/Footsteps/Walk");
            groundRun = Resources.LoadAll<AudioClip>("Audio/Footsteps/Run");
            metalWalk = Resources.LoadAll<AudioClip>("Audio/FootstepsMetal/Walk");
            metalRun = Resources.LoadAll<AudioClip>("Audio/FootstepsMetal/Run");
            controller.radius = 0.3f; controller.stepOffset = 0.28f; controller.slopeLimit = 45f;
            foreach (BoxCollider bc in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                if (bc.gameObject.name.IndexOf("stair", StringComparison.OrdinalIgnoreCase) >= 0 && (bc.size.x < 0.2f || bc.size.z < 0.2f) && bc.size.y > 0.4f && bc.size.y < 1.5f)
                {
                    float add = 2.2f - bc.size.y;
                    bc.center += new Vector3(0f, add * 0.5f, 0f);
                    bc.size = new Vector3(bc.size.x, 2.2f, bc.size.z);
                }
            }
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            if (bodyVisual != null) bodyBasePos = bodyVisual.localPosition;

            var modelPrefab = Resources.Load<GameObject>("PlayerModel");
            var animCtrl = Resources.Load<RuntimeAnimatorController>("PlayerAnim");
            if (modelPrefab != null)
            {
                Transform wrist = rightArm != null ? rightArm.Find("WeaponWrist") : null;
                if (bodyVisual != null) bodyVisual.gameObject.SetActive(false);

                var m = Instantiate(modelPrefab, transform);
                m.transform.localPosition = Vector3.zero;
                m.transform.localRotation = Quaternion.identity;
                m.transform.localScale = Vector3.one * 1.1f;

                animator = m.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    if (animCtrl != null) animator.runtimeAnimatorController = animCtrl;
                    animator.applyRootMotion = false;
                    Transform rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (wrist != null && rHand != null)
                    {
                        wrist.SetParent(rHand, false);
                        wrist.localPosition = new Vector3(0.0679f, -0.0738f, 0.1009f);
                        wrist.localRotation = Quaternion.Euler(343.55f, 94.94f, 83.52f);
                        wrist.localScale = Vector3.one / 1.1f;
                        foreach (Transform c in wrist)
                            if (c.name == "Barrel" || c.name == "Suppressor") c.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                    Transform lHand = animator.GetBoneTransform(HumanBodyBones.Head);
                    if (lHand != null)
                    {
                        var torch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        torch.name = "HeadTorch";
                        Destroy(torch.GetComponent<Collider>());
                        torch.transform.SetParent(lHand, false);
                        torch.transform.localPosition = new Vector3(-0.1062f, -0.1383f, -0.0137f);
                        torch.transform.localRotation = Quaternion.Euler(9.43f, 90.98f, 185.74f);
                        torch.transform.localScale = new Vector3(0.055f, 0.06f, 0.055f);
                        torch.GetComponent<Renderer>().material.color = new Color(0.08f, 0.08f, 0.09f);
                        var spotGo = new GameObject("TorchSpot");
                        spotGo.transform.SetParent(torch.transform, false);
                        spotGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                        spotGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                        var spot = spotGo.AddComponent<Light>();
                        spot.type = LightType.Spot;
                        spot.intensity = 4f; spot.range = 32f; spot.spotAngle = 44f;
                        torchLight = spot;
                    }
                    var ik = animator.gameObject.AddComponent<PlayerAimIK>();
                    ik.anim = animator; ik.cam = cameraTransform; ik.weapon = wrist; ik.hand = rHand;
                }
            }
        }

        private void Start() { maxHealth = 100; CurrentHealth = maxHealth; IsDead = false; OnHealthChanged?.Invoke(CurrentHealth, maxHealth); }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;
            bool grounded = controller.isGrounded;
            if (grounded && verticalVelocity.y < 0f) verticalVelocity.y = -6f;

            Vector2 input = InputHelper.GetMoveAxis();
            float speed = (InputHelper.GetSprintHeld() && input.y > 0.1f) ? sprintSpeed : walkSpeed;
            Vector3 fwd = cameraTransform != null ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = cameraTransform != null ? Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized : Vector3.right;
            Vector3 dir = (fwd * input.y + right * input.x).normalized;

            if (grounded && InputHelper.GetJumpDown()) verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            verticalVelocity.y += gravity * Time.deltaTime;
            controller.Move((dir * (speed * input.magnitude) + verticalVelocity) * Time.deltaTime);

            Vector3 look = faceCameraForward ? fwd : dir;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, Vector3.up), rotationSpeed * Time.deltaTime);

            if (InputHelper.GetFlashlightDown() && torchLight != null)
            {
                torchLight.enabled = !torchLight.enabled;
                if (audioSource != null) { audioSource.pitch = 1f; audioSource.PlayOneShot(ProceduralAudio.FlashlightClick, 0.7f); }
            }

            float horiz = new Vector3(controller.velocity.x, 0f, controller.velocity.z).magnitude;
            if (grounded && horiz > 1.2f && Time.time >= nextStepTime)
            {
                bool sprinting = horiz > walkSpeed + 0.8f;
                bool onMetal = transform.position.y >= 0.8f;
                nextStepTime = Time.time + (sprinting ? 0.31f : 0.45f);
                AudioClip[] pool = onMetal ? (sprinting ? metalRun : metalWalk) : (sprinting ? groundRun : groundWalk);
                AudioClip stepClip = (pool != null && pool.Length > 0) ? pool[UnityEngine.Random.Range(0, pool.Length)] : ProceduralAudio.Footstep;
                if (audioSource != null) { audioSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f); audioSource.PlayOneShot(stepClip, sprinting ? 0.55f : 0.38f); }
            }
            speedNorm = Mathf.Clamp01(horiz / sprintSpeed);
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetFloat(SpeedHash, horiz);
                animator.SetFloat(MotionHash, 1f);
                animator.SetBool(GroundedHash, grounded);
                animator.SetBool(JumpHash, !grounded && verticalVelocity.y > 0.1f);
                animator.SetBool(FreeFallHash, !grounded && verticalVelocity.y <= 0.1f);
            }
            else
            {
                if (speedNorm > 0.05f) gaitTime += Time.deltaTime * stepFrequency * Mathf.PI * 2f * Mathf.Lerp(0.75f, 1.25f, speedNorm);
                float swing = Mathf.Sin(gaitTime) * limbSwingAngle * speedNorm, bob = Mathf.Abs(Mathf.Sin(gaitTime)) * bobAmplitude * speedNorm, breathe = Mathf.Sin(Time.time * 2f) * 0.015f * (1f - speedNorm);
                if (bodyVisual != null) { bodyVisual.localPosition = bodyBasePos + Vector3.up * (bob + breathe); bodyVisual.localRotation = Quaternion.Euler(speedNorm * 6f, 0f, Mathf.Cos(gaitTime) * 2f * speedNorm); }
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.7f, 0f, 0f);
                if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.35f, 0f, 0f);
            }
        }

        public void TakeDamage(int amount)
        {
            if (IsDead || amount <= 0 || Time.time - lastHitTime < hitInvulnerabilitySeconds || GameManager.Instance?.CurrentState != GameState.Playing) return;
            lastHitTime = Time.time; CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth); OnDamaged?.Invoke(); ThirdPersonCamera.Shake(0.32f);
            if (CurrentHealth <= 0) { IsDead = true; GameManager.Instance?.LoseGame(); }
            else if (audioSource != null) { audioSource.pitch = 1f; audioSource.PlayOneShot(ProceduralAudio.Hurt, 0.85f); }
        }

        public bool Heal(int amount)
        {
            if (IsDead || amount <= 0 || CurrentHealth >= maxHealth) return false;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            return true;
        }
    }

    public class PlayerAimIK : MonoBehaviour
    {
        public Animator anim;
        public Transform cam, weapon, hand;
        private float w;
        private Transform torchSpot;

        private void LateUpdate()
        {
            if (torchSpot == null)
            {
                var torch = GameObject.Find("HeadTorch");
                if (torch != null) torchSpot = torch.transform.Find("TorchSpot");
            }
            if (torchSpot != null && cam != null)
            {
                Vector3 aimPoint = cam.position + cam.forward * 90f - cam.right * 1.3f;
                torchSpot.rotation = Quaternion.LookRotation(aimPoint - torchSpot.position, Vector3.up);
            }
        }

        private void OnAnimatorIK(int layer)
        {
            if (anim == null || GameManager.Instance?.CurrentState != GameState.Playing) return;
            w = Mathf.MoveTowards(w, (InputHelper.GetFireHeld() || InputHelper.GetAimHeld()) ? 1f : 0f, Time.deltaTime * 10f);
            Vector3 dir = cam != null ? cam.forward : transform.forward;
            Vector3 handTarget = transform.position + Vector3.up * 1.44f + transform.right * 0.22f + dir * 0.52f;
            Vector3 elbowHint = transform.position + Vector3.up * 1.12f + transform.right * 0.48f - transform.forward * 0.15f;

            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            anim.SetIKPosition(AvatarIKGoal.RightHand, handTarget);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, w);
            anim.SetIKRotation(AvatarIKGoal.RightHand, Quaternion.LookRotation(dir, Vector3.up));
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w);
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, elbowHint);
            anim.SetLookAtWeight(0.5f * w + 0.25f, 0.2f * w, 0.6f);
            anim.SetLookAtPosition(handTarget + dir * 4f);
        }

    }
}
