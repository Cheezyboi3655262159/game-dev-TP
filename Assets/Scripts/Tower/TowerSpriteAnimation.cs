using UnityEngine;

/// <summary>Plays the tower's visual poses on the scaled gameplay clock.</summary>
[DisallowMultipleComponent]
public sealed class TowerSpriteAnimation : MonoBehaviour
{
    [System.Serializable]
    private struct Poses
    {
        public Sprite ready;
        public Sprite windup;
        public Sprite action;
        public Sprite recovery;

        public Sprite FrameAt(float progress)
        {
            if (progress >= 1f) return ready;
            if (progress < 0.18f) return windup != null ? windup : ready;
            if (progress < 0.70f) return action != null ? action : ready;
            return recovery != null ? recovery : ready;
        }
    }

    [SerializeField] private Poses baseForm;
    [SerializeField] private Poses pathOne;
    [SerializeField] private Poses pathTwo;
    [SerializeField] private Poses[] pathOneTiers;
    [SerializeField] private Poses[] pathTwoTiers;
    [SerializeField, Min(0.1f)] private float height = 1.8f;
    [SerializeField] private float anchorHeight = -0.96f;
    [SerializeField] private bool coin;

    private Tower tower;
    private SpriteRenderer spriteRenderer;
    private Sprite coinSprite;
    private Transform visual;
    private Transform view;
    private float actionDuration;
    private float actionElapsed;
    private int actionStartFrame;
    private float sellElapsed;
    private bool selling;
    private bool faceLeft;
    private bool abilityAction;

    private const float SellDuration = 0.42f;

    private void Awake()
    {
        if (baseForm.ready == null) return;

        tower = GetComponent<Tower>();
        visual = new GameObject("Tower Sprite").transform;
        visual.SetParent(transform, false);
        spriteRenderer = visual.gameObject.AddComponent<SpriteRenderer>();
        if (TryGetComponent(out MeshRenderer placeholder))
            placeholder.enabled = false;

        if (Camera.main != null)
            view = Camera.main.transform;

        Draw();
    }

    public void SetCoinPath(Tower source)
    {
        if (!coin || source == null) return;

        int first = source.GetTiersBought(0);
        int second = source.GetTiersBought(1);
        coinSprite = UsesSecondPath(first, second) ? pathTwo.ready : first > 0 ? pathOne.ready : null;
        if (spriteRenderer != null)
            spriteRenderer.sprite = coinSprite != null ? coinSprite : baseForm.ready;
    }

    private static bool UsesSecondPath(int first, int second) => second >= first && second > 0;

    public void PlayAction(float duration, Vector3? target = null, bool isAbility = false)
    {
        if (selling) return;
        if (abilityAction && !isAbility && actionElapsed < actionDuration) return;
        abilityAction = isAbility;
        actionDuration = Mathf.Max(0.01f, duration);
        actionElapsed = 0f;
        actionStartFrame = Time.frameCount;
        if (view != null && target.HasValue)
            faceLeft = Vector3.Dot(view.right, target.Value - transform.position) < 0f;
        if (spriteRenderer != null)
            Draw();
    }

    public bool PlaySale()
    {
        if (spriteRenderer == null || selling) return false;
        selling = true;

        // The tower stops interacting as soon as the refund is issued.
        foreach (MonoBehaviour behaviour in GetComponentsInChildren<MonoBehaviour>())
        {
            if (behaviour == this) continue;
            behaviour.StopAllCoroutines();
            behaviour.enabled = false;
        }

        foreach (Collider hitbox in GetComponentsInChildren<Collider>())
            hitbox.enabled = false;

        return true;
    }

    private void LateUpdate()
    {
        if (spriteRenderer == null) return;
        if (Time.frameCount != actionStartFrame)
            actionElapsed += Time.deltaTime;
        if (selling)
        {
            sellElapsed += Time.deltaTime;
            if (sellElapsed >= SellDuration)
            {
                Destroy(gameObject);
                return;
            }
        }

        Draw();
    }

    private void Draw()
    {
        visual.rotation = view != null ? view.rotation : Quaternion.identity;

        if (coin)
        {
            spriteRenderer.sprite = coinSprite != null ? coinSprite : baseForm.ready;
            float spin = Mathf.Max(0.22f, Mathf.Abs(Mathf.Cos(Time.time * 5f)));
            visual.localScale = new Vector3(height * spin, height, 1f);
            visual.localPosition = Vector3.up * anchorHeight;
            return;
        }

        int first = tower != null ? tower.GetTiersBought(0) : 0;
        int second = tower != null ? tower.GetTiersBought(1) : 0;
        bool abilityPath = UsesSecondPath(first, second);
        Poses poses = abilityPath ? pathTwo : first > 0 ? pathOne : baseForm;
        Poses[] tiers = abilityPath ? pathTwoTiers : pathOneTiers;
        int tier = abilityPath ? second : first;
        bool hasTierArt = tier > 0 && tiers != null && tier <= tiers.Length && tiers[tier - 1].ready != null;
        if (hasTierArt) poses = tiers[tier - 1];
        if (poses.ready == null) poses = baseForm;

        float progress = actionDuration > 0f ? Mathf.Clamp01(actionElapsed / actionDuration) : 1f;
        bool active = !selling && progress < 1f;
        spriteRenderer.sprite = active ? poses.FrameAt(progress) : poses.ready;

        float strike = active ? Mathf.Sin(Mathf.PI * progress) : 0f;
        spriteRenderer.flipX = faceLeft;
        float width = height * (1f + first * 0.034f);
        float tall = height * (1f + second * 0.035f);
        width *= 1f + strike * (abilityPath ? 0.06f : 0.12f + first * 0.012f);
        tall *= 1f + strike * (abilityPath ? 0.16f + second * 0.018f : -0.06f);

        float turn = 0f;
        if (active && hasTierArt)
        {
            float direction = faceLeft ? -1f : 1f;
            if (progress < 0.18f)
            {
                float windup = 1f - progress / 0.18f;
                turn = direction * windup * 9f;
                tall *= 1f - windup * 0.10f;
            }
            else if (progress >= 0.70f)
            {
                float settle = (1f - progress) / 0.30f;
                turn = -direction * settle * 7f;
                tall *= 1f - settle * 0.04f;
            }
        }

        float sale = Mathf.Clamp01(sellElapsed / SellDuration);
        float shrink = 1f - 0.68f * sale * sale;
        visual.localScale = new Vector3(width * shrink, tall * shrink, 1f);
        visual.position = transform.TransformPoint(Vector3.up * (anchorHeight + 0.55f * sale));
        if (view != null && active)
            visual.position += abilityPath ? view.up * (strike * 0.18f)
                : view.right * (strike * (faceLeft ? -0.16f : 0.16f));
        visual.Rotate(0f, 0f, turn + sale * 18f, Space.Self);
        spriteRenderer.color = new Color(1f, 1f - 0.028f * first, 1f - 0.035f * second, 1f - sale);
    }
}
