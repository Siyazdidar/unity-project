using UnityEngine;
using UnityEngine.InputSystem;

public sealed class HospitalLift : MonoBehaviour
{
    private static readonly string[] Floors = { "Basement", "First floor", "Second floor" };
    private readonly Vector3[] stops = new Vector3[3];
    private PlayerController player;
    private CharacterController body;
    private AudioSource motor;
    private bool ready, choosing, nearby;
    private int floor, selected;
    private float ride, noticeUntil;
    private Vector3 arrival;
    public bool Busy => choosing || ride > 0f;

    private void Update()
    {
        if (AsylumMenu.Blocking) return;
        if (!ready)
        {
            var cabin = GameObject.Find("Elevator");
            var upper = GameObject.Find("Elevator_Door");
            var lower = GameObject.Find("Elevator_Door (1)");
            if (!cabin || !upper || !lower) return;
            stops[0] = lower.transform.position;
            stops[2] = upper.transform.position;
            stops[1] = new Vector3(stops[0].x, cabin.transform.position.y, stops[0].z);
            player = GetComponent<PlayerController>();
            body = GetComponent<CharacterController>();
            motor = gameObject.AddComponent<AudioSource>();
            motor.volume = .23f;
            var samples = new float[24000];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / 16000f;
                float envelope = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1.5f - t) * 5f);
                samples[i] = envelope * (.28f * Mathf.Sin(2 * Mathf.PI * 135 * t)
                    + .14f * Mathf.Sin(2 * Mathf.PI * 270 * t));
            }
            motor.clip = AudioClip.Create("Lift motor", samples.Length, 1, 16000, false);
            motor.clip.SetData(samples, 0);
            ready = true;
        }
        if (MonsterAttackHandler.AnyPlayerDead) { choosing = false; ride = 0; nearby = false; return; }
        if (ride > 0)
        {
            float before = ride;
            ride = Mathf.Max(0, ride - Time.deltaTime);
            if (before > .75f && ride <= .75f) player.StepOutOfLift(arrival);
            return;
        }
        var kb = Keyboard.current;
        if (kb == null) return;
        nearby = false;
        for (int i = 0; i < stops.Length; i++)
        {
            var delta = transform.position - stops[i];
            if (Mathf.Abs(delta.y) > 1.3f || new Vector2(delta.x, delta.z).magnitude > 2.4f) continue;
            floor = i;
            nearby = true;
            break;
        }
        if (!nearby) { choosing = false; return; }
        if (!choosing)
        {
            if (kb.eKey.wasPressedThisFrame) { choosing = true; selected = (floor + 1) % 3; }
            return;
        }
        if (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
            selected = 3 - floor - selected;
        if (kb.eKey.wasPressedThisFrame) choosing = false;
        if (!kb.enterKey.wasPressedThisFrame || !choosing) return;
        choosing = false;
        // Exit on the corridor side of the shaft, with clearance for the player's capsule.
        foreach (float distance in new[] { 1.1f, 1.6f, 2.1f })
        {
            Vector3 origin = stops[selected] + Vector3.back * distance + Vector3.up;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 1.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .7f) continue;
            Vector3 feet = hit.point + Vector3.up * .08f;
            if (Physics.CheckCapsule(feet + Vector3.up * body.radius, feet + Vector3.up * (body.height - body.radius),
                body.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            arrival = feet;
            ride = 1.5f;
            motor.Play();
            return;
        }
        noticeUntil = Time.time + 2;
    }

    private void OnGUI()
    {
        if (AsylumMenu.Blocking || MonsterAttackHandler.AnyPlayerDead) return;
        if (ride > 0)
        {
            float cover = Mathf.Clamp01(Mathf.Min(1.5f - ride, ride) * 4f);
            float width = Screen.width * .5f * cover;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, width, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width - width, 0, width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        else if (nearby)
        {
            string text = choosing ? "Lift to " + Floors[selected] + "   |   ↑ ↓ Select   Enter Ride   E Cancel"
                : Time.time < noticeUntil ? "Lift landing blocked" : "[ E ]  Lift   ·   " + Floors[floor];
            float width = Mathf.Min(390, Screen.width);
            GUI.Box(new Rect((Screen.width - width) / 2, Screen.height * .68f, width, 30), text);
        }
    }

    private void OnDestroy()
    {
        if (motor && motor.clip) Destroy(motor.clip);
    }
}
