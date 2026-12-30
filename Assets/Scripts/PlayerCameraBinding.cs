using UnityEngine;

public sealed class PlayerCameraBinding : MonoBehaviour
{
    public PlayerProfileData Profile { get; private set; }
    public Transform BaseSpawnPoint { get; private set; }

    public void Bind(PlayerProfileData profile, Transform baseSpawnPoint)
    {
        Profile = profile;
        BaseSpawnPoint = baseSpawnPoint;
    }

    public bool AddMoney(int amount)
    {
        return Profile != null && PlayerDataManager.Instance.AddMoney(Profile.PlayerNumber, amount);
    }

    public bool SpendMoney(int amount)
    {
        return Profile != null && PlayerDataManager.Instance.SpendMoney(Profile.PlayerNumber, amount);
    }

    public bool AddUnits(int amount)
    {
        return Profile != null && PlayerDataManager.Instance.AddUnits(Profile.PlayerNumber, amount);
    }

    public bool RemoveUnits(int amount)
    {
        return Profile != null && PlayerDataManager.Instance.RemoveUnits(Profile.PlayerNumber, amount);
    }
}
