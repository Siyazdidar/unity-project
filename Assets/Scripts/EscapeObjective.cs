using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PlayerController))]
public sealed class EscapeObjective : MonoBehaviour
{
    public MonsterPhaseManager phases;
    public Transform[] keys;
    public Transform exit;
    public Light exitLight;

    public int Collected { get; private set; }
    public bool Escaped { get; private set; }

    private const string RecordKey = "Asylum.FourKeys.BestEscapeSeconds";
    private static readonly MonsterPhase[] Levels = { MonsterPhase.Hearing, MonsterPhase.Sight, MonsterPhase.Smell, MonsterPhase.Pack };
    private static readonly string[] Senses = { "Dormant", "Hearing", "Hearing and sight", "Hearing, sight and smell", "Two hunters: sight / hearing" };
    private static readonly string[] Alerts = {
        "Find four keys. One is on the second floor.",
        "It can hear your footsteps. Hold Ctrl or C to sneak.",
        "It can see you now. Stay out of sight.",
        "It can track your scent. One key left.",
        "There are two. One sees, one hears. Reach the main entrance!"
    };
    private static readonly Color Gold = new Color(1f, .79f, .38f);
    private static readonly Color Mint = new Color(.46f, 1f, .77f);
    private Transform eye;
    private PlayerController player;
    private float started, alertUntil, elapsed, best, wonAt;
    private GUIStyle label;
    private bool Unlocked => Collected == Levels.Length;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        eye = GetComponentInChildren<Camera>().transform;
        gameObject.AddComponent<AsylumMenu>();
    }

    internal void BeginRun(AsylumSave save)
    {
        started = Time.time - (save?.elapsed ?? 0f);
        alertUntil = Time.time + 5f;
        if (save == null) return;

        for (int i = 0; i < keys.Length; i++)
            keys[i].gameObject.SetActive((save.keyMask & (1 << i)) == 0);
        Collected = save.Count;
        player.Restore(save);
        GetComponent<AsylumMood>().SetFlashlight(save.flashlight);
        if (Unlocked) exitLight.color = Mint;
        // Don't respawn the hunter within striking distance of the checkpoint.
        foreach (var brain in FindObjectsByType<MonsterBrain>())
        {
            if (Vector3.Distance(brain.transform.position, transform.position) >= 8f) continue;
            foreach (Transform point in brain.patrolPoints)
            {
                if (point && Vector3.Distance(point.position, transform.position) > 10f &&
                    brain.GetComponent<NavMeshAgent>().Warp(point.position)) break;
            }
        }
        phases.SetPhase(Levels[Collected - 1], false);
    }

    private void SaveCheckpoint()
    {
        int mask = 0;
        for (int i = 0; i < keys.Length; i++)
            if (!keys[i].gameObject.activeSelf) mask |= 1 << i;
        var save = new AsylumSave
        {
            keyMask = mask, position = transform.position, yaw = transform.eulerAngles.y,
            elapsed = Time.time - started, practice = player.UsedInvincibility,
            flashlight = GetComponent<AsylumMood>().FlashlightOn
        };
        save.Write();
    }

    private void Update()
    {
        if (AsylumMenu.Blocking) return;
        if (Escaped)
        {
            if (Time.unscaledTime - wonAt > .65f && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                AsylumMenu.Replay();
            return;
        }

        foreach (Transform key in keys)
        {
            if (key.gameObject.activeSelf)
                key.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
        }
    }

    private bool WithinReach(Transform target)
    {
        Vector3 delta = target.position - eye.position;
        return delta.sqrMagnitude <= 2.3f * 2.3f &&
               Vector3.Dot(eye.forward, delta.normalized) > .52f &&
               !Physics.Linecast(eye.position, target.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private Transform Nearby()
    {
        foreach (Transform key in keys)
            if (key.gameObject.activeSelf && WithinReach(key)) return key;
        return WithinReach(exit) ? exit : null;
    }

    // DoorInteract routes one E press to exactly one interaction.
    public bool TryInteract()
    {
        if (AsylumMenu.Blocking || Escaped || MonsterAttackHandler.AnyPlayerDead) return true;
        Transform target = Nearby();
        if (target == null) return false;
        if (target == exit)
        {
            if (Unlocked) Win();
            return true;
        }

        target.gameObject.SetActive(false);
        Collected++;
        phases.SetPhase(Levels[Collected - 1], showBanner: false);
        NoiseSystem.Emit(target.position, 12f, NoiseType.Interaction, gameObject);
        alertUntil = Time.time + 4.5f;
        if (Unlocked) exitLight.color = Mint;
        SaveCheckpoint();
        GetComponent<AsylumMood>().KeySound();
        player.ReachForKey();
        return true;
    }

    private void Win()
    {
        Escaped = true;
        AsylumSave.Clear();
        wonAt = Time.unscaledTime;
        elapsed = Time.time - started;
        if (!player.UsedInvincibility)
        {
            best = Mathf.Min(elapsed, PlayerPrefs.GetFloat(RecordKey, float.MaxValue));
            PlayerPrefs.SetFloat(RecordKey, best);
            PlayerPrefs.Save();
        }

        player.enabled = false;
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>())
        {
            brain.enabled = false;
            var agent = brain.GetComponent<NavMeshAgent>();
            if (agent.isOnNavMesh) agent.isStopped = true;
            foreach (AudioSource audioSource in brain.GetComponentsInChildren<AudioSource>())
                audioSource.Stop();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private Transform NearestGoal()
    {
        if (Unlocked) return exit;
        Transform nearest = null;
        float distance = float.MaxValue;
        foreach (Transform key in keys)
        {
            if (!key.gameObject.activeSelf) continue;
            // Prefer keys on this floor over a key directly above or below the player.
            float d = (key.position - transform.position).sqrMagnitude;
            if ((key.position.y > 3f) != (transform.position.y > 2f)) d += 2500f;
            if (d >= distance) continue;
            nearest = key;
            distance = d;
        }
        return nearest;
    }

    private void Panel(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void Text(Rect rect, string text, int size, Color color)
    {
        label.fontSize = size;
        label.normal.textColor = color;
        GUI.Label(rect, text, label);
    }

    private void OnGUI()
    {
        if (AsylumMenu.Blocking || eye == null || MonsterAttackHandler.AnyPlayerDead || Event.current.type != EventType.Repaint) return;
        label ??= new GUIStyle(GUI.skin.label);
        label.alignment = TextAnchor.MiddleCenter;
        label.fontStyle = FontStyle.Bold;
        float scale = Mathf.Min(Screen.width / 595f, Mathf.Clamp(Mathf.Min(Screen.width / 920f, Screen.height / 520f), .65f, 2.5f));
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;
        float cx = w * .5f, cy = h * .5f;
        var ink = new Color(.02f, .035f, .04f, .87f);
        Color accent = Unlocked ? Mint : Gold;
        if (Escaped)
        {
            float fade = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - wonAt) / .55f);
            Panel(new Rect(0, 0, w, h), new Color(.01f, .04f, .04f, fade));
            if (fade < 1f)
            {
                GUI.matrix = previous;
                return;
            }
            Text(new Rect(0, cy - 102, w, 30), $"{Collected} / {Levels.Length}     •     EXIT UNLOCKED", 16, Mint);
            Text(new Rect(0, cy - 68, w, 66), "YOU ESCAPED", 44, Color.white);
            string result = player.UsedInvincibility ? "Practice run" : $"Best  {best:F1} s";
            Text(new Rect(0, cy + 6, w, 34), $"Time  {elapsed:F1} s      /      {result}", 18, Mint);
            Text(new Rect(0, cy + 62, w, 32), "R   Play again       Esc   Main menu", 17, Color.white);
        }
        else
        {
            Panel(new Rect(14, 14, 232, 60), ink);
            Panel(new Rect(14, 14, 3, 60), accent);
            Text(new Rect(17, 17, 229, 26), $"KEYS     {Collected} / {Levels.Length}", 18, accent);
            Text(new Rect(17, 43, 229, 24), Senses[Collected], 15, Color.white);
            if (Collected > 0 && alertUntil - Time.time > 2f)
                Text(new Rect(14, player.UsedInvincibility ? 113 : 77, 232, 25), "Checkpoint saved", 15, Mint);
            if (player.UsedInvincibility)
            {
                Panel(new Rect(14, 78, 232, 32), ink);
                string status = player.IsInvincible ? "[ I ]   INVINCIBLE" : "[ I ]   Damage enabled";
                Text(new Rect(14, 78, 232, 32), status, 15, player.IsInvincible ? Mint : Gold);
            }

            Transform goal = NearestGoal();
            Vector3 delta = goal.position - transform.position;
            string name = Unlocked ? "Exit" : "Key";
            bool right = transform.position.x >= 0;
            Vector3 bottom = new Vector3(right ? 6.4f : -6.1f, 0f, .9f);
            Vector3 top = new Vector3(right ? 13.65f : -13.33f, 3.83f, 3.38f);
            if (transform.position.y < -1f)
            {
                name = "Stairs up";
                delta = new Vector3(17f, 0f, -6f) - transform.position;
            }
            else if (goal.position.y > 3f && transform.position.y < 3.6f)
            {
                name = "Second floor";
                bool onStairs = transform.position.y > .4f || Vector3.Distance(transform.position, bottom) < 1.5f;
                delta = (onStairs ? top : bottom) - transform.position;
            }
            else if (goal.position.y < 3f && transform.position.y > .5f)
            {
                name = "Stairs down";
                bool onStairs = transform.position.y < 3.5f || Vector3.Distance(transform.position, top) < 1.5f;
                delta = (onStairs ? bottom : top) - transform.position;
            }
            delta.y = 0;
            float angle = Vector3.SignedAngle(transform.forward, delta, Vector3.up);
            string dir = Mathf.Abs(angle) > 150 ? "behind" : Mathf.Abs(angle) < 20 ? "ahead" : angle < 0 ? "left" : "right";
            Panel(new Rect(w - 234, 14, 220, 36), ink);
            Text(new Rect(w - 234, 14, 220, 36), $"{name} {dir}  ·  {delta.magnitude:F0} m", 16, accent);
            Panel(new Rect(cx - 2, cy - 2, 4, 4), Color.white);

            Transform target = Nearby();
            string hint = null;
            if (target == exit) hint = Unlocked ? "[ E ]   Leave the hospital" : $"Exit locked. Keys left: {Levels.Length - Collected}";
            else if (target != null) hint = "[ E ]   Pick up key";
            else if (Time.time < alertUntil) hint = Alerts[Collected];
            if (hint != null)
            {
                float width = Mathf.Min(570, w - 16);
                Panel(new Rect(cx - width / 2, h - 66, width, 46), ink);
                Text(new Rect(cx - width / 2, h - 66, width, 46), hint, 17, accent);
            }
        }
        GUI.matrix = previous;
    }
}
