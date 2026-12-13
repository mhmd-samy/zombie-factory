using System.Collections;
using TMPro;
using UnityEngine;

namespace ZombieSurvival
{
    public class UIManager : MonoBehaviour
    {
        [SerializeField] private ThirdPersonController playerHealth;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private GameObject titlePanel, hudPanel, pausePanel, endPanel;
        [SerializeField] private UnityEngine.UI.Button startButton, resumeButton, pauseRestartButton, pauseQuitButton, playAgainButton, endQuitButton;
        [SerializeField] private TextMeshProUGUI healthText, ammoText, waveText, zombiesLeftText, scoreText, killsText, highScoreText, comboText, waveBannerText, titleHighScoreText, endTitleText, endSummaryText;
        [SerializeField] private UnityEngine.UI.Image healthFillBar, damageFlashOverlay, hitMarkerImage;

        private Coroutine flashRoutine, hitRoutine, hsRoutine;
        private bool subGM;
        private float targetFill = 1f;
        private TextMeshProUGUI radarText, headshotText;
        private GameObject reloadBarRoot;
        private RectTransform reloadBarFill;
        private RectTransform[] reticleTicks;
        private UnityEngine.UI.Image reticleDot;
        private float reticleGap = 12f;

        private void Awake()
        {
            startButton?.onClick.AddListener(() => GameManager.Instance?.StartGame());
            resumeButton?.onClick.AddListener(() => GameManager.Instance?.ResumeGame());
            pauseRestartButton?.onClick.AddListener(() => GameManager.Instance?.RestartGame());
            pauseQuitButton?.onClick.AddListener(() => GameManager.Instance?.QuitGame());
            playAgainButton?.onClick.AddListener(() => GameManager.Instance?.RestartGame());
            endQuitButton?.onClick.AddListener(() => GameManager.Instance?.QuitGame());
        }

        private void OnEnable()
        {
            SubGM();
            if (playerHealth != null) { playerHealth.OnHealthChanged += OnHP; playerHealth.OnDamaged += OnDmg; }
            if (weaponController != null) { weaponController.OnAmmoChanged += OnAmmo; weaponController.OnEnemyHit += OnHit; weaponController.OnHeadshot += OnHeadshot; }
            if (waveManager != null) waveManager.OnWaveUpdated += OnWave;
        }

