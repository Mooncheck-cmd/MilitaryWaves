using UnityEngine;

[DisallowMultipleComponent]
public sealed class M48A3PursuitAI : MonoBehaviour, IAttackTargetDamageReceiver
{
    private const string HullMeshName = "M48A3_m-48_hull_0";
    private const float AttackRangeTolerance = 0.25f;
    private static readonly Vector3 HullLocalForward = Vector3.forward;

    private enum TargetSelectionMode
    {
        [InspectorName("Ближайшая")]
        Nearest,
        [InspectorName("Дальняя")]
        Farthest,
        [InspectorName("Назначенная цель")]
        Assigned
    }

    [Header("Характеристики")]
    [SerializeField, Min(1f), InspectorName("Здоровье")]
    private float maximumHealth = 250f;
    [SerializeField, Min(0f), InspectorName("Урон")]
    private float damage = 35f;
    [SerializeField, Min(0.01f), InspectorName("Интервал атаки (сек)")]
    private float attackIntervalSeconds = 2f;
    [SerializeField, Min(0f), InspectorName("Дальность атаки")]
    private float attackRange = 12f;
    [SerializeField, Min(0f), InspectorName("Скорость движения")]
    private float movementSpeed = 5f;
    [SerializeField, InspectorName("Выбор цели")]
    private TargetSelectionMode targetSelectionMode;
    [SerializeField, InspectorName("Назначенная цель")]
    private AttackTarget assignedTarget;
    [SerializeField, InspectorName("Фракция")]
    private CombatFaction combatFaction = CombatFaction.Neutral;
    [SerializeField, InspectorName("Целевая фракция")]
    private CombatFaction targetFactionFilter = CombatFaction.Any;

    [Header("Наведение")]
    [SerializeField, InspectorName("Поворачиваемая башня")]
    private Transform turret;
    [SerializeField, InspectorName("База корпуса для поворота")]
    private Transform hullMesh;
    [SerializeField, InspectorName("Направление ствола (локально)")]
    private Vector3 localAimDirection = Vector3.forward;
    [SerializeField, Min(0f), InspectorName("Скорость поворота корпуса")]
    private float hullRotationSpeed = 120f;
    [SerializeField, Min(0f), InspectorName("Скорость поворота башни")]
    private float turretRotationSpeed = 120f;
    [SerializeField, InspectorName("Смещение точки прицеливания по Y")]
    private float aimPointYOffset;
    [SerializeField, InspectorName("Требовать наведение перед выстрелом")]
    private bool requireAimForAttack = true;

    [Header("Звук")]
    [SerializeField, InspectorName("Звук выстрела")]
    private AudioClip cannonShotClip;
    [SerializeField, Range(0f, 1f), InspectorName("Громкость выстрела")]
    private float cannonShotVolume = 1f;
    [SerializeField, Range(0f, 1f), InspectorName("Пространственный звук")]
    private float cannonShotSpatialBlend = 1f;

    [Header("Уничтожение")]
    [SerializeField, InspectorName("Объект при гибели")]
    private GameObject objectToDestroyOnDeath;

    private float currentHealth;
    private float nextAttackTime;
    private float nextTargetScanTime;
    private AttackTarget currentTarget;
    private AudioSource firingAudioSource;
    private bool loggedMissingHullMesh;

    public float MaximumHealth => maximumHealth;
    public float CurrentHealth => currentHealth;
    public bool IsAlive => currentHealth > 0f;

    private void Awake()
    {
        ResolveHullMesh();
        MountTurretToHull();
        currentHealth = Mathf.Max(1f, maximumHealth);
        EnsureAttackTarget();

        firingAudioSource = GetComponent<AudioSource>();
        if (firingAudioSource == null)
        {
            firingAudioSource = gameObject.AddComponent<AudioSource>();
        }

        firingAudioSource.playOnAwake = false;
        firingAudioSource.spatialBlend = cannonShotSpatialBlend;

        if (cannonShotClip == null)
        {
            cannonShotClip = Resources.Load<AudioClip>($"Audio/{name}CannonShot");
        }

        if (cannonShotClip == null)
        {
            cannonShotClip = Resources.Load<AudioClip>($"Audio/{name}45mmShot");
        }

        if (cannonShotClip == null)
        {
            cannonShotClip = Resources.Load<AudioClip>("Audio/TankCannonShot");
        }

        if (cannonShotClip == null)
        {
            Debug.LogWarning($"No cannon shot audio is assigned to {name}.", this);
        }
    }

    private void Start()
    {
        nextAttackTime = Time.time;
        if (targetSelectionMode == TargetSelectionMode.Assigned && assignedTarget == null)
        {
            Debug.LogWarning($"No assigned attack target is set on {name}.", this);
        }
    }

    private void Update()
    {
        if (hullMesh == null)
        {
            ResolveHullMesh();
        }
        MountTurretToHull();

        if (!IsAlive)
        {
            return;
        }

        if (currentTarget == null || !currentTarget.IsAlive)
        {
            currentTarget = null;
            if (Time.time >= nextTargetScanTime)
            {
                currentTarget = SelectTarget();
                nextTargetScanTime = Time.time + 0.25f;
            }
        }

        if (currentTarget == null)
        {
            return;
        }

        var targetPosition = currentTarget.transform.position;
        var toTarget = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        var distanceToTarget = toTarget.magnitude;

        if (distanceToTarget > attackRange + AttackRangeTolerance)
        {
            RotateHullToward(toTarget);
            MoveToward(toTarget, distanceToTarget);
            RotateTurretToward(targetPosition);
            return;
        }

        RotateHullToward(toTarget);
        RotateTurretToward(targetPosition);

        if ((requireAimForAttack && !IsAimedAt(targetPosition)) ||
            Time.time < nextAttackTime)
        {
            return;
        }

        if (cannonShotClip != null)
        {
            firingAudioSource.PlayOneShot(cannonShotClip, cannonShotVolume);
        }

        currentTarget.TakeDamage(damage);
        nextAttackTime = Time.time + Mathf.Max(0.01f, attackIntervalSeconds);
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        if (currentHealth == 0f)
        {
            Destroy(objectToDestroyOnDeath != null ? objectToDestroyOnDeath : gameObject);
        }

    }

