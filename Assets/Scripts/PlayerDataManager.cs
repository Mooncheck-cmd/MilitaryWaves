using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerDataManager : MonoBehaviour
{
    public const int PlayerCount = 4;
    public const int MaximumUnits = 6;
    public const int MaximumMiners = 6;
    public const int MaximumMinerLevel = 6;

    private const string SaveKey = "MilitaryWaves.PlayerProfiles.v1";
    private const int StartingGold = 200;
    private static readonly string[] CameraNames =
    {
        "Main Camera(1)",
        "Main Camera (2)",
        "Camera(3)",
        "Camera (4)"
    };
    private static readonly string[] BaseSpawnNames =
    {
        "Spawn",
        "Spawn (3)",
        "Spawn (2)",
        "Spawn (1)"
    };
    private static readonly string[] PreviousDefaultCameraNames =
    {
        "Camera(3)",
        "Camera (4)",
        "Main Camera(1)",
        "Main Camera (2)"
    };

    public static PlayerDataManager Instance { get; private set; }
    public event Action<PlayerProfileData> PlayerProfileChanged;

    private PlayerProfileData[] players;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateAtStartup()
    {
        if (Instance != null)
        {
            return;
        }

        var managerObject = new GameObject("Player Data Manager");
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<PlayerDataManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadProfiles();
        SceneManager.sceneLoaded += OnSceneLoaded;
        var activeScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid() && activeScene.isLoaded)
        {
            BindCameras(activeScene);
        }
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnApplicationQuit()
    {
        SaveProfiles();
    }

    public PlayerProfileData GetPlayer(int playerNumber)
    {
        ValidatePlayerNumber(playerNumber);
        return players[playerNumber];
    }

    public void SetPlayerPresent(int playerNumber, bool isPresent)
    {
        ValidatePlayerNumber(playerNumber);
        if (players[playerNumber].IsPresent == isPresent)
        {
            return;
        }

        players[playerNumber].SetPresent(isPresent);
        NotifyChanged(playerNumber);
    }

    public void SetSinglePlayerPresent(int playerNumber)
    {
        ValidatePlayerNumber(playerNumber);
        for (var index = 0; index < players.Length; index++)
        {
            SetPlayerPresent(index, index == playerNumber);
        }
    }

    public bool SetNation(int playerNumber, string nation)
    {
        ValidatePlayerNumber(playerNumber);
        var cleanedNation = string.IsNullOrWhiteSpace(nation) ? "Не выбрана" : nation.Trim();
        if (players[playerNumber].Nation == cleanedNation)
        {
            return true;
        }

        players[playerNumber].SetNation(cleanedNation);
        SaveAndNotify(playerNumber);
        return true;
    }

    public bool SetCamera(int playerNumber, string cameraName)
    {
        ValidatePlayerNumber(playerNumber);
        var cameraIndex = Array.IndexOf(CameraNames, cameraName);
        if (cameraIndex < 0)
        {
            return false;
        }

        for (var index = 0; index < players.Length; index++)
        {
            if (index != playerNumber && players[index].CameraName == cameraName)
            {
                return false;
            }
        }

        players[playerNumber].SetCamera(cameraName, BaseSpawnNames[cameraIndex]);
        SaveAndNotify(playerNumber);
        BindCameras(SceneManager.GetActiveScene());
        return true;
    }

    public bool AddMoney(int playerNumber, int amount)
    {
        ValidatePlayerNumber(playerNumber);
        var current = players[playerNumber].Money;
        if (amount <= 0 || (long)current + amount > int.MaxValue)
        {
            return false;
        }

        players[playerNumber].SetMoney(current + amount);
        NotifyChanged(playerNumber);
        return true;
    }

    public bool SpendMoney(int playerNumber, int amount)
    {
        ValidatePlayerNumber(playerNumber);
        var current = players[playerNumber].Money;
        if (amount <= 0 || amount > current)
        {
            return false;
        }

        players[playerNumber].SetMoney(current - amount);
        NotifyChanged(playerNumber);
        return true;
    }

    public bool AddUnits(int playerNumber, int amount)
    {
        ValidatePlayerNumber(playerNumber);
        var current = players[playerNumber].Units;
        if (amount <= 0 || (long)current + amount > MaximumUnits)
        {
            return false;
        }

        players[playerNumber].SetUnits(current + amount);
        NotifyChanged(playerNumber);
        return true;
    }

    public bool RemoveUnits(int playerNumber, int amount)
    {
        ValidatePlayerNumber(playerNumber);
        var current = players[playerNumber].Units;
        if (amount <= 0 || amount > current)
        {
            return false;
        }

        players[playerNumber].SetUnits(current - amount);
        NotifyChanged(playerNumber);
        return true;
    }

    public int GetMinerLevel(int playerNumber, int minerIndex)
    {
        ValidatePlayerNumber(playerNumber);
        ValidateMinerIndex(minerIndex);
        return players[playerNumber].GetMinerLevel(minerIndex);
    }

    public bool SetMinerLevel(int playerNumber, int minerIndex, int level)
    {
        ValidatePlayerNumber(playerNumber);
        ValidateMinerIndex(minerIndex);
        if (level < 0 || level > MaximumMinerLevel)
        {
            return false;
        }

        if (players[playerNumber].GetMinerLevel(minerIndex) == level)
        {
            return true;
        }

        players[playerNumber].SetMinerLevel(minerIndex, level);
        NotifyChanged(playerNumber);
        return true;
    }

    public bool TryUpdateMiner(int playerNumber, int minerIndex, int moneyDelta, int level)
    {
        ValidatePlayerNumber(playerNumber);
        ValidateMinerIndex(minerIndex);
        if (level < 0 || level > MaximumMinerLevel)
        {
            return false;
        }

        var currentMoney = players[playerNumber].Money;
        var updatedMoney = (long)currentMoney + moneyDelta;
        if (updatedMoney < 0 || updatedMoney > int.MaxValue)
        {
            return false;
        }

        players[playerNumber].SetMoney((int)updatedMoney);
        players[playerNumber].SetMinerLevel(minerIndex, level);
        NotifyChanged(playerNumber);
        return true;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "TestMap")
        {
            ResetGameProgress();
        }

        BindCameras(scene);
    }

    private void BindCameras(Scene scene)
    {
        if (players == null || scene.name != "TestMap")
        {
            return;
        }

        for (var index = 0; index < players.Length; index++)
        {
            var cameraObject = GameObject.Find(players[index].CameraName);
            if (cameraObject == null)
            {
                Debug.LogError($"Player {index + 1} camera '{players[index].CameraName}' was not found in TestMap.");
                continue;
            }

            var binding = cameraObject.GetComponent<PlayerCameraBinding>();
            if (binding == null)
            {
                binding = cameraObject.AddComponent<PlayerCameraBinding>();
            }

            var spawnObject = GameObject.Find(players[index].BaseSpawnName);
            if (spawnObject == null)
            {
                Debug.LogError($"Player {index + 1} base spawn '{players[index].BaseSpawnName}' was not found in TestMap.");
                continue;
            }

            binding.Bind(players[index], spawnObject.transform);
        }
    }

    private void LoadProfiles()
    {
        var json = PlayerPrefs.GetString(SaveKey, string.Empty);
        var savedData = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PlayerProfilesSaveData>(json);
        players = new PlayerProfileData[PlayerCount];

        for (var index = 0; index < PlayerCount; index++)
        {
            var saved = savedData != null && savedData.players != null && index < savedData.players.Length
                ? savedData.players[index]
                : null;

            if (saved != null && saved.CameraName == PreviousDefaultCameraNames[index])
            {
                saved.SetCamera(CameraNames[index], BaseSpawnNames[index]);
            }

            players[index] = saved ?? new PlayerProfileData(index, "Не выбрана", CameraNames[index], BaseSpawnNames[index], StartingGold, 0);
            players[index].SetNation(players[index].Nation);
            players[index].SetMoney(players[index].Money);
            players[index].SetUnits(players[index].Units);
            players[index].EnsureMinerProgress();

            var cameraIndex = Array.IndexOf(CameraNames, players[index].CameraName);
            if (cameraIndex < 0)
            {
                cameraIndex = index;
                players[index].SetCamera(CameraNames[cameraIndex], BaseSpawnNames[cameraIndex]);
            }
            else if (players[index].BaseSpawnName != BaseSpawnNames[cameraIndex])
            {
                players[index].SetCamera(CameraNames[cameraIndex], BaseSpawnNames[cameraIndex]);
            }
        }

        EnsureUniqueCameraAssignments();
        ResetGameProgress();
        SaveProfiles();
    }

    private void EnsureUniqueCameraAssignments()
    {
        var usedCameras = new bool[CameraNames.Length];
        for (var index = 0; index < players.Length; index++)
        {
            var cameraIndex = Array.IndexOf(CameraNames, players[index].CameraName);
            if (cameraIndex < 0 || usedCameras[cameraIndex])
            {
                cameraIndex = index;
                while (usedCameras[cameraIndex])
                {
                    cameraIndex = (cameraIndex + 1) % usedCameras.Length;
                }

                players[index].SetCamera(CameraNames[cameraIndex], BaseSpawnNames[cameraIndex]);
            }

            usedCameras[cameraIndex] = true;
        }
    }

    private void SaveAndNotify(int playerNumber)
    {
        SaveProfiles();
        NotifyChanged(playerNumber);
    }

    private void NotifyChanged(int playerNumber)
    {
        PlayerProfileChanged?.Invoke(players[playerNumber]);
    }

    private void ResetGameProgress()
    {
        foreach (var player in players)
        {
            player.ResetGameProgress(StartingGold);
        }
    }

    private void SaveProfiles()
    {
        if (players == null)
        {
            return;
        }

        var savedProfiles = new PlayerProfileData[players.Length];
        for (var index = 0; index < players.Length; index++)
        {
            var player = players[index];
            var savedProfile = new PlayerProfileData(
                player.PlayerNumber,
                player.Nation,
                player.CameraName,
                player.BaseSpawnName,
                StartingGold,
                0);
            savedProfile.EnsureMinerProgress();
            savedProfiles[index] = savedProfile;
        }

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(new PlayerProfilesSaveData { players = savedProfiles }));
        PlayerPrefs.Save();
    }

    private static void ValidatePlayerNumber(int playerNumber)
    {
        if (playerNumber < 0 || playerNumber >= PlayerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(playerNumber));
        }
    }

    private static void ValidateMinerIndex(int minerIndex)
    {
        if (minerIndex < 0 || minerIndex >= MaximumMiners)
        {
            throw new ArgumentOutOfRangeException(nameof(minerIndex));
        }
    }
}
