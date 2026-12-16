using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles monster hits, horror jumpscare camera lock, red screen flash,
/// and instant scene restart (Press R) using New Input System.
/// Also exposes onPlayerCaught UnityEvent so teammates can plug in custom Game Over UI.
/// </summary>
public class MonsterAttackHandler : MonoBehaviour
{
    [Header("Урон и смерть")]
    [Tooltip("1 = классическая мгновенная смерть со скримером (как в Cobb Can Move / Outlast).")]
    public int hitsToKill = 1;
    public float jumpscareDuration = 1.4f;
    public float cameraShakeIntensity = 0.14f;
    public float monsterHeadHeight = 1.75f;

    [Header("Рестарт сцены")]
    public bool allowQuickRestartWithR = true;
    public bool showBuiltInGameOverOverlay = true;

    [Header("События")]
    public UnityEvent onPlayerHit;
    public UnityEvent onPlayerCaught;

    public static bool AnyPlayerDead { get; private set; }
    public bool IsPlayerDead { get; private set; }
    public int CurrentHitsTaken { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetStaticState()
    {
        AnyPlayerDead = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AnyPlayerDead = false;
    }

    private Transform caughtPlayer;
    private Camera playerCamera;
    private Transform killerMonster;
    private float deathTime;
    private float flashAlpha;
    private Vector3 savedCamLocalPos;
    private Texture2D overlayTex;

    private void Awake()
    {
        overlayTex = new Texture2D(1, 1);
        overlayTex.SetPixel(0, 0, Color.white);
        overlayTex.Apply();
    }

    private void OnDestroy()
    {
        if (overlayTex != null)
        {
            Destroy(overlayTex);
        }
    }

    public void HandleAttack(MonsterBrain monster, Transform player)
    {
        if (IsPlayerDead || player == null)
        {
            return;
        }

        if (player.TryGetComponent<PlayerController>(out var controller) && controller.IsInvincible)
            return;

        CurrentHitsTaken++;
        flashAlpha = 0.75f;
        onPlayerHit?.Invoke();

        if (CurrentHitsTaken < Mathf.Max(1, hitsToKill))
        {
            return;
        }

        KillPlayer(monster, player);
    }

    private void KillPlayer(MonsterBrain monster, Transform player)
    {
        AnyPlayerDead = true;
        IsPlayerDead = true;
        caughtPlayer = player;
        killerMonster = monster != null ? monster.transform : transform;
        deathTime = Time.unscaledTime;
        flashAlpha = 0.9f;

        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.enabled = false;
        }

        playerCamera = player.GetComponentInChildren<Camera>();
        if (playerCamera != null)
        {
            savedCamLocalPos = playerCamera.transform.localPosition;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        onPlayerCaught?.Invoke();
    }

    private void Update()
    {
        if (flashAlpha > 0f && !IsPlayerDead)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * 1.8f);
        }

        if (!IsPlayerDead)
        {
            return;
        }

        float elapsed = Time.unscaledTime - deathTime;

        // Jumpscare camera whip toward monster's face + camera shake
        if (playerCamera != null && killerMonster != null)
        {
            Vector3 lookTarget = killerMonster.position + Vector3.up * monsterHeadHeight;
            Vector3 dir = lookTarget - playerCamera.transform.position;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                playerCamera.transform.rotation = Quaternion.Slerp(playerCamera.transform.rotation, targetRot, Time.unscaledDeltaTime * 14f);
            }

            if (elapsed < jumpscareDuration)
            {
                float shakeAmp = cameraShakeIntensity * (1f - elapsed / jumpscareDuration);
                playerCamera.transform.localPosition = savedCamLocalPos + Random.insideUnitSphere * shakeAmp;
            }
            else
            {
                playerCamera.transform.localPosition = savedCamLocalPos;
            }
        }

        if (allowQuickRestartWithR && elapsed > 0.6f && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            AnyPlayerDead = false;
            ScentTrail.Clear();
            NoiseSystem.ClearHistory();
            AsylumMenu.Retry();
        }
    }

    private void OnGUI()
    {
        if (overlayTex == null)
        {
            return;
        }

        // Hit flash
        if (flashAlpha > 0.01f && !IsPlayerDead)
        {
            GUI.color = new Color(0.65f, 0f, 0f, flashAlpha * 0.55f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), overlayTex);
            GUI.color = Color.white;
        }

        if (!IsPlayerDead || !showBuiltInGameOverOverlay)
        {
            return;
        }

        float elapsed = Time.unscaledTime - deathTime;
        float bgAlpha = Mathf.Clamp01(elapsed / 0.8f) * 0.78f;

        GUI.color = new Color(0.12f, 0f, 0f, bgAlpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), overlayTex);
        GUI.color = Color.white;

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 48,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        titleStyle.normal.textColor = new Color(0.95f, 0.15f, 0.15f, 1f);

        GUIStyle subStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter
        };
        subStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(0, Screen.height * 0.36f, Screen.width, 70), "IT CAUGHT YOU", titleStyle);

        if (allowQuickRestartWithR && elapsed > 0.6f)
        {
            GUI.Label(new Rect(0, Screen.height * 0.52f, Screen.width, 40), "R   Retry       Esc   Main menu", subStyle);
        }
    }
}
