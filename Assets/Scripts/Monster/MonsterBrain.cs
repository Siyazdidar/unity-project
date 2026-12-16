using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public enum MonsterPhase { Incapacitated, Hearing, Sight, Smell, Pack }
public enum MonsterState { Idle, Patrol, Investigate, Chase, Search, Retreat }

/// <summary>
/// Cobb Can Move style adaptive horror monster AI.
/// Evolves through 5 stacking phases:
/// 0. Incapacitated - dormant/crippled until triggered
/// 1. Hearing       - hunts footsteps, sprint, landings, and doors
/// 2. Sight         - adds vision cone, crouch stealth, and light-level detection
/// 3. Smell         - tracks decaying ScentTrail and sniffs out camping players
/// 4. Pack          - spawns pack clones and coordinates hunts via pack howls
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterBrain : MonoBehaviour
{
    [Header("Ссылки")]
    public Transform player;
    [Tooltip("Префаб монстра для фазы Pack. Если пусто — клонирует этот объект.")]
    public GameObject monsterPrefab;
    [Tooltip("Необязательный альтернативный материал (например Skin2) для клонов стаи.")]
    public Material packCloneMaterial;
    public Animator animator;

    [Header("Авто-интеграция (удобно без правки карты)")]
    [Tooltip("Автоматически находит PlayerController и вешает PlayerNoise + ScentTrail на игрока.")]
    public bool autoSetupPlayerComponents = true;

    [Header("Фаза (Cobb Can Move)")]
    public MonsterPhase phase = MonsterPhase.Incapacitated;

    [Header("Слух (фаза Hearing+)")]
    public float hearingMultiplier = 1.0f;
    [Tooltip("Если громкий шум ближе этой дистанции — монстр сразу бежит проверять.")]
    public float urgentNoiseDistance = 7.5f;
    [Tooltip("Если игрок почти вплотную — монстр чувствует его даже вслепую.")]
    public float closeContactRadius = 2.0f;

    [Header("Зрение и Свет (фаза Sight+)")]
    public float viewDistance = 20f;
    public float viewAngle = 110f;
    public float peripheralDistance = 4.5f;
    public float eyeHeight = 1.75f;
    [Tooltip("Множитель дальности зрения, когда игрок сидит в приседе.")]
    [Range(0.25f, 1f)] public float crouchVisibilityMultiplier = 0.6f;
    [Tooltip("Учитывать ближайшие источники света (как в Cobb Can Move).")]
    public bool reactToLightLevel = true;
    public float lightCheckRadius = 12f;
    public LayerMask obstacleMask = ~0;

    [Header("Стелс: подозрение")]
    public float spotTime = 1.35f;
    public float awarenessDecay = 0.45f;
    [Range(0f, 1f)] public float suspicionThreshold = 0.3f;

    [Header("Обоняние (фаза Smell+)")]
    public float smellRadius = 13f;

    [Header("Патруль и блуждание")]
    public Transform[] patrolPoints;
    public float patrolWaitTime = 2.5f;
    [Tooltip("Если patrolPoints пуст — монстр сам ходит по случайным точкам NavMesh.")]
    public bool roamRandomlyWithoutPatrolPoints = true;
    public float roamMinDistance = 6f;
    public float roamMaxDistance = 18f;

    [Header("Движение и атака")]
    public float walkSpeed = 2.2f;
    public float investigateSpeed = 3.2f;
    public float chaseSpeed = 5.4f;
    public float attackRange = 1.85f;
    public float attackCooldown = 1.4f;
    public float searchTime = 6.5f;
    public float cornerPredictionDistance = 3.0f;
    public float stuckTimeout = 3.5f;

    [Header("Стая (фаза Pack)")]
    [Tooltip("В финале с четырьмя ключами один монстр видит, второй слышит.")]
    public bool splitPackSenses;
    public int packSize = 2;
    public float packSpawnMinDistFromPlayer = 10f;
    public float packHowlRadius = 35f;
    public bool isPackMember = false;

    private bool SplitPair => phase == MonsterPhase.Pack && splitPackSenses;
    public bool CanHear => SplitPair ? isPackMember : phase >= MonsterPhase.Hearing;
    public bool CanSee => SplitPair ? !isPackMember : phase >= MonsterPhase.Sight;
    public bool CanSmell => !SplitPair && phase >= MonsterPhase.Smell;

    [Header("События (можно привязать UI/Звук/Логику)")]
    public UnityEvent<MonsterPhase> onPhaseChanged;
    public UnityEvent<MonsterState> onStateChanged;
    public UnityEvent onPlayerSpotted;
    public UnityEvent onAttackPlayer;

    public MonsterState State { get; private set; } = MonsterState.Idle;
    public float Awareness => awareness;
    public bool SeesPlayer => seesPlayer;
    public float CurrentLightFactor { get; private set; } = 1f;
    public Vector3 LastKnownPos => lastKnownPos;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int CrippledHash = Animator.StringToHash("Crippled");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int RageHash = Animator.StringToHash("Rage");

    private NavMeshAgent agent;
    private CharacterController playerController;
    private PlayerNoise playerNoise;
    private MonsterAudio monsterAudio;
    private MonsterAttackHandler attackHandler;

    private Vector3 lastKnownPos;
    private Vector3 lastPlayerVelocity;
    private Vector3 prevPlayerPos;
    private Vector3 lastProgressPos;
    private float stuckTimer;

    private float searchTimer;
    private float searchSubPointTimer;
    private float awareness;
    private float nextAttackTime;
    private DoorOpen blockedDoor;
    private Vector3 blockedPoint;
    private float retreatStart;
    private bool retreatMoving;
    private NavMeshPath reachabilityPath;
    private float nextScentCheck;
    private float nextPatrolCheck;
    private float nextLightCheckTime;
    private float nextPackHowlTime;
    private float lastHeardAt = float.NegativeInfinity;
    private float roarPauseUntil;

    private int patrolIndex = -1;
    private float patrolWaitTimer;
    private bool hasRoamDestination;
    private bool followingScent;
    private float lastScentTimestamp = -1f;
    private bool seesPlayer;
    private bool packSpawned;
    private bool isUrgentInvestigate;

    private Light[] cachedSceneLights = Array.Empty<Light>();
    private float nextLightCacheTime;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        monsterAudio = GetComponent<MonsterAudio>();
        attackHandler = GetComponent<MonsterAttackHandler>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null)
        {
            // Prevent root motion from fighting NavMeshAgent movement
            animator.applyRootMotion = false;
        }
    }

    private void OnEnable()
    {
        NoiseSystem.OnNoiseDetailed += OnNoiseHeardDetailed;
        DoorOpen.Closing += OnDoorClosing;
    }

    private void OnDisable()
    {
        NoiseSystem.OnNoiseDetailed -= OnNoiseHeardDetailed;
        DoorOpen.Closing -= OnDoorClosing;
    }

    private void Start()
    {
        ResolvePlayerReference();
        EnsureOnNavMesh();
        lastProgressPos = transform.position;
        if (player != null)
        {
            prevPlayerPos = player.position;
        }

        ApplyPhase(phase, announce: false);
    }

    // ---------- AUTO-DISCOVERY ----------
    public void ResolvePlayerReference()
    {
        if (player == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                player = pc.transform;
            }
        }

        if (player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
            {
                player = tagged.transform;
            }
        }

        if (player == null)
        {
            CharacterController cc = FindAnyObjectByType<CharacterController>();
            if (cc != null)
            {
                player = cc.transform;
            }
        }

        if (player == null)
        {
            return;
        }

        playerController = player.GetComponent<CharacterController>();
        playerNoise = player.GetComponent<PlayerNoise>();

        if (autoSetupPlayerComponents)
        {
            if (playerNoise == null && playerController != null)
            {
                playerNoise = player.gameObject.AddComponent<PlayerNoise>();
            }

            if (player.GetComponent<ScentTrail>() == null)
            {
                player.gameObject.AddComponent<ScentTrail>();
            }
        }
    }

    private bool EnsureOnNavMesh()
    {
        if (agent == null || !agent.enabled)
        {
            return false;
        }

        if (agent.isOnNavMesh)
        {
            return true;
        }

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
            return agent.isOnNavMesh;
        }

        return false;
    }

    private bool IsAgentReady()
    {
        return agent != null && agent.enabled && agent.isOnNavMesh;
    }

    // ---------- ФАЗЫ (COBB CAN MOVE) ----------
    public void SetPhase(MonsterPhase newPhase)
    {
        bool upgraded = newPhase > phase;
        ApplyPhase(newPhase, announce: upgraded);
    }

    private void ApplyPhase(MonsterPhase newPhase, bool announce)
    {
        bool enteringPair = phase != MonsterPhase.Pack && newPhase == MonsterPhase.Pack && splitPackSenses;
        phase = newPhase;
        if (enteringPair)
        {
            // Don't carry a scent trail or the previous sound target into the visual hunt.
            followingScent = false;
            isUrgentInvestigate = false;
            awareness = 0f;
            seesPlayer = false;
            lastKnownPos = transform.position;
            if (IsAgentReady()) agent.ResetPath();
            SetState(MonsterState.Idle);
        }
        onPhaseChanged?.Invoke(phase);

        if (phase == MonsterPhase.Incapacitated)
        {
            if (IsAgentReady())
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            SetState(MonsterState.Idle);
            SetBool(CrippledHash, true);
            SetFloat(SpeedHash, 0f);
            return;
        }

        SetBool(CrippledHash, false);
        if (IsAgentReady())
        {
            agent.isStopped = false;
        }

        if (announce)
        {
            TriggerRage(0.85f);
        }

        if (phase == MonsterPhase.Pack && !isPackMember && !packSpawned)
        {
            packSpawned = true;
            SpawnPack();
        }
    }

    private void SpawnPack()
    {
        GameObject sourcePrefab = monsterPrefab != null ? monsterPrefab : gameObject;

        int count = SplitPair ? 1 : packSize;
        for (int i = 0; i < count; i++)
        {
            if (!TryFindPackSpawnPoint(out Vector3 spawnPos))
            {
                continue;
            }

            GameObject clone = Instantiate(sourcePrefab, spawnPos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            clone.name = SplitPair ? "CobbMonster (Hearing)" : $"{gameObject.name}_PackClone_{i + 1}";

            if (packCloneMaterial != null)
            {
                foreach (SkinnedMeshRenderer smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.sharedMaterial = packCloneMaterial;
                }
            }

            MonsterBrain brain = clone.GetComponent<MonsterBrain>();
            if (brain != null)
            {
                brain.isPackMember = true;
                brain.splitPackSenses = splitPackSenses;
                brain.attackRange = attackRange;
                brain.closeContactRadius = closeContactRadius;
                brain.packSpawned = true;
                brain.player = player;
                brain.patrolPoints = patrolPoints;
                brain.monsterPrefab = null;
                brain.phase = MonsterPhase.Pack;
                brain.ApplyPhase(MonsterPhase.Pack, announce: false);
            }
        }
    }

    private bool TryFindPackSpawnPoint(out Vector3 result)
    {
        // Use known walkable patrol points, even when the player locked the basement door.
        if (SplitPair && player != null && patrolPoints != null)
        {
            float bestDistance = float.PositiveInfinity;
            result = default;
            foreach (var point in patrolPoints)
            {
                if (point == null || !NavMesh.SamplePosition(point.position, out var nav, 1f, agent.areaMask)) continue;
                float distance = Vector3.Distance(nav.position, player.position);
                if (distance < packSpawnMinDistFromPlayer || distance >= bestDistance ||
                    Vector3.Distance(nav.position, transform.position) < 4f) continue;
                bestDistance = distance;
                result = nav.position;
            }
            if (!float.IsPositiveInfinity(bestDistance)) return true;
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(7f, 18f);
            Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            {
                if (player == null || Vector3.Distance(hit.position, player.position) >= packSpawnMinDistFromPlayer)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        // Fallback near monster if arena is compact
        Vector3 fallback = transform.position + UnityEngine.Random.insideUnitSphere * 6f;
        fallback.y = transform.position.y;
        if (NavMesh.SamplePosition(fallback, out NavMeshHit fallbackHit, 8f, NavMesh.AllAreas))
        {
            result = fallbackHit.position;
            return true;
        }

        result = transform.position;
        return false;
    }

    // ---------- ОСНОВНОЙ ЦИКЛ ----------
    private void Update()
    {
        if (AsylumMenu.Blocking) return;
        if (player == null)
        {
            ResolvePlayerReference();
            if (player == null)
            {
                return;
            }
        }

        if (MonsterAttackHandler.AnyPlayerDead || (attackHandler != null && attackHandler.IsPlayerDead))
        {
            if (IsAgentReady())
            {
                agent.isStopped = true;
            }

            SetFloat(SpeedHash, 0f);
            return;
        }

        if (CanSee) TrackPlayerVelocity();

        if (phase == MonsterPhase.Incapacitated)
        {
            SetFloat(SpeedHash, 0f);
            return;
        }

        if (!IsAgentReady() && !EnsureOnNavMesh())
        {
            return;
        }

        if (Time.time < roarPauseUntil)
        {
            agent.isStopped = true;
            if (!SplitPair) FacePosition(player.position, 4f);
            SetFloat(SpeedHash, 0f);
            return;
        }

        agent.isStopped = false;

        if (State != MonsterState.Retreat && !agent.pathPending && agent.hasPath &&
            agent.pathStatus == NavMeshPathStatus.PathPartial && agent.remainingDistance < 1.5f)
        {
            LeaveDoor(agent.pathEndPosition, null);
        }
        if (State == MonsterState.Retreat)
        {
            UpdateRetreat();
            float speed = agent.velocity.magnitude;
            SetFloat(SpeedHash, speed);
            monsterAudio?.UpdateMovementAudio(speed, State, player);
            return;
        }
        UpdateAwareness();
        CheckCloseContact();

        switch (State)
        {
            case MonsterState.Idle:
                UpdateIdle();
                break;
            case MonsterState.Patrol:
                UpdatePatrol();
                break;
            case MonsterState.Investigate:
                UpdateInvestigate();
                break;
            case MonsterState.Chase:
                UpdateChase();
                break;
            case MonsterState.Search:
                UpdateSearch();
                break;
        }

        float currentSpeed = agent.velocity.magnitude;
        SetFloat(SpeedHash, currentSpeed);
        monsterAudio?.UpdateMovementAudio(currentSpeed, State, player);
    }

    private void TrackPlayerVelocity()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 rawVel = (player.position - prevPlayerPos) / dt;
        rawVel.y = 0f;
        lastPlayerVelocity = Vector3.Lerp(lastPlayerVelocity, rawVel, 8f * Time.deltaTime);
        prevPlayerPos = player.position;
    }

    // ---------- ЗРЕНИЕ + СВЕТ + ПОДОЗРЕНИЕ ----------
    private void UpdateAwareness()
    {
        if (reactToLightLevel && Time.time >= nextLightCheckTime)
        {
            nextLightCheckTime = Time.time + 0.35f;
            CurrentLightFactor = ComputePlayerLightFactor();
        }

        seesPlayer = CanSee && CanSeePlayer();

        if (seesPlayer)
        {
            lastKnownPos = player.position;
            float dist = Vector3.Distance(transform.position, player.position);
            float effectiveView = GetEffectiveViewDistance();
            float closeness = 1f - Mathf.Clamp01(dist / Mathf.Max(1f, effectiveView));
            float crouchMod = IsPlayerCrouching() ? 0.72f : 1f;
            float lightMod = reactToLightLevel ? CurrentLightFactor : 1f;

            float buildRate = (1f / Mathf.Max(0.15f, spotTime)) * (1f + closeness * 2.2f) * crouchMod * lightMod;
            awareness += Time.deltaTime * buildRate;
        }
        else
        {
            awareness -= Time.deltaTime * awarenessDecay;
        }

        awareness = Mathf.Clamp01(awareness);

        if (seesPlayer && awareness >= 1f)
        {
            EnterChase(player.position, howlToPack: true);
        }
        else if (seesPlayer && awareness >= suspicionThreshold &&
                 (State == MonsterState.Idle || State == MonsterState.Patrol || State == MonsterState.Search))
        {
            followingScent = false;
            isUrgentInvestigate = false;
            SetState(MonsterState.Investigate);
        }
    }

    private void CheckCloseContact()
    {
        if (SplitPair)
        {
            if (CanSee && !seesPlayer) return;
            if (CanHear && (Time.time - lastHeardAt > 2f ||
                Vector3.Distance(lastKnownPos, player.position) > attackRange)) return;
        }
        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > Mathf.Max(attackRange, closeContactRadius)) return;
        // A thin wall can separate two characters within melee range.
        if (!seesPlayer && !HasLineOfSight(transform.position + Vector3.up * eyeHeight,
                player.position + Vector3.up * 0.8f, dist + eyeHeight)) return;

        if (dist <= attackRange)
        {
            FacePosition(player.position, 10f);
            TryAttack();
            return;
        }

        if (dist <= closeContactRadius)
        {
            lastKnownPos = player.position;
            if (CanSee)
            {
                awareness = 1f;
                EnterChase(player.position, howlToPack: true);
            }
            else if (State != MonsterState.Chase)
            {
                isUrgentInvestigate = true;
                SetState(MonsterState.Investigate);
            }
        }
    }

    // ---------- СОСТОЯНИЯ ----------
    private void UpdateIdle()
    {
        agent.speed = walkSpeed;

        if (CanSmell && TryPickUpScentTrail())
        {
            isUrgentInvestigate = false;
            SetState(MonsterState.Investigate);
            return;
        }

        if ((patrolPoints != null && patrolPoints.Length > 0) || roamRandomlyWithoutPatrolPoints)
        {
            patrolIndex = -1;
            patrolWaitTimer = 0f;
            hasRoamDestination = false;
            SetState(MonsterState.Patrol);
        }
    }

    private void UpdatePatrol()
    {
        agent.speed = walkSpeed;

        if (CanSmell && TryPickUpScentTrail())
        {
            isUrgentInvestigate = false;
            SetState(MonsterState.Investigate);
            return;
        }

        bool hasWaypoints = patrolPoints != null && patrolPoints.Length > 0;
        if (hasWaypoints)
        {
            if (patrolIndex < 0)
            {
                if (Time.time < nextPatrolCheck) return;
                patrolIndex = FindNearestPatrolIndex();
                if (patrolIndex < 0)
                {
                    // A closed door can leave every waypoint outside this room.
                    nextPatrolCheck = Time.time + 2f;
                    return;
                }
                SetDestinationSafe(patrolPoints[patrolIndex].position);
                return;
            }

            if (HasReachedDestination(0.45f) || IsStuck())
            {
                patrolWaitTimer += Time.deltaTime;
                if (patrolWaitTimer >= patrolWaitTime)
                {
                    patrolWaitTimer = 0f;
                    for (int offset = 1; offset <= patrolPoints.Length; offset++)
                    {
                        int next = (patrolIndex + offset) % patrolPoints.Length;
                        var point = patrolPoints[next];
                        if (point == null || !CanReach(point.position)) continue;
                        patrolIndex = next;
                        SetDestinationSafe(point.position);
                        return;
                    }
                    patrolIndex = -1;
                }
            }
        }
        else if (roamRandomlyWithoutPatrolPoints)
        {
            if (!hasRoamDestination)
            {
                if (TryPickRandomRoamPoint(out Vector3 roamPos))
                {
                    hasRoamDestination = true;
                    SetDestinationSafe(roamPos);
                }
                return;
            }

            if (HasReachedDestination(0.7f) || IsStuck())
            {
                patrolWaitTimer += Time.deltaTime;
                if (patrolWaitTimer >= patrolWaitTime)
                {
                    patrolWaitTimer = 0f;
                    hasRoamDestination = false;
                }
            }
        }
        else
        {
            SetState(MonsterState.Idle);
        }
    }

    private void UpdateInvestigate()
    {
        agent.speed = isUrgentInvestigate ? chaseSpeed * 0.85f : investigateSpeed;
        SetDestinationSafe(lastKnownPos);

        if (HasReachedDestination(0.65f) || IsStuck())
        {
            if (CanSmell && followingScent && TryAdvanceScentTrail())
            {
                SetDestinationSafe(lastKnownPos);
                return;
            }

            followingScent = false;
            isUrgentInvestigate = false;
            EnterSearch();
        }
    }

    private void UpdateChase()
    {
        agent.speed = chaseSpeed;

        if (seesPlayer)
        {
            // Predict slightly ahead so monster cuts corners cleanly
            Vector3 predicted = player.position + Vector3.ClampMagnitude(lastPlayerVelocity * 0.35f, cornerPredictionDistance);
            lastKnownPos = NavMesh.SamplePosition(predicted, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)
                ? hit.position
                : player.position;

            SetDestinationSafe(player.position);
        }
        else
        {
            SetDestinationSafe(lastKnownPos);

            if (HasReachedDestination(0.95f) || IsStuck())
            {
                if (CanSmell && TryPickUpScentTrail())
                {
                    isUrgentInvestigate = true;
                    SetState(MonsterState.Investigate);
                    return;
                }

                EnterSearch();
            }
        }
    }

    private void UpdateSearch()
    {
        searchTimer -= Time.deltaTime;
        searchSubPointTimer -= Time.deltaTime;
        agent.speed = walkSpeed;

        if (CanSmell && TryPickUpScentTrail())
        {
            isUrgentInvestigate = false;
            SetState(MonsterState.Investigate);
            return;
        }

        if (!agent.hasPath || HasReachedDestination(0.6f))
        {
            transform.Rotate(0f, 75f * Time.deltaTime, 0f);

            if (searchSubPointTimer <= 0f)
            {
                searchSubPointTimer = 2.4f;
                Vector3 probe = lastKnownPos + UnityEngine.Random.insideUnitSphere * 4.5f;
                probe.y = transform.position.y;
                if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
                {
                    SetDestinationSafe(hit.position);
                }
            }
        }

        if (searchTimer <= 0f)
        {
            SetState(MonsterState.Idle);
        }
    }

    private void EnterChase(Vector3 targetPos, bool howlToPack)
    {
        bool wasChasing = State == MonsterState.Chase;
        lastKnownPos = targetPos;
        followingScent = false;
        isUrgentInvestigate = false;
        SetState(MonsterState.Chase);

        if (!wasChasing)
        {
            onPlayerSpotted?.Invoke();
            monsterAudio?.PlayRage();

            if (phase == MonsterPhase.Pack && !SplitPair && howlToPack && Time.time >= nextPackHowlTime)
            {
                nextPackHowlTime = Time.time + 6f;
                NoiseSystem.Emit(targetPos, packHowlRadius, NoiseType.MonsterHowl, gameObject);
            }
        }
    }

    private void EnterSearch()
    {
        SetState(MonsterState.Search);
        searchTimer = searchTime;
        searchSubPointTimer = 1.6f;
        if (IsAgentReady())
        {
            agent.ResetPath();
        }
    }

    private void SetState(MonsterState newState)
    {
        if (State == newState)
        {
            return;
        }

        State = newState;
        stuckTimer = 0f;
        lastProgressPos = transform.position;
        onStateChanged?.Invoke(State);
    }

    private void TriggerRage(float pauseSeconds)
    {
        SetTrigger(RageHash);
        monsterAudio?.PlayRage();
        roarPauseUntil = Mathf.Max(roarPauseUntil, Time.time + pauseSeconds);
    }

    private void TryAttack()
    {
        if (Time.time < nextAttackTime)
        {
            return;
        }

        nextAttackTime = Time.time + attackCooldown;
        SetTrigger(AttackHash);
        monsterAudio?.PlayAttack();
        onAttackPlayer?.Invoke();

        if (attackHandler != null)
        {
            attackHandler.HandleAttack(this, player);
        }
        else
        {
            Debug.Log("[MonsterBrain] Монстр атакует игрока!", this);
        }
    }

    // ---------- ЧУВСТВА ----------
    private void OnNoiseHeardDetailed(NoiseEvent noise)
    {
        if (!CanHear || State == MonsterState.Retreat)
        {
            return;
        }

        if (noise.Source == gameObject)
        {
            return;
        }

        // Pack howl only coordinates pack members
        if (noise.Type == NoiseType.MonsterHowl)
        {
            if (phase == MonsterPhase.Pack && !SplitPair && State != MonsterState.Chase)
            {
                float howlDist = Vector3.Distance(transform.position, noise.Position);
                if (howlDist <= noise.Radius)
                {
                    lastKnownPos = noise.Position;
                    followingScent = false;
                    isUrgentInvestigate = true;
                    SetState(MonsterState.Investigate);
                }
            }
            return;
        }

        if (State == MonsterState.Chase && seesPlayer)
        {
            return;
        }

        float dist = Vector3.Distance(transform.position, noise.Position);
        if (dist > noise.Radius * hearingMultiplier || !CanReach(noise.Position))
        {
            return;
        }

        lastKnownPos = noise.Position;
        lastHeardAt = Time.time;
        followingScent = false;

        // If player is sprinting/loud nearby, rush straight toward the noise!
        bool loudUrgent = dist <= urgentNoiseDistance &&
                          (noise.Type == NoiseType.Sprint || noise.Type == NoiseType.Landing || noise.Type == NoiseType.Door);

        if (State == MonsterState.Chase)
        {
            // Keep chasing last heard position even if LOS was briefly broken
            return;
        }

        isUrgentInvestigate = loudUrgent;
        SetState(MonsterState.Investigate);
    }

    private bool CanSeePlayer()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        float playerHeight = playerController != null ? playerController.height : 1.7f;
        Vector3 chestTarget = player.position + Vector3.up * (playerHeight * 0.55f);
        Vector3 headTarget = player.position + Vector3.up * Mathf.Max(0.35f, playerHeight - 0.15f);

        float effectiveDist = GetEffectiveViewDistance();
        Vector3 dirToChest = chestTarget - eye;
        float dist = dirToChest.magnitude;

        if (dist > effectiveDist)
        {
            return false;
        }

        float angle = Vector3.Angle(transform.forward, dirToChest);
        bool withinCone = angle <= viewAngle * 0.5f;
        bool withinPeripheral = dist <= peripheralDistance && angle <= 135f;

        if (!withinCone && !withinPeripheral)
        {
            return false;
        }

        return HasLineOfSight(eye, headTarget, effectiveDist) || HasLineOfSight(eye, chestTarget, effectiveDist);
    }

    private bool HasLineOfSight(Vector3 origin, Vector3 targetPoint, float maxDistance)
    {
        Vector3 dir = targetPoint - origin;
        float dist = dir.magnitude;
        if (dist <= 0.05f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, Mathf.Min(dist + 0.25f, maxDistance), obstacleMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }

            return hitTransform == player || hitTransform.IsChildOf(player);
        }

        return false;
    }

    private float GetEffectiveViewDistance()
    {
        float dist = viewDistance;
        if (IsPlayerCrouching())
        {
            dist *= crouchVisibilityMultiplier;
        }

        if (reactToLightLevel)
        {
            dist *= Mathf.Lerp(0.75f, 1.3f, Mathf.InverseLerp(0.65f, 1.65f, CurrentLightFactor));
        }

        return dist;
    }

    private bool IsPlayerCrouching()
    {
        if (playerNoise != null)
        {
            return playerNoise.IsCrouching;
        }

        return playerController != null && playerController.height < 1.35f;
    }

    private float ComputePlayerLightFactor()
    {
        if (player == null)
        {
            return 1f;
        }

        if (Time.time >= nextLightCacheTime)
        {
            nextLightCacheTime = Time.time + 3f;
            cachedSceneLights = FindObjectsByType<Light>();
        }

        Vector3 samplePos = player.position + Vector3.up * 1.0f;
        float lightSum = RenderSettings.ambientIntensity * 0.35f;

        for (int i = 0; i < cachedSceneLights.Length; i++)
        {
            Light l = cachedSceneLights[i];
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= 0.01f)
            {
                continue;
            }

            if (l.type == LightType.Directional)
            {
                lightSum += l.intensity * 0.3f;
                continue;
            }

            float range = Mathf.Min(l.range, lightCheckRadius);
            Vector3 toPlayer = samplePos - l.transform.position;
            float dist = toPlayer.magnitude;
            if (dist > range)
            {
                continue;
            }

            if (l.type == LightType.Spot)
            {
                float spotAngle = Vector3.Angle(l.transform.forward, toPlayer);
                if (spotAngle > l.spotAngle * 0.55f)
                {
                    continue;
                }
            }

            float atten = 1f - (dist / Mathf.Max(0.1f, range));
            lightSum += atten * atten * Mathf.Clamp(l.intensity, 0f, 4f) * 0.45f;
        }

        return Mathf.Clamp(0.65f + lightSum * 0.55f, 0.65f, 1.65f);
    }

    // ---------- ОБОНЯНИЕ (СВЕЖИЙ СЛЕД + АНТИ-КЕМПИНГ) ----------
    private bool TryPickUpScentTrail()
    {
        if (Time.time < nextScentCheck) return false;
        nextScentCheck = Time.time + .35f;
        var nodes = ScentTrail.ActiveNodes;
        if (nodes.Count == 0)
        {
            return false;
        }

        int bestIdx = -1;
        float bestTimestamp = lastScentTimestamp;

        for (int i = nodes.Count - 1; i >= 0; i--)
        {
            ScentNode node = nodes[i];
            if (node.Timestamp <= lastScentTimestamp)
            {
                continue;
            }

            float effectiveSmell = smellRadius * node.Intensity;
            float dist = Vector3.Distance(transform.position, node.Position);
            if (dist <= effectiveSmell && node.Timestamp > bestTimestamp && CanReach(node.Position))
            {
                bestTimestamp = node.Timestamp;
                bestIdx = i;
                break; // newest reachable node first
            }
        }

        if (bestIdx < 0)
        {
            return false;
        }

        followingScent = true;
        lastScentTimestamp = nodes[bestIdx].Timestamp;
        lastKnownPos = nodes[bestIdx].Position;
        return true;
    }

    private bool TryAdvanceScentTrail()
    {
        var nodes = ScentTrail.ActiveNodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Timestamp > lastScentTimestamp + 0.05f)
            {
                float dist = Vector3.Distance(transform.position, nodes[i].Position);
                if (dist <= smellRadius * 1.4f * nodes[i].Intensity && CanReach(nodes[i].Position))
                {
                    lastScentTimestamp = nodes[i].Timestamp;
                    lastKnownPos = nodes[i].Position;
                    return true;
                }
            }
        }

        return false;
    }

    private void OnDoorClosing(DoorOpen door)
    {
        if (phase == MonsterPhase.Incapacitated || player == null || !IsAgentReady()) return;
        Bounds doorway = door.ClosedBounds;
        Vector3 from = transform.position + Vector3.up;
        Vector3 to = player.position + Vector3.up * .8f;
        if (doorway.SqrDistance(from) > 8f * 8f) return;

        // Only break pursuit if the closing leaf actually separates us.
        if (doorway.IntersectRay(new Ray(from, to - from), out float distance) &&
            distance < Vector3.Distance(from, to))
        {
            LeaveDoor(doorway.center, door);
        }
    }

    private void LeaveDoor(Vector3 blockedPosition, DoorOpen door)
    {
        blockedDoor = door;
        blockedPoint = blockedPosition;
        retreatStart = Time.time;
        retreatMoving = false;
        awareness = 0f;
        seesPlayer = false;
        followingScent = false;
        lastScentTimestamp = Time.time;
        isUrgentInvestigate = false;
        agent.ResetPath();
        SetState(MonsterState.Retreat);
    }

    private void UpdateRetreat()
    {
        float elapsed = Time.time - retreatStart;
        if ((blockedDoor != null && blockedDoor.IsOpen) || elapsed > 6f)
        {
            FinishRetreat();
            return;
        }

        // Let the door swing shut and the navigation mesh update before choosing a route.
        if (elapsed < .85f) return;
        if (!retreatMoving)
        {
            agent.speed = walkSpeed;
            var path = new NavMeshPath();
            float best = 0f;
            Vector3 destination = transform.position;
            Vector3 away = Vector3.ProjectOnPlane(transform.position - blockedPoint, Vector3.up).normalized;
            for (int i = 0; i < 16; i++)
            {
                float angle = i * 22.5f * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                if (Vector3.Dot(direction, away) < -.1f) continue;
                var candidate = transform.position + direction * 7f;
                if (!NavMesh.SamplePosition(candidate, out var hit, 3f, agent.areaMask) ||
                    !agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                    continue;

                float score = Vector3.Distance(hit.position, blockedPoint) + Vector3.Dot(direction, away);
                if (score <= best) continue;
                destination = hit.position;
                best = score;
            }
            if (best == 0f && !TryPickRandomRoamPoint(out destination))
            {
                FinishRetreat();
                return;
            }
            agent.SetDestination(destination);
            retreatMoving = true;
        }
        else if (HasReachedDestination(.5f) || IsStuck())
        {
            FinishRetreat();
        }
    }

    private void FinishRetreat()
    {
        blockedDoor = null;
        lastScentTimestamp = Time.time;
        SetState(MonsterState.Idle);
    }

    private bool CanReach(Vector3 target)
    {
        if (!IsAgentReady() || !NavMesh.SamplePosition(target, out var hit, 1.5f, agent.areaMask)) return false;
        reachabilityPath ??= new NavMeshPath();
        return agent.CalculatePath(hit.position, reachabilityPath) &&
               reachabilityPath.status == NavMeshPathStatus.PathComplete;
    }

    // ---------- НАВИГАЦИЯ ----------
    private void SetDestinationSafe(Vector3 target)
    {
        if (!IsAgentReady())
        {
            return;
        }

        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
        }
        else
        {
            agent.SetDestination(target);
        }
    }

    private bool HasReachedDestination(float tolerance)
    {
        if (!IsAgentReady() || agent.pathPending)
        {
            return false;
        }

        return agent.remainingDistance <= agent.stoppingDistance + tolerance;
    }

    private bool IsStuck()
    {
        if (!IsAgentReady() || agent.pathPending)
        {
            return false;
        }

        if (Vector3.Distance(transform.position, lastProgressPos) > 0.35f)
        {
            lastProgressPos = transform.position;
            stuckTimer = 0f;
            return false;
        }

        stuckTimer += Time.deltaTime;
        if (stuckTimer >= stuckTimeout)
        {
            stuckTimer = 0f;
            return true;
        }

        return false;
    }

    private int FindNearestPatrolIndex()
    {
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null)
            {
                continue;
            }

            float d = Vector3.Distance(transform.position, patrolPoints[i].position);
            if (d < bestDist && CanReach(patrolPoints[i].position))
            {
                bestDist = d;
                best = i;
            }
        }

        return best;
    }

    private bool TryPickRandomRoamPoint(out Vector3 result)
    {
        for (int attempt = 0; attempt < 15; attempt++)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(roamMinDistance, roamMaxDistance);
            Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                NavMeshPath path = new NavMeshPath();
                if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        result = transform.position;
        return false;
    }

    private void FacePosition(Vector3 worldPos, float turnSpeed)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion targetRot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
    }

    // ---------- АНИМАТОР ----------
    private void SetBool(int hash, bool v)   { if (animator != null) animator.SetBool(hash, v); }
    private void SetFloat(int hash, float v) { if (animator != null) animator.SetFloat(hash, v, 0.1f, Time.deltaTime); }
    private void SetTrigger(int hash)        { if (animator != null) animator.SetTrigger(hash); }

    [ContextMenu("Next Phase")]
    public void NextPhase()
    {
        if (phase < MonsterPhase.Pack)
        {
            SetPhase(phase + 1);
        }
    }

    // ---------- GIZMOS ДЛЯ ОТЛАДКИ В SCENE VIEW ----------
    private void OnDrawGizmosSelected()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;

        // Vision cone
        if (CanSee)
        {
            Gizmos.color = seesPlayer ? Color.red : new Color(1f, 0.9f, 0.2f, 0.6f);
            Vector3 leftDir = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * transform.forward;
            Vector3 rightDir = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * transform.forward;
            Gizmos.DrawRay(eye, leftDir * viewDistance);
            Gizmos.DrawRay(eye, rightDir * viewDistance);
            Gizmos.DrawRay(eye, transform.forward * viewDistance);
        }

        // Smell radius
        if (CanSmell)
        {
            Gizmos.color = new Color(0.8f, 0.2f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, smellRadius);
        }

        // Attack range
        Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // Last known player position
        if (Application.isPlaying && lastKnownPos != Vector3.zero)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(lastKnownPos + Vector3.up * 0.3f, 0.25f);
        }
    }
}
