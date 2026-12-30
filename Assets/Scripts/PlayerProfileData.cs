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

    public int PlayerNumber => playerNumber;
    public string Nation => nation;
    public string CameraName => cameraName;
    public string BaseSpawnName => baseSpawnName;
    public int Money => money;
    public int Units => units;
    public int MaximumUnits => PlayerDataManager.MaximumUnits;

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
}

[Serializable]
internal sealed class PlayerProfilesSaveData
{
    public PlayerProfileData[] players;
}
