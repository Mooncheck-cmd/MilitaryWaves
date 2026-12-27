using System;
using UnityEngine;

public sealed class UnitStorage : MonoBehaviour
{
    [SerializeField, Min(0)] private int startingUnits;
    [SerializeField, Min(0)] private int maxUnits = 6;

    public int CurrentUnits { get; private set; }
    public int MaxUnits => maxUnits;
    public event Action<int> UnitsChanged;

    private void Awake()
    {
        maxUnits = Mathf.Max(0, maxUnits);
        CurrentUnits = Mathf.Clamp(startingUnits, 0, maxUnits);
    }

    public bool AddUnits(int amount)
    {
        if (amount <= 0 || (long)CurrentUnits + amount > maxUnits)
        {
            return false;
        }

        CurrentUnits += amount;
        UnitsChanged?.Invoke(CurrentUnits);
        return true;
    }

    public bool RemoveUnits(int amount)
    {
        if (amount <= 0 || amount > CurrentUnits)
        {
            return false;
        }

        CurrentUnits -= amount;
        UnitsChanged?.Invoke(CurrentUnits);
        return true;
    }
}
