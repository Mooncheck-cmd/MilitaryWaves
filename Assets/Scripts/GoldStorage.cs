using System;
using UnityEngine;

public sealed class GoldStorage : MonoBehaviour
{
    [SerializeField, Min(0)] private int startingGold;

    public int CurrentGold { get; private set; }
    public event Action<int> GoldChanged;

    private void Awake()
    {
        CurrentGold = Mathf.Max(0, startingGold);
    }

    public bool AddGold(int amount)
    {
        if (amount <= 0 || (long)CurrentGold + amount > int.MaxValue)
        {
            return false;
        }

        CurrentGold += amount;
        GoldChanged?.Invoke(CurrentGold);
        return true;
    }

    public bool SpendGold(int amount)
    {
        if (amount <= 0 || amount > CurrentGold)
        {
            return false;
        }

        CurrentGold -= amount;
        GoldChanged?.Invoke(CurrentGold);
        return true;
    }
}