    private AttackTarget SelectTarget()
    {
        if (targetSelectionMode == TargetSelectionMode.Assigned)
        {
            return IsValidTarget(assignedTarget) ? assignedTarget : null;
        }

        var targets = FindObjectsByType<AttackTarget>();
        AttackTarget selectedTarget = null;
        var selectedDistanceSquared = targetSelectionMode == TargetSelectionMode.Farthest
            ? float.MinValue
            : float.MaxValue;

        foreach (var target in targets)
        {
            if (!IsValidTarget(target))
            {
                continue;
            }

            var offset = Vector3.ProjectOnPlane(
                target.transform.position - transform.position,
                Vector3.up);
            var distanceSquared = offset.sqrMagnitude;
            var isBetterTarget = targetSelectionMode == TargetSelectionMode.Farthest
                ? distanceSquared > selectedDistanceSquared
                : distanceSquared < selectedDistanceSquared;
            if (isBetterTarget)
            {
                selectedTarget = target;
                selectedDistanceSquared = distanceSquared;
            }
        }

        return selectedTarget;
    }

    private bool IsValidTarget(AttackTarget target)
    {
        if (target == null || !target.IsAlive)
        {
            return false;
        }

        if ((targetFactionFilter != CombatFaction.Any && target.Faction != targetFactionFilter) ||
            (combatFaction != CombatFaction.Neutral && target.Faction == combatFaction))
        {
            return false;
        }

        return target.transform != transform &&
            !target.transform.IsChildOf(transform) &&
            !transform.IsChildOf(target.transform);
    }

    private void EnsureAttackTarget()
    {
        if (combatFaction == CombatFaction.Neutral)
        {
            return;
        }

        var attackTarget = GetComponent<AttackTarget>();
        if (attackTarget == null)
        {
            attackTarget = gameObject.AddComponent<AttackTarget>();
        }

        attackTarget.SetFaction(combatFaction);
    }

    private void RotateHullToward(Vector3 direction)
    {
        if (hullMesh == null)
        {
            return;
        }

        var forward = Vector3.ProjectOnPlane(
            hullMesh.TransformDirection(HullLocalForward),
            Vector3.up);
        if (direction.sqrMagnitude < 0.0001f || forward.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var yaw = Vector3.SignedAngle(forward, direction, Vector3.up);
        var targetRotation = Quaternion.AngleAxis(yaw, Vector3.up) * hullMesh.rotation;
        hullMesh.rotation = Quaternion.RotateTowards(
            hullMesh.rotation,
            targetRotation,
            hullRotationSpeed * Time.deltaTime);
    }

    private void MoveToward(Vector3 direction, float distance)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var remainingDistance = distance - attackRange;
        var movementDistance = Mathf.Min(movementSpeed * Time.deltaTime, remainingDistance);
        if (movementDistance > 0f)
        {
            transform.position += direction.normalized * movementDistance;
        }
    }

    private void ResolveHullMesh()
    {
        if (hullMesh != null)
        {
            return;
        }

        hullMesh = transform.Find(HullMeshName);
        if (hullMesh == null)
        {
            if (!loggedMissingHullMesh)
            {
                loggedMissingHullMesh = true;
                Debug.LogError($"Could not find child '{HullMeshName}' on {name}.", this);
            }
        }
        else
        {
            loggedMissingHullMesh = false;
        }
    }

    private void MountTurretToHull()
    {
        if (turret != null && hullMesh != null && turret.parent != hullMesh)
        {
            turret.SetParent(hullMesh, true);
        }
    }

    private void RotateTurretToward(Vector3 targetPosition)
    {
        if (turret == null)
        {
            return;
        }

        var aimPoint = targetPosition;
        aimPoint.y += aimPointYOffset;
        var targetDirection = Vector3.ProjectOnPlane(aimPoint - turret.position, Vector3.up);
        var currentAimDirection = Vector3.ProjectOnPlane(
            turret.TransformDirection(localAimDirection),
            Vector3.up);
        if (targetDirection.sqrMagnitude < 0.0001f || currentAimDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var yaw = Vector3.SignedAngle(currentAimDirection, targetDirection, Vector3.up);
        var targetRotation = Quaternion.AngleAxis(yaw, Vector3.up) * turret.rotation;
        turret.rotation = Quaternion.RotateTowards(
            turret.rotation,
            targetRotation,
            turretRotationSpeed * Time.deltaTime);
    }

    private bool IsAimedAt(Vector3 targetPosition)
    {
        if (turret == null)
        {
            return false;
        }

        var aimPoint = targetPosition;
        aimPoint.y += aimPointYOffset;
        var targetDirection = Vector3.ProjectOnPlane(aimPoint - turret.position, Vector3.up);
        var currentAimDirection = Vector3.ProjectOnPlane(
            turret.TransformDirection(localAimDirection),
            Vector3.up);
        return targetDirection.sqrMagnitude >= 0.0001f &&
            currentAimDirection.sqrMagnitude >= 0.0001f &&
            Vector3.Angle(currentAimDirection, targetDirection) <= 10f;
    }
}
