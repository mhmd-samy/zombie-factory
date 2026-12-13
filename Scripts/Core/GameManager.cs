using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ZombieSurvival
{
    public enum GameState { Title, Playing, Paused, Won, Lost }

    public class GameManager : MonoBehaviour
    {
        private const string HighScoreKey = "ZombieSurvivalArena_HighScore";
        public static GameManager Instance { get; private set; }

        [SerializeField] private int targetWavesToWin = 5, maxComboMultiplier = 5;
        [SerializeField] private float comboWindowSeconds = 4.0f;

        public GameState CurrentState { get; private set; } = GameState.Title;
        public int Score { get; private set; }
        public int TotalKills { get; private set; }
        public int HighScore { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public int TargetWavesToWin => targetWavesToWin;

        public event Action<GameState> OnStateChanged;
        public event Action<int> OnScoreChanged, OnKillsChanged, OnHighScoreChanged, OnComboChanged;

        private float comboTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
            var amb = gameObject.AddComponent<AudioSource>();
            amb.clip = ProceduralAudio.AmbientBed; amb.loop = true; amb.volume = 0.25f; amb.Play();
            Time.timeScale = 1f; SetState(GameState.Title);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; Time.timeScale = 1f; }

        private void Update()
        {
            if (CurrentState == GameState.Playing && ComboMultiplier > 1 && (comboTimer -= Time.deltaTime) <= 0f)
            { ComboMultiplier = 1; OnComboChanged?.Invoke(1); }
            if (InputHelper.GetPauseDown()) { if (CurrentState == GameState.Playing) PauseGame(); else if (CurrentState == GameState.Paused) ResumeGame(); }
        }

        public void StartGame()
        {
            if (CurrentState != GameState.Title) return;
            Score = TotalKills = 0; ComboMultiplier = 1; comboTimer = 0f;
            OnScoreChanged?.Invoke(0); OnKillsChanged?.Invoke(0); OnHighScoreChanged?.Invoke(HighScore); OnComboChanged?.Invoke(1);
            Time.timeScale = 1f; SetState(GameState.Playing);
        }

        public void PauseGame() { if (CurrentState == GameState.Playing) { Time.timeScale = 0f; SetState(GameState.Paused); } }
        public void ResumeGame() { if (CurrentState == GameState.Paused) { Time.timeScale = 1f; SetState(GameState.Playing); } }
        public void WinGame() { if (CurrentState == GameState.Playing) { SaveBest(); Time.timeScale = 0f; SetState(GameState.Won); } }
        public void LoseGame() { if (CurrentState == GameState.Playing) { SaveBest(); Time.timeScale = 0f; SetState(GameState.Lost); } }

        public void RegisterKill(int basePoints)
        {
            if (CurrentState != GameState.Playing) return;
            OnKillsChanged?.Invoke(++TotalKills);
            ComboMultiplier = comboTimer > 0f ? Mathf.Min(maxComboMultiplier, ComboMultiplier + 1) : 1;
            comboTimer = comboWindowSeconds; OnComboChanged?.Invoke(ComboMultiplier);
            int pts = basePoints * ComboMultiplier;
            if (pts > 0) { Score += pts; OnScoreChanged?.Invoke(Score); SaveBest(); }
        }

        private void SaveBest() { if (Score <= HighScore) return; HighScore = Score; PlayerPrefs.SetInt(HighScoreKey, HighScore); PlayerPrefs.Save(); OnHighScoreChanged?.Invoke(HighScore); }
        public void RestartGame() { Time.timeScale = 1f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
        public void QuitGame() {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void SetState(GameState s) { CurrentState = s; bool p = s == GameState.Playing; Cursor.lockState = p ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !p; OnStateChanged?.Invoke(s); }
    }

    public static class InputHelper
    {
        public static Vector2 GetMoveAxis()
        {
            Vector2 m = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null) { if (k.wKey.isPressed || k.upArrowKey.isPressed) m.y++; if (k.sKey.isPressed || k.downArrowKey.isPressed) m.y--; if (k.dKey.isPressed || k.rightArrowKey.isPressed) m.x++; if (k.aKey.isPressed || k.leftArrowKey.isPressed) m.x--; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            m = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            return Vector2.ClampMagnitude(m, 1f);
        }
        public static Vector2 GetLookDelta() =>
#if ENABLE_INPUT_SYSTEM
            Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.1f : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#else
            Vector2.zero;
#endif
        public static bool GetFireHeld() =>
#if ENABLE_INPUT_SYSTEM
            Mouse.current?.leftButton.isPressed ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetMouseButton(0);
#else
            false;
#endif
        public static bool GetAimHeld() =>
#if ENABLE_INPUT_SYSTEM
            Mouse.current?.rightButton.isPressed ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetMouseButton(1);
#else
            false;
#endif
        public static bool GetFlashlightDown() =>
#if ENABLE_INPUT_SYSTEM
            Keyboard.current?.fKey.wasPressedThisFrame ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetKeyDown(KeyCode.F);
#else
            false;
#endif
        public static bool GetReloadDown() =>
#if ENABLE_INPUT_SYSTEM
            Keyboard.current?.rKey.wasPressedThisFrame ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetKeyDown(KeyCode.R);
#else
            false;
#endif
        public static bool GetSprintHeld() =>
#if ENABLE_INPUT_SYSTEM
            Keyboard.current?.leftShiftKey.isPressed ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetKey(KeyCode.LeftShift);
#else
            false;
#endif
        public static bool GetJumpDown() =>
#if ENABLE_INPUT_SYSTEM
            Keyboard.current?.spaceKey.wasPressedThisFrame ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetKeyDown(KeyCode.Space);
#else
            false;
#endif
        public static bool GetPauseDown() =>
#if ENABLE_INPUT_SYSTEM
            Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#else
            false;
#endif
    }

    public static class ProceduralAudio
    {
        private const int Rate = 22050;
        private static AudioClip gunshot, reload, empty, pickup, hurt, zHit, horn, boom, bed, step, click, groan;

        public static AudioClip Gunshot => gunshot ??= Synth("SFX_Gunshot", 0.18f, 101, (t, d, r) => ((float)(r.NextDouble() * 2 - 1) * 0.65f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 45f, t / d) * t) * 0.55f) * Mathf.Exp(-t * 28f));
        public static AudioClip Reload => reload ??= Synth("SFX_Reload", 0.28f, 1, (t, _, __) => ((t < 0.05f ? Mathf.Sin(2f * Mathf.PI * 950f * t) * Mathf.Exp(-t * 90f) : 0f) + (t > 0.16f ? Mathf.Sin(2f * Mathf.PI * 1350f * (t - 0.16f)) * Mathf.Exp(-(t - 0.16f) * 80f) : 0f)) * 0.6f);
        public static AudioClip Empty => empty ??= Synth("SFX_Empty", 0.045f, 1, (t, _, __) => Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-t * 70f) * 0.45f);
        public static AudioClip Pickup => pickup ??= Synth("SFX_Pickup", 0.22f, 1, (t, d, _) => Mathf.Sin(2f * Mathf.PI * (t < 0.1f ? 660f : 990f) * t) * Mathf.Sin(Mathf.PI * (t / d)) * 0.45f);
        public static AudioClip Hurt => hurt ??= Synth("SFX_Hurt", 0.22f, 202, (t, d, r) => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 52f, t / d) * t) * 0.75f + (float)(r.NextDouble() * 2 - 1) * 0.25f) * Mathf.Exp(-t * 22f));
        public static AudioClip ZombieHit => zHit ??= Synth("SFX_ZHit", 0.11f, 202, (t, d, r) => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 76f, t / d) * t) * 0.75f + (float)(r.NextDouble() * 2 - 1) * 0.25f) * Mathf.Exp(-t * 45f));
        public static AudioClip WaveHorn => horn ??= Synth("SFX_WaveHorn", 0.65f, 1, (t, d, _) => { float[] f = { 220f, 277.18f, 329.63f }; int i = Mathf.Min(2, Mathf.FloorToInt((t / d) * 3f)); float lt = t - i * (d / 3f); return (Mathf.Sin(2f * Mathf.PI * f[i] * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f[i] * t)) * Mathf.Clamp01(lt / 0.02f) * Mathf.Exp(-lt * 4f) * 0.35f; });
        public static AudioClip Explosion => boom ??= Synth("SFX_Boom", 0.75f, 303, (t, d, r) => ((float)(r.NextDouble() * 2 - 1) * 0.45f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 28f, t / d) * t) * 0.75f) * Mathf.Exp(-t * 5.2f));
        public static AudioClip AmbientBed => bed ??= Synth("AMB_Bed", 4f, 404, (t, d, r) => ((float)(r.NextDouble() * 2 - 1) * 0.08f + Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.12f + Mathf.Sin(2f * Mathf.PI * 82.4f * t) * 0.08f) * Mathf.Lerp(0.75f, 1f, Mathf.Sin(Mathf.PI * (t / d))) * 0.25f);
        public static AudioClip Footstep => step ??= SynthStep();
        private static AudioClip SynthStep()
        {
            float dur = 0.11f; int n = Mathf.RoundToInt(Rate * dur); float[] data = new float[n]; var rng = new System.Random(505);
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (raw - lp) * 0.14f;
                hp = 0.85f * (hp + raw - prev); prev = raw;
                float heel = Mathf.Exp(-t * 48f) * Mathf.Clamp01(t / 0.006f);
                float toe = t > 0.032f ? Mathf.Exp(-(t - 0.032f) * 55f) * Mathf.Clamp01((t - 0.032f) / 0.006f) * 0.65f : 0f;
                data[i] = Mathf.Clamp((lp * 1.6f + hp * 0.18f) * (heel + toe), -1f, 1f);
            }
            AudioClip c = AudioClip.Create("SFX_Step", n, 1, Rate, false); c.SetData(data, 0); return c;
        }
        public static AudioClip FlashlightClick => click ??= Synth("SFX_Click", 0.035f, 606, (t, _, __) => Mathf.Sin(2f * Mathf.PI * 1600f * t) * Mathf.Exp(-t * 140f) * 0.5f);
        public static AudioClip ZombieGroan => groan ??= Synth("SFX_Groan", 0.55f, 707, (t, d, r) => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(92f, 64f, t / d) * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 138f * t) * 0.2f + (float)(r.NextDouble() * 2 - 1) * 0.08f) * Mathf.Sin(Mathf.PI * (t / d)) * 0.5f);

        private static AudioClip Synth(string name, float dur, int seed, Func<float, float, System.Random, float> fn)
        {
            int n = Mathf.RoundToInt(Rate * dur); float[] data = new float[n]; var rng = new System.Random(seed);
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn((float)i / Rate, dur, rng), -1f, 1f);
            int fade = Mathf.Min(n / 4, Mathf.RoundToInt(Rate * 0.004f));
            for (int i = 0; i < fade; i++) { float g = (float)i / fade; data[i] *= g; data[n - 1 - i] *= g; }
            AudioClip c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(data, 0); return c;
        }
    }
}
