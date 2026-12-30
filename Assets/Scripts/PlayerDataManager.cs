using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerDataManager : MonoBehaviour
{
    public const int PlayerCount = 4;
    public const int MaximumUnits = 6;

    private const string SaveKey = "MilitaryWaves.PlayerProfiles.v1";
    private static readonly string[] CameraNames =
    {
        "Camera(3)",
        "Camera (4)",
        "Main Camera(1)",
        "Main Camera (2)"
    };
    private static readonly string[] BaseSpawnNames =
    {
        "Spawn (2)",
        "Spawn (1)",
        "Spawn",
        "Spawn (3)"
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
        BindCameras(SceneManager.GetActiveScene());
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
        SaveAndNotify(playerNumber);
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
        SaveAndNotify(playerNumber);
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
        SaveAndNotify(playerNumber);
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
        SaveAndNotify(playerNumber);
        return true;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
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

            players[index] = saved ?? new PlayerProfileData(index, "Не выбрана", CameraNames[index], BaseSpawnNames[index], 0, 0);
            players[index].SetNation(players[index].Nation);
            players[index].SetMoney(players[index].Money);
            players[index].SetUnits(players[index].Units);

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
        PlayerProfileChanged?.Invoke(players[playerNumber]);
    }

    private void SaveProfiles()
    {
        if (players == null)
        {
            return;
        }

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(new PlayerProfilesSaveData { players = players }));
        PlayerPrefs.Save();
    }

    private static void ValidatePlayerNumber(int playerNumber)
    {
        if (playerNumber < 0 || playerNumber >= PlayerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(playerNumber));
        }
    }
}
