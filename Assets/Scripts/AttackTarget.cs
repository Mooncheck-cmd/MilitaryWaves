using System;
using UnityEngine;

public enum CombatFaction
{
    [InspectorName("Нейтральная")]
    Neutral,
    [InspectorName("Союз танков")]
    TankAlliance,
    [InspectorName("БТР")]
    Btr,
    [InspectorName("Любая")]
    Any
}

public interface IAttackTargetDamageReceiver
{
    float MaximumHealth { get; }
    float CurrentHealth { get; }
    bool IsAlive { get; }
    void TakeDamage(float amount);
}

[DisallowMultipleComponent]
public sealed class AttackTarget : MonoBehaviour
{
    [SerializeField, Min(1f), InspectorName("Здоровье")]
    private float maximumHealth = 100f;
    [SerializeField, InspectorName("Фракция")]
    private CombatFaction faction = CombatFaction.Neutral;
    [SerializeField, InspectorName("Объект при гибели")]
    private GameObject objectToDestroyOnDeath;

    private float currentHealth;
    private MonoBehaviour damageReceiverComponent;
    private IAttackTargetDamageReceiver damageReceiver;

    public float MaximumHealth => damageReceiverComponent != null
        ? damageReceiver.MaximumHealth
        : maximumHealth;
    public float CurrentHealth => damageReceiverComponent != null
        ? damageReceiver.CurrentHealth
        : currentHealth;
    public bool IsAlive => damageReceiverComponent != null
        ? damageReceiver.IsAlive
        : currentHealth > 0f;
    public CombatFaction Faction => faction;

    public event Action<AttackTarget> Died;

    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maximumHealth);
        foreach (var component in GetComponents<MonoBehaviour>())
        {
            if (component != this && component is IAttackTargetDamageReceiver receiver)
            {
                damageReceiverComponent = component;
                damageReceiver = receiver;
                break;
            }
        }
    }

    public void SetFaction(CombatFaction value)
    {
        faction = value;
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive || amount <= 0f)
        {
            return;
        }

        if (damageReceiverComponent != null)
        {
            var wasAlive = damageReceiver.IsAlive;
            damageReceiver.TakeDamage(amount);
            if (wasAlive && !damageReceiver.IsAlive)
            {
                Died?.Invoke(this);
            }

            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        if (currentHealth != 0f)
        {
            return;
        }

        Died?.Invoke(this);
        var objectToDestroy = objectToDestroyOnDeath != null ? objectToDestroyOnDeath : gameObject;
        Destroy(objectToDestroy);
    }
}