        private void Start()
        {
            SubGM();
            if (GameManager.Instance != null)
            {
                OnState(GameManager.Instance.CurrentState); OnScore(GameManager.Instance.Score);
                OnKills(GameManager.Instance.TotalKills); OnBest(GameManager.Instance.HighScore); OnCombo(GameManager.Instance.ComboMultiplier);
            }
            if (playerHealth != null) OnHP(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            waveBannerText?.gameObject.SetActive(false); hitMarkerImage?.gameObject.SetActive(false); comboText?.gameObject.SetActive(false);
            if (damageFlashOverlay != null) SetAlpha(damageFlashOverlay, 0f);
            if (titlePanel != null)
            {
                foreach (var tmp in titlePanel.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (tmp.text.Contains("WASD:"))
                    {
                        tmp.text = "WASD: Move  |  Right Click: Aim  |  Left Click: Shoot  |  R: Reload  |  F: Flashlight  |  Shift: Sprint  |  Space: Jump  |  Esc: Pause";
                        tmp.enableAutoSizing = true; tmp.fontSizeMin = 11f; tmp.fontSizeMax = 16f;
                    }
                BuildHowToPlay();
            }
            BuildHudExtras();
            StyleHudText();
        }

        private void StyleHudText()
        {
            Color cleanWhite = new Color(0.94f, 0.95f, 0.97f);
            Color softGray = new Color(0.78f, 0.82f, 0.86f);
            Color accentGold = new Color(1f, 0.82f, 0.32f);
            Color dangerRed = new Color(0.95f, 0.32f, 0.28f);
            if (healthText != null) healthText.color = cleanWhite;
            if (ammoText != null) ammoText.color = cleanWhite;
            if (waveText != null) waveText.color = cleanWhite;
            if (zombiesLeftText != null) zombiesLeftText.color = dangerRed;
            if (scoreText != null) scoreText.color = cleanWhite;
            if (killsText != null) killsText.color = softGray;
            if (highScoreText != null) highScoreText.color = accentGold;
            if (titleHighScoreText != null) titleHighScoreText.color = accentGold;
            if (comboText != null) comboText.color = accentGold;
            if (waveBannerText != null) waveBannerText.color = accentGold;
            if (endSummaryText != null) endSummaryText.color = cleanWhite;
        }

        private void Update()
        {
            if (healthFillBar != null) healthFillBar.fillAmount = Mathf.Lerp(healthFillBar.fillAmount, targetFill, Time.unscaledDeltaTime * 10f);
            bool playing = GameManager.Instance?.CurrentState == GameState.Playing;
            if (damageFlashOverlay != null && flashRoutine == null && playing)
                SetAlpha(damageFlashOverlay, targetFill <= 0.3f ? (0.1f + Mathf.PingPong(Time.unscaledTime * 0.35f, 0.14f)) : 0f);
            if (reloadBarRoot != null && weaponController != null)
            {
                bool rel = playing && weaponController.IsReloading;
                reloadBarRoot.SetActive(rel);
                if (rel && reloadBarFill != null) reloadBarFill.anchorMax = new Vector2(weaponController.ReloadProgress, 1f);
            }
            if (radarText != null && playing) UpdateRadar();
            if (reticleTicks != null && playing) UpdateReticle();
        }

        private void OnDisable()
        {
            if (subGM && GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= OnState; GameManager.Instance.OnScoreChanged -= OnScore;
                GameManager.Instance.OnKillsChanged -= OnKills; GameManager.Instance.OnHighScoreChanged -= OnBest; GameManager.Instance.OnComboChanged -= OnCombo;
                subGM = false;
            }
            if (playerHealth != null) { playerHealth.OnHealthChanged -= OnHP; playerHealth.OnDamaged -= OnDmg; }
            if (weaponController != null) { weaponController.OnAmmoChanged -= OnAmmo; weaponController.OnEnemyHit -= OnHit; weaponController.OnHeadshot -= OnHeadshot; }
            if (waveManager != null) waveManager.OnWaveUpdated -= OnWave;
        }

        private void SubGM()
        {
            if (subGM || GameManager.Instance == null) return;
            GameManager.Instance.OnStateChanged += OnState; GameManager.Instance.OnScoreChanged += OnScore;
            GameManager.Instance.OnKillsChanged += OnKills; GameManager.Instance.OnHighScoreChanged += OnBest; GameManager.Instance.OnComboChanged += OnCombo;
            subGM = true;
        }

        private void OnState(GameState s)
        {
            titlePanel?.SetActive(s == GameState.Title); hudPanel?.SetActive(s == GameState.Playing);
            pausePanel?.SetActive(s == GameState.Paused); endPanel?.SetActive(s == GameState.Won || s == GameState.Lost);
            if (s != GameState.Won && s != GameState.Lost) return;
            bool won = s == GameState.Won;
            if (endTitleText != null) endTitleText.text = won ? "VICTORY! ARENA CLEARED" : "GAME OVER";
            if (endSummaryText != null)
                endSummaryText.text = $"{(won ? "You survived all waves!" : $"You were overrun on Wave {waveManager?.CurrentWave ?? 0}.")}\nFinal Score: {GameManager.Instance?.Score ?? 0}\nTotal Kills: {GameManager.Instance?.TotalKills ?? 0}\nHigh Score: {GameManager.Instance?.HighScore ?? 0}";
        }

        private void OnHP(int cur, int max)
        {
            if (healthText != null) healthText.text = $"HP: {cur} / {max}";
            targetFill = max > 0 ? (float)cur / max : 0f;
            if (healthFillBar != null) healthFillBar.color = targetFill > 0.35f ? new Color(0.2f, 0.82f, 0.36f) : new Color(0.92f, 0.25f, 0.22f);
        }

        private void OnAmmo(int mag, int res, bool rel) { if (ammoText != null) { ammoText.text = rel ? "RELOADING..." : (mag == 0 && res > 0 ? $"PRESS [R] TO RELOAD (0 / {res})" : $"AMMO: {mag} / {res}"); ammoText.color = mag == 0 && !rel ? new Color(1f, 0.38f, 0.35f) : Color.white; } }
        private void OnWave(int w, int tot, int z, string b) { if (waveText != null) waveText.text = $"WAVE: {w} / {tot}"; if (zombiesLeftText != null) zombiesLeftText.text = $"ZOMBIES: {z}"; if (waveBannerText != null) { bool has = !string.IsNullOrEmpty(b); waveBannerText.gameObject.SetActive(has); if (has) waveBannerText.text = b; } }
        private void OnScore(int v) { if (scoreText != null) scoreText.text = $"SCORE: {v}"; }
        private void OnKills(int v) { if (killsText != null) killsText.text = $"KILLS: {v}"; }
        private void OnBest(int v) { if (highScoreText != null) highScoreText.text = $"BEST: {v}"; if (titleHighScoreText != null) titleHighScoreText.text = $"HIGH SCORE: {v}"; }
        private void OnCombo(int m) { if (comboText != null) { comboText.gameObject.SetActive(m > 1); if (m > 1) comboText.text = $"COMBO x{m}!"; } }
        private void OnDmg() { if (damageFlashOverlay != null) { if (flashRoutine != null) StopCoroutine(flashRoutine); flashRoutine = StartCoroutine(FlashDmg()); } }
        private IEnumerator FlashDmg() { for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) { SetAlpha(damageFlashOverlay, Mathf.Lerp(0.45f, 0f, t / 0.3f)); yield return null; } SetAlpha(damageFlashOverlay, 0f); flashRoutine = null; }
        private void OnHit() { ShowHit(Color.white, 1f); }
        private void OnHeadshot()
        {
            ShowHit(new Color(1f, 0.78f, 0.12f), 1.4f);
            if (headshotText != null) { if (hsRoutine != null) StopCoroutine(hsRoutine); hsRoutine = StartCoroutine(HeadshotCo()); }
        }
        private void ShowHit(Color col, float scale)
        {
            if (hitMarkerImage == null) return;
            hitMarkerImage.color = col;
            hitMarkerImage.rectTransform.localScale = Vector3.one * scale;
            if (hitRoutine != null) StopCoroutine(hitRoutine);
            hitRoutine = StartCoroutine(HitCo());
        }
        private IEnumerator HitCo() { hitMarkerImage.gameObject.SetActive(true); yield return new WaitForSecondsRealtime(0.09f); hitMarkerImage.gameObject.SetActive(false); }
        private IEnumerator HeadshotCo() { headshotText.gameObject.SetActive(true); yield return new WaitForSecondsRealtime(0.45f); headshotText.gameObject.SetActive(false); }

        private void BuildHowToPlay()
        {
            TMP_FontAsset font = waveText != null ? waveText.font : null;
            var box = new GameObject("HowToPlayBox", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            box.transform.SetParent(titlePanel.transform, false);
            var bRt = box.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 52f);
            bRt.sizeDelta = new Vector2(760f, 118f);
            box.GetComponent<UnityEngine.UI.Image>().color = new Color(0.05f, 0.06f, 0.09f, 0.78f);

            var tGo = new GameObject("HowToPlayText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(box.transform, false);
            var tRt = tGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(18f, 10f); tRt.offsetMax = new Vector2(-18f, -10f);
            var txt = tGo.GetComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableAutoSizing = true; txt.fontSizeMin = 11f; txt.fontSizeMax = 15f;
            txt.color = new Color(0.92f, 0.94f, 0.96f);
            txt.text = "<color=#FFD152><b>HOW TO PLAY</b></color>\n• Survive 5 escalating waves inside the abandoned factory and defeat the Final Boss.\n• Aim for the head for <b>2x Headshot Damage</b> (+50 Bonus) — your weapon upgrades every wave!\n• Watch for lurking zombies on both floors, shoot red Explosive Barrels, and press <b>R</b> to reload & <b>F</b> for flashlight.";
        }

        private void BuildHudExtras()
        {
            if (hudPanel == null) return;
            Transform parent = hudPanel.transform;
            TMP_FontAsset font = waveText != null ? waveText.font : null;

            var rGo = new GameObject("RadarText", typeof(RectTransform), typeof(TextMeshProUGUI));
            rGo.transform.SetParent(parent, false);
            var rRt = rGo.GetComponent<RectTransform>();
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, -128f);
            rRt.sizeDelta = new Vector2(360f, 30f);
            radarText = rGo.GetComponent<TextMeshProUGUI>();
            if (font != null) radarText.font = font;
            radarText.fontSize = 17f; radarText.fontStyle = FontStyles.Bold; radarText.alignment = TextAlignmentOptions.Center;
            radarText.color = new Color(0.95f, 0.96f, 0.98f);

            var hGo = new GameObject("HeadshotText", typeof(RectTransform), typeof(TextMeshProUGUI));
            hGo.transform.SetParent(parent, false);
            var hRt = hGo.GetComponent<RectTransform>();
            hRt.anchorMin = hRt.anchorMax = new Vector2(0.5f, 0.5f);
            hRt.anchoredPosition = new Vector2(0f, 38f);
            hRt.sizeDelta = new Vector2(220f, 30f);
            headshotText = hGo.GetComponent<TextMeshProUGUI>();
            if (font != null) headshotText.font = font;
            headshotText.fontSize = 20f; headshotText.fontStyle = FontStyles.Bold;
            headshotText.alignment = TextAlignmentOptions.Center;
            headshotText.color = new Color(1f, 0.8f, 0.15f);
            headshotText.text = "HEADSHOT! x2";
            hGo.SetActive(false);

            reloadBarRoot = new GameObject("ReloadBar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            reloadBarRoot.transform.SetParent(parent, false);
            var bgRt = reloadBarRoot.GetComponent<RectTransform>();
            bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 0.5f);
            bgRt.anchoredPosition = new Vector2(0f, -34f);
            bgRt.sizeDelta = new Vector2(110f, 8f);
            reloadBarRoot.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0.65f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(reloadBarRoot.transform, false);
            reloadBarFill = fillGo.GetComponent<RectTransform>();
            reloadBarFill.anchorMin = Vector2.zero; reloadBarFill.anchorMax = new Vector2(0f, 1f);
            reloadBarFill.offsetMin = Vector2.zero; reloadBarFill.offsetMax = Vector2.zero;
            fillGo.GetComponent<UnityEngine.UI.Image>().color = new Color(0.95f, 0.78f, 0.2f);
            reloadBarRoot.SetActive(false);

            foreach (Transform c in parent)
                if (c.name.IndexOf("Crosshair", System.StringComparison.OrdinalIgnoreCase) >= 0) c.gameObject.SetActive(false);

            var ret = new GameObject("TacticalReticle", typeof(RectTransform));
            ret.transform.SetParent(parent, false);
            var retRt = ret.GetComponent<RectTransform>();
            retRt.anchorMin = retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.anchoredPosition = Vector2.zero; retRt.sizeDelta = Vector2.zero;

            var dotRt = MakeTick(ret.transform, new Vector2(5f, 5f), Color.white, true);
            reticleDot = dotRt.GetComponent<UnityEngine.UI.Image>();
            Color bracketCol = new Color(1f, 1f, 1f, 0.72f);
            reticleTicks = new RectTransform[2];
            reticleTicks[0] = MakeTick(ret.transform, new Vector2(2f, 12f), bracketCol, true);
            reticleTicks[1] = MakeTick(ret.transform, new Vector2(2f, 12f), bracketCol, true);
        }

        private static RectTransform MakeTick(Transform parent, Vector2 size, Color col, bool outline = false)
        {
            var g = new GameObject("Tick", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            g.transform.SetParent(parent, false);
            var rt = g.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
            var img = g.GetComponent<UnityEngine.UI.Image>();
            img.color = col; img.raycastTarget = false;
            if (outline) { var ol = g.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.85f); ol.effectDistance = new Vector2(1f, -1f); }
            return rt;
        }

        private void UpdateReticle()
        {
            float targetGap = InputHelper.GetAimHeld() ? 10f : (InputHelper.GetFireHeld() ? 20f : (InputHelper.GetSprintHeld() ? 22f : 14f));
            reticleGap = Mathf.Lerp(reticleGap, targetGap, Time.unscaledDeltaTime * 14f);
            reticleTicks[0].anchoredPosition = new Vector2(-reticleGap, 0f);
            reticleTicks[1].anchoredPosition = new Vector2(reticleGap, 0f);

            bool onEnemy = false;
            if (Camera.main != null)
            {
                Ray r = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                float bestD = float.MaxValue;
                foreach (var h in Physics.RaycastAll(r, 60f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<ThirdPersonController>() != null || h.distance >= bestD) continue;
                    bestD = h.distance;
                    onEnemy = h.collider.GetComponentInParent<ZombieAI>() != null || h.collider.GetComponentInParent<ExplosiveBarrel>() != null;
                }
            }
            Color c = onEnemy ? new Color(1f, 0.25f, 0.22f, 1f) : new Color(1f, 1f, 1f, 0.92f);
            if (reticleDot != null) reticleDot.color = c;
            reticleTicks[0].GetComponent<UnityEngine.UI.Image>().color = c;
            reticleTicks[1].GetComponent<UnityEngine.UI.Image>().color = c;
        }

        private void UpdateRadar()
        {
            var list = ZombieAI.AllActive;
            if (playerHealth == null || list.Count == 0) { radarText.text = string.Empty; return; }
            Vector3 pPos = playerHealth.transform.position;
            ZombieAI nearest = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                var z = list[i];
                if (z == null || !z.gameObject.activeInHierarchy) continue;
                float sq = (z.transform.position - pPos).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; nearest = z; }
            }
            if (nearest == null) { radarText.text = string.Empty; return; }

            Vector3 toZ = nearest.transform.position - pPos;
            float dist = toZ.magnitude;
            Transform camT = Camera.main != null ? Camera.main.transform : playerHealth.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(camT.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(camT.right, Vector3.up).normalized;
            Vector3 flat = new Vector3(toZ.x, 0f, toZ.z).normalized;
            float fDot = Vector3.Dot(fwd, flat), rDot = Vector3.Dot(right, flat);
            string dir = fDot > 0.65f ? "^ AHEAD" : fDot < -0.65f ? "v BEHIND" : (rDot > 0f ? "> RIGHT" : "< LEFT");
            string floor = toZ.y > 1.8f ? " (UP)" : toZ.y < -1.8f ? " (DOWN)" : "";
            radarText.text = $"{dir}: {Mathf.RoundToInt(dist)}m{floor}";
        }
        private static void SetAlpha(UnityEngine.UI.Image i, float a) { Color c = i.color; c.a = a; i.color = c; }
    }
}
