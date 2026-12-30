using System.Collections.Generic;
using UnityEngine;

public sealed class MinerIncomeTicker : MonoBehaviour
{
    public const float DeliveryIntervalSeconds = 5f;

    private static readonly HashSet<MinerProducer> ActiveMiners = new HashSet<MinerProducer>();
    private static MinerIncomeTicker instance;
    private float nextDeliveryTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateAtStartup()
    {
        if (instance != null)
        {
            return;
        }

        var clockObject = new GameObject("Miner Income Clock");
        DontDestroyOnLoad(clockObject);
        clockObject.AddComponent<MinerIncomeTicker>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        nextDeliveryTime = Time.time + DeliveryIntervalSeconds;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (Time.time < nextDeliveryTime)
        {
            return;
        }

        nextDeliveryTime = Time.time + DeliveryIntervalSeconds;
        foreach (var miner in ActiveMiners)
        {
            if (miner != null)
            {
                miner.DeliverIncome();
            }
        }
    }

    public static void Register(MinerProducer miner)
    {
        if (miner != null)
        {
            ActiveMiners.Add(miner);
        }
    }

    public static void Unregister(MinerProducer miner)
    {
        if (miner != null)
        {
            ActiveMiners.Remove(miner);
        }
    }
}
