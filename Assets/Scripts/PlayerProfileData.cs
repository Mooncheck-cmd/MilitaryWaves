using System;
using UnityEngine;

[Serializable]
public sealed class PlayerProfileData
{
    [SerializeField] private int playerNumber;
    [SerializeField] private string nation;
    [SerializeField] private string cameraName;
    [SerializeField] private string baseSpawnName;
    [SerializeField] private int money;
    [SerializeField] private int units;
    [SerializeField] private int[] minerLevels;
    [SerializeField] private bool minerProgressInitialized;
    [NonSerialized] private bool isPresent;

    public int PlayerNumber => playerNumber;
    public string Nation => nation;
    public string CameraName => cameraName;
    public string BaseSpawnName => baseSpawnName;
    public int Money => money;
    public int Units => units;
    public int MaximumUnits => PlayerDataManager.MaximumUnits;
    public bool IsPresent => isPresent;

    internal PlayerProfileData(int playerNumber, string nation, string cameraName, string baseSpawnName, int money, int units)
    {
        this.playerNumber = playerNumber;
        this.nation = nation;
        this.cameraName = cameraName;
        this.baseSpawnName = baseSpawnName;
        this.money = money;
        this.units = units;
    }

    internal void SetNation(string value)
    {
        nation = value;
    }

    internal void SetCamera(string camera, string baseSpawn)
    {
        cameraName = camera;
        baseSpawnName = baseSpawn;
    }

    internal void SetMoney(int value)
    {
        money = Mathf.Max(0, value);
    }

    internal void SetUnits(int value)
    {
        units = Mathf.Clamp(value, 0, MaximumUnits);
    }

    internal void SetPresent(bool value)
    {
        isPresent = value;
    }

    internal void ResetGameProgress(int startingGold)
    {
        SetMoney(startingGold);
        SetUnits(0);
        minerLevels = new int[PlayerDataManager.MaximumMiners];
        minerLevels[0] = 1;
        minerProgressInitialized = true;
    }

    internal int GetMinerLevel(int minerIndex)
    {
        return minerLevels[minerIndex];
    }

    internal void SetMinerLevel(int minerIndex, int level)
    {
        minerLevels[minerIndex] = Mathf.Clamp(level, 0, PlayerDataManager.MaximumMinerLevel);
        minerProgressInitialized = true;
    }

    internal void EnsureMinerProgress()
    {
        var savedLevels = minerLevels;
        minerLevels = new int[PlayerDataManager.MaximumMiners];
        if (savedLevels != null)
        {
            Array.Copy(savedLevels, minerLevels, Mathf.Min(savedLevels.Length, minerLevels.Length));
        }

        if (!minerProgressInitialized)
        {
            minerLevels[0] = 1;
            minerProgressInitialized = true;
        }

        for (var index = 0; index < minerLevels.Length; index++)
        {
            minerLevels[index] = Mathf.Clamp(minerLevels[index], 0, PlayerDataManager.MaximumMinerLevel);
        }
    }
}

[Serializable]
internal sealed class PlayerProfilesSaveData
{
    public PlayerProfileData[] players;
}
