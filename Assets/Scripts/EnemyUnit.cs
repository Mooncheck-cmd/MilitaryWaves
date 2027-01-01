using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum EnemyClass
{
    [InspectorName("Мотопехота")]
    MotorizedInfantry,
    [InspectorName("Средний танк")]
    MediumTank,
    [InspectorName("Артиллерия")]
    Artillery
}

[DisallowMultipleComponent]
public sealed class EnemyUnit : MonoBehaviour, IAttackTargetDamageReceiver
{
    private const float SplashDamageMultiplier = 0.35f;
    private const int MachineGunSampleRate = 22050;
    private const int MachineGunShotCount = 3;
    private const float MachineGunShotSpacing = 0.075f;
    private const float MachineGunShotDuration = 0.065f;
    private const int CannonSampleRate = 22050;
    private const float CannonShotDuration = 1.1f;

    [Header("Класс и параметры")]
    [SerializeField, InspectorName("Класс"), Tooltip("Мотопехота атакует ближайшую цель; танк выбирает случайную и не меняет её до уничтожения; артиллерия чередует ближайшую и самую дальнюю цель.")]
    private EnemyClass enemyClass;
    [SerializeField, Min(1f), InspectorName("Здоровье")]
    private float maximumHealth = 100f;
    [SerializeField, Min(0.01f), InspectorName("Интервал атаки (сек)"), Tooltip("Пауза между выстрелами.")]
    private float attackIntervalSeconds = 1f;
    [SerializeField, Min(0f), InspectorName("Урон")]
    private float damage = 10f;
    [SerializeField, Min(0f), InspectorName("Дальность атаки")]
    private float attackRange = 30f;
    [SerializeField, Min(0f), InspectorName("Радиус урона танка"), Tooltip("Цель получает полный урон, остальные в радиусе — 35%.")]
    private float tankSplashRadius = 3f;
    [SerializeField, Min(0f), InspectorName("Радиус урона артиллерии"), Tooltip("Цель получает полный урон, остальные в радиусе — 35%.")]
    private float artillerySplashRadius = 15f;

    [Header("Движение к точке")]
    [SerializeField, InspectorName("Точки назначения"), Tooltip("При запуске выбирается случайная точка с наименьшим числом уже направленных к ней врагов.")]
    private Transform[] movementDestinations = new Transform[0];
    [SerializeField, InspectorName("Смещение поворота корпуса по Z"), Tooltip("Смещение мировой координаты Z только для наведения корпуса; точка назначения и направление движения не меняются.")]
    private float movementRotationZOffset;
    [SerializeField, Min(0f), InspectorName("Скорость движения")]
    private float movementSpeed = 5f;
    [SerializeField, Min(0f), InspectorName("Остановка у точки")]
    private float movementStoppingDistance = 1f;
    [SerializeField, InspectorName("Преследовать цель по всей карте"), Tooltip("Если включено, выбирает ближайшую живую AttackTarget подходящей фракции по всей сцене, преследует её до дальности атаки и стреляет после наведения.")]
    private bool pursueTargetAcrossMap;
    [SerializeField, InspectorName("Направление корпуса (локально)"), Tooltip("Локальная ось корпуса, направленная к передней части конкретной модели.")]
    private Vector3 movementLocalForward = Vector3.right;
    [SerializeField, InspectorName("Фракция")]
    private CombatFaction combatFaction = CombatFaction.Neutral;
    [SerializeField, InspectorName("Целевая фракция")]
    private CombatFaction targetFactionFilter = CombatFaction.Any;

    [Header("Звук мотопехоты")]
    [SerializeField, InspectorName("Звук очереди")]
    private AudioClip machineGunBurstClip;
    [SerializeField, Range(0f, 1f), InspectorName("Громкость")]
    private float machineGunVolume = 0.8f;
    [SerializeField, InspectorName("Воспроизводить отдельными очередями")]
    private bool machineGunUseDiscreteBursts;

