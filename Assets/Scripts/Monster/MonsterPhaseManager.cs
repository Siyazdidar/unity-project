using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controls the "Cobb Can Move" escalating rule system across all monsters in the scene.
/// Supports:
/// - Scripted/objective progression via AdvancePhase() / SetPhase()
/// - Optional automatic timed escalation (autoAdvanceByTimer)
/// - Atmospheric on-screen rule announcements ("COBB CAN HEAR", "COBB CAN SEE", etc.)
/// - Optional debug HUD & test hotkeys (1-5, N, F1) via New Input System
/// </summary>
public class MonsterPhaseManager : MonoBehaviour
{
    [Header("Настройки фаз")]
    public MonsterPhase startingPhase = MonsterPhase.Hearing;
    public bool autoAdvanceByTimer = false;
    public float secondsPerPhase = 45f;

    [Header("Экранные уведомления (стиль Cobb Can Move)")]
    public bool showRuleBanner = true;
    public float bannerDuration = 4.5f;

    [Header("Отладка и тест-клавиши")]
    [Tooltip("Клавиши: [1-5] выбор фазы, [N] следующая фаза, [F1] показать/скрыть Debug HUD.")]
    public bool enableTestHotkeys = true;
    public bool showDebugHUD = true;

    public MonsterPhase CurrentPhase { get; private set; }

    private float phaseTimer;
    private float bannerTimer;
    private string bannerTitle = string.Empty;
    private string bannerSubtitle = string.Empty;
    private Texture2D boxTex;

    private void Awake()
    {
        boxTex = new Texture2D(1, 1);
        boxTex.SetPixel(0, 0, Color.white);
        boxTex.Apply();
    }

    private void OnDestroy()
    {
        if (boxTex != null)
        {
            Destroy(boxTex);
        }
    }

    private void Start()
    {
        SetPhase(startingPhase, showBanner: startingPhase != MonsterPhase.Incapacitated);
    }

    private void Update()
    {
        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.deltaTime;
        }

        if (autoAdvanceByTimer && CurrentPhase < MonsterPhase.Pack)
        {
            phaseTimer += Time.deltaTime;
            if (phaseTimer >= secondsPerPhase)
            {
                phaseTimer = 0f;
                AdvancePhase();
            }
        }

