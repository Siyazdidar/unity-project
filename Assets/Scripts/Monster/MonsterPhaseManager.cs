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
    [Tooltip("Клавиши: [1-5] выбор фазы, [N] следующая фаза, [F1] показать/to hide Debug HUD.")]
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

        MonsterBrain[] monsters = FindObjectsByType<MonsterBrain>();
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
                bannerTitle = "SILENCE";
                bannerSubtitle = "It is still asleep.";
                break;
            case MonsterPhase.Hearing:
                bannerTitle = "IT CAN HEAR YOU";
                bannerSubtitle = "Crouch with Ctrl or C. Running and jumping give you away.";
                break;
            case MonsterPhase.Sight:
                bannerTitle = "IT CAN SEE YOU";
                bannerSubtitle = "Stay in the shadows. Keep cover between you and the hunter.";
                break;
            case MonsterPhase.Smell:
                bannerTitle = "IT HAS YOUR SCENT";
                bannerSubtitle = "Keep moving. It can follow your trail.";
                break;
            case MonsterPhase.Pack:
                bannerTitle = "THERE ARE TWO";
                bannerSubtitle = "One sees. The other hears. Reach the main entrance.";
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
        MonsterBrain primary = FindAnyObjectByType<MonsterBrain>();
        PlayerNoise pNoise = FindAnyObjectByType<PlayerNoise>();
        ScentTrail scent = FindAnyObjectByType<ScentTrail>();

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

        string stateText = primary != null ? primary.State.ToString() : "No monster";
        string awarenessText = primary != null ? $"{Mathf.RoundToInt(primary.Awareness * 100f)}%" : "-";
        string lightText = primary != null ? primary.CurrentLightFactor.ToString("0.00") : "-";
        string noiseText = pNoise != null ? (pNoise.IsCrouching ? "Crouching (quiet)" : (pNoise.IsRunning ? "Running (loud)" : "Walking")) : "-";
        string scentText = scent != null ? $"x{scent.CurrentCampIntensity:0.0} ({ScentTrail.ActiveNodes.Count} nodes)" : "-";

        string info =
            $"<b>COBB MONSTER DEBUG</b>  [F1 to hide]\n" +
            $"Phase: <b><color=#ff6655>{CurrentPhase}</color></b>  |  State: <b>{stateText}</b>\n" +
            $"Suspicion: {awarenessText}  |  Light: {lightText}\n" +
            $"Player: {noiseText}  |  Scent: {scentText}\n" +
            $"Test: [1-5] phase, [N] next phase\n" +
            $"Controls: WASD, Shift to run, Ctrl/C to crouch";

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
