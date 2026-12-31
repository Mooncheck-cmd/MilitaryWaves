using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AttackTarget : MonoBehaviour
{
    [SerializeField, Min(1f), InspectorName("Здоровье")]
    private float maximumHealth = 100f;
    [SerializeField, InspectorName("Объект при гибели")]
    private GameObject objectToDestroyOnDeath;

    private float currentHealth;

    public float MaximumHealth => maximumHealth;
    public float CurrentHealth => currentHealth;
    public bool IsAlive => currentHealth > 0f;

    public event Action<AttackTarget> Died;

    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maximumHealth);
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive || amount <= 0f)
        {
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
