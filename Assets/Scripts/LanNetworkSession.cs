using System;
using System.Collections.Generic;
using System.Net;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class LanNetworkSession : MonoBehaviour
{
    private const ushort Port = 7777;
    private const string PresenceMessageName = "MilitaryWaves.PlayerPresence.v1";
    private const string GameSceneName = "TestMap";

    public static LanNetworkSession Instance { get; private set; }
    public event Action<string> StatusChanged;

    private readonly bool[] playerSlots = new bool[PlayerDataManager.PlayerCount];
    private readonly Dictionary<ulong, int> clientSlots = new Dictionary<ulong, int>();

    private NetworkManager networkManager;
    private UnityTransport transport;
    private bool presenceHandlerRegistered;

    public static LanNetworkSession CreateOrGet()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var sessionObject = new GameObject("LAN Network Session");
        return sessionObject.AddComponent<LanNetworkSession>();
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
        CreateNetworkManager();
    }

    private void OnDestroy()
    {
        if (networkManager != null)
        {
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            if (presenceHandlerRegistered && networkManager.CustomMessagingManager != null)
            {
                networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(PresenceMessageName);
            }

            if (networkManager.IsListening)
            {
                networkManager.Shutdown();
            }
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool StartHost()
    {
        transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
        if (!networkManager.StartHost())
        {
            StatusChanged?.Invoke("Не удалось запустить Host.");
            return false;
        }

        RegisterPresenceHandler();
        AssignPlayerSlot(networkManager.LocalClientId);
        BroadcastPlayerSlots();
        StatusChanged?.Invoke($"Host запущен. Порт {Port}.");
        return true;
    }

    public bool StartClient(string hostAddress)
    {
        if (!IPAddress.TryParse(hostAddress, out var address) ||
            address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            StatusChanged?.Invoke("Введите корректный IPv4-адрес хоста.");
            return false;
        }

        transport.SetConnectionData(hostAddress, Port);
        if (!networkManager.StartClient())
        {
            StatusChanged?.Invoke("Не удалось начать подключение.");
            return false;
        }

        RegisterPresenceHandler();
        StatusChanged?.Invoke($"Подключение к {hostAddress}:{Port}...");
        return true;
    }

    public bool LoadGameSceneAsHost()
    {
        if (!networkManager.IsServer || !networkManager.IsListening)
        {
            return false;
        }

        var result = networkManager.SceneManager.LoadScene(GameSceneName, LoadSceneMode.Single);
        if (result != SceneEventProgressStatus.Started)
        {
            StatusChanged?.Invoke($"Не удалось загрузить сцену: {result}.");
            return false;
        }

        return true;
    }

    public void Shutdown()
    {
        if (presenceHandlerRegistered && networkManager.CustomMessagingManager != null)
        {
            networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(PresenceMessageName);
            presenceHandlerRegistered = false;
        }

        if (networkManager.IsListening)
        {
            networkManager.Shutdown();
        }

        clientSlots.Clear();
        Array.Clear(playerSlots, 0, playerSlots.Length);
        SetAllPlayersPresent(false);
    }

    private void CreateNetworkManager()
    {
        var networkObject = new GameObject("NetworkManager");
        networkObject.transform.SetParent(transform, false);
        transport = networkObject.AddComponent<UnityTransport>();
        networkManager = networkObject.AddComponent<NetworkManager>();
        networkManager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = true
        };
        networkManager.OnClientConnectedCallback += OnClientConnected;
        networkManager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void RegisterPresenceHandler()
    {
        if (presenceHandlerRegistered || networkManager.CustomMessagingManager == null)
        {
            return;
        }

        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(PresenceMessageName, OnPlayerSlotsReceived);
        presenceHandlerRegistered = true;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!networkManager.IsServer)
        {
            RegisterPresenceHandler();
            if (clientId == networkManager.LocalClientId)
            {
                StatusChanged?.Invoke("Подключено к Host.");
            }

            return;
        }

        if (!AssignPlayerSlot(clientId))
        {
            networkManager.DisconnectClient(clientId);
            return;
        }

        BroadcastPlayerSlots();
    }

    private bool AssignPlayerSlot(ulong clientId)
    {
        if (clientSlots.ContainsKey(clientId))
        {
            return true;
        }

        for (var index = 0; index < playerSlots.Length; index++)
        {
            if (playerSlots[index])
            {
                continue;
            }

            playerSlots[index] = true;
            clientSlots.Add(clientId, index);
            PlayerDataManager.Instance?.SetPlayerPresent(index, true);
            return true;
        }

        StatusChanged?.Invoke("Все места игроков заняты.");
        return false;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!networkManager.IsServer)
        {
            if (presenceHandlerRegistered && networkManager.CustomMessagingManager != null)
            {
                networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(PresenceMessageName);
                presenceHandlerRegistered = false;
            }

            SetAllPlayersPresent(false);
            StatusChanged?.Invoke("Соединение с Host потеряно.");
            return;
        }

        if (clientSlots.TryGetValue(clientId, out var playerIndex))
        {
            clientSlots.Remove(clientId);
            playerSlots[playerIndex] = false;
            PlayerDataManager.Instance?.SetPlayerPresent(playerIndex, false);
            BroadcastPlayerSlots();
        }
    }

    private void BroadcastPlayerSlots()
    {
        if (!networkManager.IsServer ||
            !networkManager.IsListening ||
            networkManager.CustomMessagingManager == null)
        {
            return;
        }

        using (var writer = new FastBufferWriter(8, Allocator.Temp))
        {
            foreach (var isPresent in playerSlots)
            {
                writer.WriteValueSafe(isPresent);
            }

            foreach (var clientId in networkManager.ConnectedClientsIds)
            {
                if (clientId != networkManager.LocalClientId)
                {
                    networkManager.CustomMessagingManager.SendNamedMessage(
                        PresenceMessageName,
                        clientId,
                        writer,
                        NetworkDelivery.ReliableSequenced);
                }
            }
        }
    }

    private void OnPlayerSlotsReceived(ulong senderClientId, FastBufferReader reader)
    {
        if (networkManager.IsServer || senderClientId != NetworkManager.ServerClientId)
        {
            return;
        }

        for (var index = 0; index < playerSlots.Length; index++)
        {
            reader.ReadValueSafe(out bool isPresent);
            playerSlots[index] = isPresent;
            PlayerDataManager.Instance?.SetPlayerPresent(index, isPresent);
        }
    }

    private void SetAllPlayersPresent(bool isPresent)
    {
        for (var index = 0; index < playerSlots.Length; index++)
        {
            playerSlots[index] = isPresent;
            PlayerDataManager.Instance?.SetPlayerPresent(index, isPresent);
        }
    }
}