        if (enableTestHotkeys && Keyboard.current != null)
        {
            Keyboard kb = Keyboard.current;
            if (kb.digit1Key.wasPressedThisFrame) SetPhase(MonsterPhase.Incapacitated);
            else if (kb.digit2Key.wasPressedThisFrame) SetPhase(MonsterPhase.Hearing);
            else if (kb.digit3Key.wasPressedThisFrame) SetPhase(MonsterPhase.Sight);
            else if (kb.digit4Key.wasPressedThisFrame) SetPhase(MonsterPhase.Smell);
            else if (kb.digit5Key.wasPressedThisFrame) SetPhase(MonsterPhase.Pack);
            else if (kb.nKey.wasPressedThisFrame) AdvancePhase();
            else if (kb.f1Key.wasPressedThisFrame) showDebugHUD = !showDebugHUD;
        }
    }

    public void AdvancePhase()
    {
        if (CurrentPhase < MonsterPhase.Pack)
        {
            SetPhase(CurrentPhase + 1);
        }
    }

    public void SetPhase(MonsterPhase newPhase, bool showBanner = true)
    {
        CurrentPhase = newPhase;
        phaseTimer = 0f;

        MonsterBrain[] monsters = FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None);
        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] != null)
            {
                monsters[i].SetPhase(newPhase);
            }
        }

        if (showBanner && showRuleBanner)
        {
            TriggerRuleBanner(newPhase);
        }
    }

    private void TriggerRuleBanner(MonsterPhase phase)
    {
        switch (phase)
        {
            case MonsterPhase.Incapacitated:
                bannerTitle = "ТИШИНА...";
                bannerSubtitle = "Монстр ещё не проснулся.";
                break;
            case MonsterPhase.Hearing:
                bannerTitle = "ОН МОЖЕТ СЛЫШАТЬ";
                bannerSubtitle = "Приседай (Ctrl / C), чтобы двигаться тихо. Бег и прыжки выдают тебя.";
                break;
            case MonsterPhase.Sight:
                bannerTitle = "ОН МОЖЕТ ВИДЕТЬ";
                bannerSubtitle = "Держись в тени и за укрытиями. Свет делает тебя заметнее.";
                break;
            case MonsterPhase.Smell:
                bannerTitle = "ОН ЧУЕТ ТВОЙ ЗАПАХ";
                bannerSubtitle = "Не сиди на одном месте — он выследит тебя по следу.";
                break;
            case MonsterPhase.Pack:
                bannerTitle = "ОН НЕ ОДИН";
                bannerSubtitle = "Появилась стая. Если один увидит тебя — сбегутся остальные.";
                break;
        }

        bannerTimer = bannerDuration;
    }

    private void OnGUI()
    {
        if (boxTex == null)
        {
            return;
        }

        if (showRuleBanner && bannerTimer > 0f)
        {
            float alpha = Mathf.Clamp01(bannerTimer / 0.8f);
            float w = Mathf.Min(720f, Screen.width - 40f);
            float x = (Screen.width - w) * 0.5f;
            float y = 26f;

            GUI.color = new Color(0.05f, 0.02f, 0.02f, 0.78f * alpha);
            GUI.DrawTexture(new Rect(x, y, w, 74f), boxTex);
            GUI.color = Color.white;

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.25f, 0.2f, alpha);

            GUIStyle subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };
            subStyle.normal.textColor = new Color(0.92f, 0.92f, 0.92f, alpha);

            GUI.Label(new Rect(x, y + 6f, w, 34f), bannerTitle, titleStyle);
            GUI.Label(new Rect(x, y + 40f, w, 26f), bannerSubtitle, subStyle);
        }

        if (showDebugHUD)
        {
            DrawDebugHUD();
        }
    }

    private void DrawDebugHUD()
    {
        MonsterBrain primary = FindFirstObjectByType<MonsterBrain>();
        PlayerNoise pNoise = FindFirstObjectByType<PlayerNoise>();
        ScentTrail scent = FindFirstObjectByType<ScentTrail>();

        float w = 310f;
        float h = 162f;
        Rect rect = new Rect(14f, 14f, w, h);

        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(rect, boxTex);
        GUI.color = Color.white;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            richText = true
        };
        style.normal.textColor = Color.white;

        string stateText = primary != null ? primary.State.ToString() : "Нет монстра";
        string awarenessText = primary != null ? $"{Mathf.RoundToInt(primary.Awareness * 100f)}%" : "-";
        string lightText = primary != null ? primary.CurrentLightFactor.ToString("0.00") : "-";
        string noiseText = pNoise != null ? (pNoise.IsCrouching ? "Присед (тихо)" : (pNoise.IsRunning ? "Бег (громко!)" : "Ходьба")) : "-";
        string scentText = scent != null ? $"x{scent.CurrentCampIntensity:0.0} ({ScentTrail.ActiveNodes.Count} т.)" : "-";

        string info =
            $"<b>COBB MONSTER DEBUG</b>  [F1 скрыть]\n" +
            $"Фаза: <b><color=#ff6655>{CurrentPhase}</color></b>  |  Состояние: <b>{stateText}</b>\n" +
            $"Подозрение: {awarenessText}  |  Свет: {lightText}\n" +
            $"Игрок: {noiseText}  |  Запах: {scentText}\n" +
            $"Тест: [1-5] фаза, [N] след. фаза\n" +
            $"Управление: WASD, Shift бег, Ctrl/C присед";

        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f), info, style);

        if (primary != null)
        {
            Rect barBg = new Rect(rect.x + 10f, rect.y + rect.height - 18f, rect.width - 20f, 8f);
            GUI.color = new Color(0.25f, 0.25f, 0.25f, 0.9f);
            GUI.DrawTexture(barBg, boxTex);

            GUI.color = Color.Lerp(Color.yellow, Color.red, primary.Awareness);
            GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * primary.Awareness, barBg.height), boxTex);
            GUI.color = Color.white;
        }
    }
}
