using UnityEngine;

[DisallowMultipleComponent]
public sealed class MinerProducer : MonoBehaviour
{
    [SerializeField] private string displayName;
    [SerializeField, Min(0)] private int purchasePrice = 500;
    [SerializeField, Min(0)] private int upgradePrice = 300;
    [Tooltip("Base gold paid every shared five-second delivery.")]
    [SerializeField, Min(1)] private int incomePerDelivery = 50;
    [SerializeField, Tooltip("Animator component reference, not an AnimationClip.")]
    private Animator animator;
    [SerializeField, Tooltip("Animator Controller state name; leave empty to use its default state.")]
    private string animationStateName;
    [SerializeField, Tooltip("Legacy Animation component; normally detected automatically.")]
    private Animation legacyAnimation;
    [SerializeField, Tooltip("Optional Legacy AnimationClip asset. If empty, the first clip on the Animation component is played.")]
    private AnimationClip legacyAnimationClip;

    private PlayerMinerController owner;
    private int slotIndex = -1;
    private int level;
    private bool ownsProduction;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? gameObject.name : displayName;
    public int PurchasePrice => Mathf.Max(0, purchasePrice);
    public int UpgradePrice => Mathf.Max(0, upgradePrice);
    public int IncomePerDelivery => Mathf.Max(1, incomePerDelivery);
    public int Level => level;
    public int IncomePerMinute => Mathf.RoundToInt(IncomePerDelivery * 12f * GetMultiplier(level));

    private void Awake()
    {
        CacheAnimationComponents();
    }

    private void OnEnable()
    {
        if (ownsProduction)
        {
            MinerIncomeTicker.Register(this);
            PlayProductionAnimation();
        }
    }

    private void OnDisable()
    {
        MinerIncomeTicker.Unregister(this);
        StopProductionAnimation();
    }

    private void OnDestroy()
    {
        MinerIncomeTicker.Unregister(this);
    }

    private void Update()
    {
        if (!ownsProduction || animator == null || !animator.isActiveAndEnabled || animator.IsInTransition(0))
        {
            return;
        }

        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (!state.loop && state.normalizedTime >= 1f)
        {
            animator.Play(string.IsNullOrWhiteSpace(animationStateName) ? state.fullPathHash : Animator.StringToHash(animationStateName), 0, 0f);
        }
    }

    public void ConfigureOwner(PlayerMinerController playerOwner, int index, int ownedLevel)
    {
        var levelChanged = level != ownedLevel;
        var ownerChanged = owner != playerOwner || slotIndex != index;
        var wasActive = gameObject.activeSelf;
        owner = playerOwner;
        slotIndex = index;
        level = Mathf.Clamp(ownedLevel, 0, PlayerDataManager.MaximumMinerLevel);
        ownsProduction = level > 0;
        gameObject.SetActive(ownsProduction);

        if (ownsProduction && isActiveAndEnabled)
        {
            MinerIncomeTicker.Register(this);
            if (wasActive && (ownerChanged || levelChanged))
            {
                PlayProductionAnimation();
            }
        }
        else
        {
            MinerIncomeTicker.Unregister(this);
        }
    }

    public void SetLevel(int newLevel)
    {
        var levelChanged = level != newLevel;
        var wasActive = gameObject.activeSelf;
        level = Mathf.Clamp(newLevel, 0, PlayerDataManager.MaximumMinerLevel);
        ownsProduction = level > 0;
        gameObject.SetActive(ownsProduction);
        if (ownsProduction && isActiveAndEnabled)
        {
            MinerIncomeTicker.Register(this);
            if (wasActive && levelChanged)
            {
                PlayProductionAnimation();
            }
        }
        else
        {
            MinerIncomeTicker.Unregister(this);
        }
    }

    public void DeliverIncome()
    {
        if (!ownsProduction || owner == null || !gameObject.activeInHierarchy)
        {
            return;
        }

        var amount = Mathf.RoundToInt(IncomePerDelivery * GetMultiplier(level));
        if (amount > 0 && owner.CollectIncome(slotIndex, amount))
        {
            owner.ShowIncome(this, amount);
        }
    }

    public static float GetMultiplier(int minerLevel)
    {
        return minerLevel <= 0 ? 0f : 1f + Mathf.Clamp(minerLevel - 1, 0, PlayerDataManager.MaximumMinerLevel - 1) * 0.2f;
    }

    private void CacheAnimationComponents()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        if (legacyAnimation == null)
        {
            legacyAnimation = GetComponentInChildren<Animation>(true);
        }
    }

    private void PlayProductionAnimation()
    {
        CacheAnimationComponents();
        if (legacyAnimationClip != null)
        {
            if (!legacyAnimationClip.legacy)
            {
                Debug.LogError($"Animation clip '{legacyAnimationClip.name}' must be imported as Legacy to play on '{name}'.", this);
                return;
            }

            if (legacyAnimation == null)
            {
                legacyAnimation = GetComponent<Animation>();
                if (legacyAnimation == null)
                {
                    legacyAnimation = gameObject.AddComponent<Animation>();
                }
            }

            if (legacyAnimation[legacyAnimationClip.name] == null)
            {
                legacyAnimation.AddClip(legacyAnimationClip, legacyAnimationClip.name);
            }

            legacyAnimation.enabled = true;
            legacyAnimation.clip = legacyAnimationClip;
            legacyAnimation[legacyAnimationClip.name].wrapMode = WrapMode.Loop;
            legacyAnimation.Play(legacyAnimationClip.name);
            return;
        }

        if (legacyAnimation != null && legacyAnimation.GetClipCount() > 0)
        {
            legacyAnimation.enabled = true;
            foreach (AnimationState animationState in legacyAnimation)
            {
                animationState.wrapMode = WrapMode.Loop;
                legacyAnimation.Play(animationState.name);
                return;
            }
        }

        if (animator != null)
        {
            animator.enabled = true;
            animator.speed = 1f;
            if (!string.IsNullOrWhiteSpace(animationStateName))
            {
                var stateHash = Animator.StringToHash(animationStateName);
                if (animator.HasState(0, stateHash))
                {
                    animator.Play(stateHash, 0, 0f);
                }
                else
                {
                    Debug.LogWarning($"Animator state '{animationStateName}' was not found on '{name}'.", this);
                }
            }

            return;
        }
    }

    private void StopProductionAnimation()
    {
        if (legacyAnimation != null)
        {
            legacyAnimation.Stop();
        }
    }
}