    [Header("Звук среднего танка")]
    [SerializeField, InspectorName("Звук выстрела пушки")]
    private AudioClip tankCannonShotClip;
    [SerializeField, Range(0f, 1f), InspectorName("Громкость выстрела")]
    private float tankCannonShotVolume = 1f;

    [Header("Поворот к цели")]
    [SerializeField, InspectorName("Поворачиваемая часть")]
    private Transform rotatingPart;
    [SerializeField, InspectorName("Имя поворачиваемой части в дочерних объектах")]
    private string rotatingPartName;
    [SerializeField, InspectorName("Направление ствола (локально)"), Tooltip("Локальная ось поворачиваемой части, направленная вдоль ствола конкретной модели.")]
    private Vector3 localAimDirection = Vector3.right;
    [SerializeField, FormerlySerializedAs("aimPointZOffset"), InspectorName("Смещение точки прицеливания по Y"), Tooltip("Смещение по мировой оси Y, добавляемое к выбранной точке прицеливания.")]
    private float aimPointYOffset;
    [SerializeField, Min(0f), InspectorName("Скорость поворота")]
    private float rotationSpeedDegreesPerSecond = 120f;

    [Header("Уничтожение")]
    [SerializeField, InspectorName("Объект при гибели")]
    private GameObject objectToDestroyOnDeath;

    private float currentHealth;
    private float nextAttackTime;
    private float nextTargetScanTime;
    private AttackTarget currentTarget;
    private bool artilleryChoosesFarthestNext;
    private AudioSource firingAudioSource;
    private bool ownsGeneratedMachineGunClip;
    private bool ownsGeneratedTankCannonShotClip;
    private bool loggedFirstPursuitHit;
    private Transform selectedMovementDestination;
    private bool warnedAboutNoMovementDestinations;

