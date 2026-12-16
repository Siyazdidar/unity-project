using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Attach to the Player (or let MonsterBrain auto-attach it at runtime).
/// Emits footsteps, sprint, and landing noises into NoiseSystem using the New Input System,
/// matching PlayerController's exact keys (LeftShift = run, LeftCtrl / C = crouch).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerNoise : MonoBehaviour
{
    [Header("Радиус шума (м)")]
    public float crouchRadius = 2.0f;
    public float walkRadius = 6.5f;
    public float runRadius = 15.0f;
    public float landingRadius = 11.0f;

    [Header("Интервал шагов (сек)")]
    public float crouchStepInterval = 0.75f;
    public float walkStepInterval = 0.52f;
    public float runStepInterval = 0.34f;

    [Header("Пороги")]
    public float minSpeed = 0.25f;
    public float minAirTimeForLandingNoise = 0.25f;

    public bool IsCrouching { get; private set; }
    public bool IsRunning { get; private set; }
    public float CurrentSpeed { get; private set; }
    public float LastEmittedRadius { get; private set; }
    public float LastNoiseTime { get; private set; } = -10f;

    private CharacterController controller;
    private Vector3 lastPosition;
    private float stepTimer;
    private float airTime;
    private bool wasGrounded = true;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        ResetPosition();
    }

    public void ResetPosition()
    {
        lastPosition = transform.position;
        stepTimer = airTime = 0f;
    }

    private void Update()
    {
        if (AsylumMenu.Blocking)
        {
            lastPosition = transform.position;
            return;
        }
        UpdatePostureFlags();

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;

        float measuredSpeed = delta.magnitude / dt;
        Vector3 ccVel = controller.velocity;
        ccVel.y = 0f;
        CurrentSpeed = Mathf.Max(measuredSpeed, ccVel.magnitude);

        HandleLandingNoise();
        HandleFootstepNoise();
    }

    private void UpdatePostureFlags()
    {
        Keyboard kb = Keyboard.current;
        bool crouchPressed = kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed);
        bool runPressed = kb != null && kb.leftShiftKey.isPressed;

        // Also infer crouch from CharacterController height in case player is under a low ceiling
        bool heightCrouched = controller != null && controller.height < 1.35f;

        IsCrouching = crouchPressed || heightCrouched;
        IsRunning = !IsCrouching && runPressed && CurrentSpeed > 4.2f;
    }

    private void HandleLandingNoise()
    {
        bool grounded = controller.isGrounded;
        if (!grounded)
        {
            airTime += Time.deltaTime;
        }
        else if (!wasGrounded && airTime >= minAirTimeForLandingNoise)
        {
            float radius = IsCrouching ? landingRadius * 0.5f : landingRadius;
            EmitNoise(radius, NoiseType.Landing);
            airTime = 0f;
        }
        else if (grounded)
        {
            airTime = 0f;
        }

        wasGrounded = grounded;
    }

    private void HandleFootstepNoise()
    {
        if (!controller.isGrounded || CurrentSpeed < minSpeed)
        {
            stepTimer = 0f;
            return;
        }

        float interval = walkStepInterval;
        float radius = walkRadius;
        NoiseType type = NoiseType.Footstep;

        if (IsCrouching)
        {
            interval = crouchStepInterval;
            radius = crouchRadius;
        }
        else if (IsRunning)
        {
            interval = runStepInterval;
            radius = runRadius;
            type = NoiseType.Sprint;
        }

        stepTimer += Time.deltaTime;
        if (stepTimer < interval)
        {
            return;
        }

        stepTimer = 0f;
        EmitNoise(radius, type);
    }

    private void EmitNoise(float radius, NoiseType type)
    {
        LastEmittedRadius = radius;
        LastNoiseTime = Time.time;
        NoiseSystem.Emit(transform.position, radius, type, gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        if (Time.time - LastNoiseTime < 1.5f && LastEmittedRadius > 0f)
        {
            Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, LastEmittedRadius);
        }
    }
}