    public EnemyClass Class => enemyClass;
    public float MaximumHealth => maximumHealth;
    public float CurrentHealth => currentHealth;
    public bool IsAlive => currentHealth > 0f;

    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maximumHealth);
        EnsureAttackTarget();
        if (rotatingPart == null && !string.IsNullOrWhiteSpace(rotatingPartName))
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == rotatingPartName)
                {
                    rotatingPart = child;
                    break;
                }
            }

            if (rotatingPart == null)
            {
                Debug.LogError($"Could not find rotating part '{rotatingPartName}' on {name}.", this);
            }
        }

        if (enemyClass == EnemyClass.MotorizedInfantry || enemyClass == EnemyClass.MediumTank)
        {
            firingAudioSource = GetComponent<AudioSource>();
            if (firingAudioSource == null)
            {
                firingAudioSource = gameObject.AddComponent<AudioSource>();
            }

            firingAudioSource.playOnAwake = false;
            firingAudioSource.spatialBlend = 1f;
            if (enemyClass == EnemyClass.MotorizedInfantry)
            {
                firingAudioSource.spatialBlend = 0f;
                firingAudioSource.minDistance = 12f;
                firingAudioSource.maxDistance = 150f;
                firingAudioSource.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        if (enemyClass == EnemyClass.MotorizedInfantry && machineGunBurstClip == null)
        {
            machineGunBurstClip = Resources.Load<AudioClip>("Audio/MotoPexMachineGun");
            if (machineGunBurstClip == null)
            {
                machineGunBurstClip = CreateMachineGunBurst();
                ownsGeneratedMachineGunClip = true;
            }
        }

        if (enemyClass == EnemyClass.MediumTank && tankCannonShotClip == null)
        {
            tankCannonShotClip = Resources.Load<AudioClip>("Audio/TankCannonShot");
            if (tankCannonShotClip == null)
            {
                tankCannonShotClip = CreateCannonShot();
                ownsGeneratedTankCannonShotClip = true;
            }
        }
    }

    private void OnDestroy()
    {
        if (ownsGeneratedMachineGunClip && machineGunBurstClip != null)
        {
            Destroy(machineGunBurstClip);
        }

        if (ownsGeneratedTankCannonShotClip && tankCannonShotClip != null)
        {
            Destroy(tankCannonShotClip);
        }
    }

    private void Start()
    {
        nextAttackTime = Time.time + Mathf.Max(0.01f, attackIntervalSeconds);
        if (!pursueTargetAcrossMap)
        {
            SelectMovementDestination();
        }
    }

    private void Update()
    {
        if (currentTarget != null && !currentTarget.IsAlive)
        {
            currentTarget = null;
            nextTargetScanTime = Time.time;
        }

        if (currentTarget == null && Time.time >= nextTargetScanTime)
        {
            currentTarget = pursueTargetAcrossMap
                ? SelectNearestTargetAcrossMap()
                : SelectTarget();
            nextTargetScanTime = Time.time + 0.25f;
        }

        if (!pursueTargetAcrossMap)
        {
            if (selectedMovementDestination == null)
            {
                if (HasAnyMovementDestination())
                {
                    SelectMovementDestination();
                }
            }
            else if (!HasMovementDestination(selectedMovementDestination))
            {
                SelectMovementDestination();
            }

            if (selectedMovementDestination != null)
            {
                MoveTowardDestination();
            }
        }
        else if (currentTarget != null)
        {
            var targetDistance = Vector3.ProjectOnPlane(
                currentTarget.transform.position - transform.position,
                Vector3.up).magnitude;
            if (targetDistance > attackRange)
            {
                StopMachineGunAudio();
                MoveTowardPosition(currentTarget.transform.position, attackRange, 0f);
            }
            else
            {
                RotateMovementHullToward(currentTarget.transform.position);
            }
        }

        if (currentTarget == null)
        {
            StopMachineGunAudio();
            return;
        }

        RotateToward(currentTarget.transform.position);

        if (!IsWithinAttackRange(currentTarget))
        {
            return;
        }

        if (pursueTargetAcrossMap &&
            enemyClass != EnemyClass.MotorizedInfantry &&
            !IsAimedAt(currentTarget.transform.position))
        {
            return;
        }

        if (Time.time < nextAttackTime)
        {
            return;
        }

        FireAt(currentTarget);
        nextAttackTime = Time.time + Mathf.Max(0.01f, attackIntervalSeconds);

        if (enemyClass == EnemyClass.Artillery)
        {
            artilleryChoosesFarthestNext = !artilleryChoosesFarthestNext;
        }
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
        var candidates = FindTargetsInRange();
        if (candidates.Count == 0)
        {
            return null;
        }

        switch (enemyClass)
        {
            case EnemyClass.MotorizedInfantry:
                return FindNearestOrFarthest(candidates, false);
            case EnemyClass.MediumTank:
                return candidates[Random.Range(0, candidates.Count)];
            case EnemyClass.Artillery:
                return FindNearestOrFarthest(candidates, artilleryChoosesFarthestNext);
            default:
                return null;
        }
    }

    private AttackTarget SelectNearestTargetAcrossMap()
    {
        var allTargets = FindObjectsByType<AttackTarget>();
        AttackTarget nearestTarget = null;
        var nearestDistanceSquared = float.MaxValue;

        foreach (var target in allTargets)
        {
            if (!IsValidTarget(target))
            {
                continue;
            }

            var distanceSquared = (target.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestTarget = target;
                nearestDistanceSquared = distanceSquared;
            }
        }

        return nearestTarget;
    }

    private List<AttackTarget> FindTargetsInRange()
    {
        var targets = new List<AttackTarget>();
        var allTargets = FindObjectsByType<AttackTarget>();
        var attackRangeSquared = attackRange * attackRange;

        foreach (var target in allTargets)
        {
            if (!IsValidTarget(target))
            {
                continue;
            }

            var distanceSquared = (target.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared <= attackRangeSquared)
            {
                targets.Add(target);
            }
        }

        return targets;
    }

    private AttackTarget FindNearestOrFarthest(List<AttackTarget> candidates, bool farthest)
    {
        AttackTarget selected = null;
        var selectedDistance = farthest ? float.MinValue : float.MaxValue;

        foreach (var candidate in candidates)
        {
            var distance = (candidate.transform.position - transform.position).sqrMagnitude;
            if ((farthest && distance > selectedDistance) || (!farthest && distance < selectedDistance))
            {
                selected = candidate;
                selectedDistance = distance;
            }
        }

        return selected;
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

        var targetTransform = target.transform;
        return targetTransform != transform &&
            !targetTransform.IsChildOf(transform) &&
            !transform.IsChildOf(targetTransform);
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

    private bool IsWithinAttackRange(AttackTarget target)
    {
        var attackRangeSquared = attackRange * attackRange;
        var targetOffset = target.transform.position - transform.position;
        var distanceSquared = pursueTargetAcrossMap
            ? Vector3.ProjectOnPlane(targetOffset, Vector3.up).sqrMagnitude
            : targetOffset.sqrMagnitude;
        return distanceSquared <= attackRangeSquared;
    }

    private void SelectMovementDestination()
    {
        var candidates = new List<Transform>();
        if (movementDestinations != null)
        {
            foreach (var destination in movementDestinations)
            {
                if (destination != null && !candidates.Contains(destination))
                {
                    candidates.Add(destination);
                }
            }
        }

        if (candidates.Count == 0)
        {
            selectedMovementDestination = null;
            if (!warnedAboutNoMovementDestinations)
            {
                warnedAboutNoMovementDestinations = true;
                Debug.LogWarning($"No movement destination is assigned to {name}.", this);
            }

            return;
        }

        var units = FindObjectsByType<EnemyUnit>();
        var leastOccupied = new List<Transform>();
        var fewestUnits = int.MaxValue;

        foreach (var candidate in candidates)
        {
            var occupancy = 0;
            foreach (var unit in units)
            {
                if (unit != null &&
                    unit != this &&
                    unit.isActiveAndEnabled &&
                    unit.IsAlive &&
                    unit.selectedMovementDestination == candidate)
                {
                    occupancy++;
                }
            }

            if (occupancy < fewestUnits)
            {
                fewestUnits = occupancy;
                leastOccupied.Clear();
                leastOccupied.Add(candidate);
            }
            else if (occupancy == fewestUnits)
            {
                leastOccupied.Add(candidate);
            }
        }

        selectedMovementDestination = leastOccupied[Random.Range(0, leastOccupied.Count)];
        warnedAboutNoMovementDestinations = false;
    }

    private bool HasMovementDestination(Transform destination)
    {
        if (movementDestinations == null)
        {
            return false;
        }

        foreach (var candidate in movementDestinations)
        {
            if (candidate == destination)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasAnyMovementDestination()
    {
        if (movementDestinations == null)
        {
            return false;
        }

        foreach (var destination in movementDestinations)
        {
            if (destination != null)
            {
                return true;
            }
        }

        return false;
    }

    private void MoveTowardDestination()
    {
        var destinationPosition = selectedMovementDestination.position;
        MoveTowardPosition(destinationPosition, movementStoppingDistance, movementRotationZOffset);
    }

    private void MoveTowardPosition(Vector3 destinationPosition, float stoppingDistance, float rotationZOffset)
    {
        var movementDirection = Vector3.ProjectOnPlane(
            destinationPosition - transform.position,
            Vector3.up);
        var distance = movementDirection.magnitude;
        stoppingDistance = Mathf.Max(0f, stoppingDistance);
        if (distance <= stoppingDistance)
        {
            return;
        }

        var rotationTargetPosition = destinationPosition;
        rotationTargetPosition.z += rotationZOffset;
        RotateMovementHullToward(rotationTargetPosition);

        var rotationDirection = Vector3.ProjectOnPlane(
            rotationTargetPosition - transform.position,
            Vector3.up);
        var currentForward = Vector3.ProjectOnPlane(
            transform.TransformDirection(movementLocalForward),
            Vector3.up);
        if (currentForward.sqrMagnitude < 0.0001f ||
            rotationDirection.sqrMagnitude < 0.0001f ||
            Vector3.Angle(currentForward, rotationDirection) > 3f)
        {
            return;
        }

        var movementDistance = Mathf.Min(
            movementSpeed * Time.deltaTime,
            distance - stoppingDistance);
        if (movementDistance > 0f)
        {
            transform.position += movementDirection.normalized * movementDistance;
        }
    }

    private void RotateMovementHullToward(Vector3 targetPosition)
    {
        var direction = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        var currentForward = Vector3.ProjectOnPlane(
            transform.TransformDirection(movementLocalForward),
            Vector3.up);
        if (direction.sqrMagnitude < 0.0001f || currentForward.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var yawDifference = Vector3.SignedAngle(currentForward, direction, Vector3.up);
        var targetRotation = Quaternion.AngleAxis(yawDifference, Vector3.up) * transform.rotation;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeedDegreesPerSecond * Time.deltaTime);
    }

    private void RotateToward(Vector3 targetPosition)
    {
        var part = rotatingPart != null ? rotatingPart : transform;
        var aimPoint = targetPosition;
        aimPoint.y += aimPointYOffset;
        var targetDirection = Vector3.ProjectOnPlane(aimPoint - part.position, Vector3.up);
        var currentAimDirection = Vector3.ProjectOnPlane(
            part.TransformDirection(localAimDirection),
            Vector3.up);
        if (targetDirection.sqrMagnitude < 0.0001f || currentAimDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var yawDifference = Vector3.SignedAngle(currentAimDirection, targetDirection, Vector3.up);
        var targetRotation = Quaternion.AngleAxis(yawDifference, Vector3.up) * part.rotation;
        part.rotation = Quaternion.RotateTowards(
            part.rotation,
            targetRotation,
            rotationSpeedDegreesPerSecond * Time.deltaTime);
    }

    private bool IsAimedAt(Vector3 targetPosition)
    {
        var part = rotatingPart != null ? rotatingPart : transform;
        var aimPoint = targetPosition;
        aimPoint.y += aimPointYOffset;
        var targetDirection = Vector3.ProjectOnPlane(aimPoint - part.position, Vector3.up);
        var currentAimDirection = Vector3.ProjectOnPlane(
            part.TransformDirection(localAimDirection),
            Vector3.up);
        return targetDirection.sqrMagnitude >= 0.0001f &&
            currentAimDirection.sqrMagnitude >= 0.0001f &&
            Vector3.Angle(currentAimDirection, targetDirection) <= 5f;
    }

    private void FireAt(AttackTarget target)
    {
        switch (enemyClass)
        {
            case EnemyClass.MotorizedInfantry:
                if (firingAudioSource == null || machineGunBurstClip == null)
                {
                    Debug.LogError($"Machine gun audio is not initialized on {name}.", this);
                }
                else if (pursueTargetAcrossMap)
                {
                    firingAudioSource.clip = machineGunBurstClip;
                    firingAudioSource.volume = machineGunVolume;
                    firingAudioSource.loop = !machineGunUseDiscreteBursts;
                    if (!firingAudioSource.isPlaying)
                    {
                        firingAudioSource.Play();
                    }
                }
                else
                {
                    firingAudioSource.PlayOneShot(machineGunBurstClip, machineGunVolume);
                }

                target.TakeDamage(damage);
                if (pursueTargetAcrossMap && !loggedFirstPursuitHit)
                {
                    loggedFirstPursuitHit = true;
                    Debug.Log(
                        $"{name} hit {target.name} for {damage} damage. Remaining health: {target.CurrentHealth}.",
                        this);
                }

                break;
            case EnemyClass.MediumTank:
                firingAudioSource.PlayOneShot(tankCannonShotClip, tankCannonShotVolume);
                FireWithSplash(target, tankSplashRadius);
                break;
            case EnemyClass.Artillery:
                FireWithSplash(target, artillerySplashRadius);
                break;
        }
    }

    private void StopMachineGunAudio()
    {
        if (enemyClass != EnemyClass.MotorizedInfantry ||
            firingAudioSource == null ||
            firingAudioSource.clip != machineGunBurstClip)
        {
            return;
        }

        if (firingAudioSource.loop || machineGunUseDiscreteBursts)
        {
            firingAudioSource.Stop();
        }

        firingAudioSource.clip = null;
        firingAudioSource.loop = false;
    }

    private void FireWithSplash(AttackTarget directTarget, float splashRadius)
    {
        directTarget.TakeDamage(damage);
        var splashRadiusSquared = splashRadius * splashRadius;
        var splashDamage = damage * SplashDamageMultiplier;
        var nearbyTargets = FindObjectsByType<AttackTarget>();

        foreach (var nearbyTarget in nearbyTargets)
        {
            if (nearbyTarget == directTarget || !IsValidTarget(nearbyTarget))
            {
                continue;
            }

            var distanceSquared = (nearbyTarget.transform.position - directTarget.transform.position).sqrMagnitude;
            if (distanceSquared <= splashRadiusSquared)
            {
                nearbyTarget.TakeDamage(splashDamage);
            }
        }
    }

    private AudioClip CreateMachineGunBurst()
    {
        var duration = (MachineGunShotCount - 1) * MachineGunShotSpacing + MachineGunShotDuration;
        var sampleCount = Mathf.CeilToInt(duration * MachineGunSampleRate);
        var samples = new float[sampleCount];
        var random = new System.Random(74129);

        for (var sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            var time = sampleIndex / (float)MachineGunSampleRate;
            var sample = 0f;
            for (var shotIndex = 0; shotIndex < MachineGunShotCount; shotIndex++)
            {
                var elapsed = time - shotIndex * MachineGunShotSpacing;
                if (elapsed < 0f || elapsed > MachineGunShotDuration)
                {
                    continue;
                }

                var attack = Mathf.Clamp01(elapsed / 0.002f);
                var envelope = attack * Mathf.Exp(-elapsed * 55f);
                var noise = (float)(random.NextDouble() * 2d - 1d);
                var lowThump = Mathf.Sin(elapsed * Mathf.PI * 190f);
                sample += (noise * 0.78f + lowThump * 0.22f) * envelope * 0.65f;
            }

            samples[sampleIndex] = Mathf.Clamp(sample, -1f, 1f);
        }

        var machineGunClip = AudioClip.Create(
            "Generated Motorized Infantry Machine Gun Burst",
            sampleCount,
            1,
            MachineGunSampleRate,
            false);
        machineGunClip.SetData(samples, 0);
        return machineGunClip;
    }

    private AudioClip CreateCannonShot()
    {
        var sampleCount = Mathf.CeilToInt(CannonShotDuration * CannonSampleRate);
        var samples = new float[sampleCount];
        var random = new System.Random(18473);

        for (var sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            var time = sampleIndex / (float)CannonSampleRate;
            var noise = (float)(random.NextDouble() * 2d - 1d);
            var crackEnvelope = Mathf.Exp(-time * 48f) * (1f - Mathf.Exp(-time * 250f));
            var boomEnvelope = Mathf.Exp(-time * 4.5f);
            var lowFrequencyPhase = 2f * Mathf.PI *
                (42f * time + 24f * (1f - Mathf.Exp(-time * 7f)) / 7f);
            var boom = Mathf.Sin(lowFrequencyPhase) * 0.72f +
                Mathf.Sin(2f * Mathf.PI * 92f * time) * 0.18f;
            samples[sampleIndex] = Mathf.Clamp(
                noise * crackEnvelope * 0.42f + boom * boomEnvelope * 0.72f,
                -1f,
                1f);
        }

        var cannonClip = AudioClip.Create(
            "Generated Medium Tank Cannon Shot",
            sampleCount,
            1,
            CannonSampleRate,
            false);
        cannonClip.SetData(samples, 0);
        return cannonClip;
    }
}
