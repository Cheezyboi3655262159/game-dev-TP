using UnityEngine;

/// <summary>Plays the tower's visual poses on the scaled gameplay clock.</summary>
[DisallowMultipleComponent]
public sealed class TowerSpriteAnimation : MonoBehaviour
{
    [System.Serializable]
    private struct Poses
    {
        public Sprite ready;
        public Vector2 visibleCenter;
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
    [SerializeField] private bool roarOnSecondPath;

    private Tower tower;
    private SpriteRenderer spriteRenderer;
    private SpriteRenderer towerNet;
    private Vector3 netLocalCenter;

    public Vector3 NetCenter => visual != null ? visual.TransformPoint(netLocalCenter) : transform.position;
    private Sprite coinSprite;
    private Transform visual;
    private Transform view;
    private Camera spriteCamera;
    private Vector3? groundCenter;
    private float actionDuration;
    private float actionElapsed;
    private int actionStartFrame;
    private float sellElapsed;
    private bool selling;
    private bool faceLeft;
    private bool abilityAction;
    private LineRenderer roarWave;
    private float rallyGlowUntil;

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

        spriteCamera = Camera.main;
        if (spriteCamera != null)
            view = spriteCamera.transform;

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

    public void SetGroundCenter(Vector3 point)
    {
        groundCenter = point;
        if (spriteRenderer != null) Draw();
    }

    public void PlayRallyGlow(float duration)
    {
        rallyGlowUntil = Time.time + duration;
    }

    public void InterruptAbility()
    {
        if (abilityAction) actionElapsed = actionDuration;
        rallyGlowUntil = 0f;
    }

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
        bool roaring = active && abilityPath && roarOnSecondPath;
        spriteRenderer.sprite = active && !roaring ? poses.FrameAt(progress) : poses.ready;

        float strike = active ? Mathf.Sin(Mathf.PI * progress) : 0f;
        spriteRenderer.flipX = faceLeft;
        float width = height * (1f + first * 0.034f);
        float tall = height * (1f + second * 0.035f);
        width *= 1f + strike * (abilityPath ? 0.06f : 0.12f + first * 0.012f);
        tall *= 1f + strike * (abilityPath ? 0.16f + second * 0.018f : -0.06f);

        float turn = 0f;
        if (roaring)
        {
            float breath = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.17f, 0.88f, progress));
            tall = height * (1f + second * 0.035f) * (1f + 0.13f * breath);
            turn = (faceLeft ? -1f : 1f) * 5f * breath;
        }
        else if (active && hasTierArt)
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
        CenterSpriteOnGround(poses, first, second);
        if (view != null && active && !roaring)
            visual.position += abilityPath ? view.up * (strike * 0.18f)
                : view.right * (strike * (faceLeft ? -0.16f : 0.16f));
        visual.Rotate(0f, 0f, turn + sale * 18f, Space.Self);
        Color tint = new Color(1f, 1f - 0.028f * first, 1f - 0.035f * second, 1f - sale);
        float rallyRemaining = rallyGlowUntil - Time.time;
        if (!selling && rallyRemaining > 0f)
        {
            float glow = rallyRemaining <= 1f && Mathf.Repeat(rallyRemaining * 4f, 1f) < 0.48f ? 0.16f : 0.68f;
            tint = Color.Lerp(tint, new Color(1f, 0.81f, 0.34f, 1f), glow);
        }
        bool netted = !selling && tower != null && tower.IsDisrupted;
        if (netted)
            tint = Color.Lerp(tint, new Color(0.76f, 0.69f, 0.55f, tint.a), 0.33f);
        spriteRenderer.color = tint;
        UpdateTowerNet(poses, netted);
        UpdateRoarWave(roaring, progress);
    }

    private void UpdateTowerNet(Poses poses, bool netted)
    {
        Sprite pose = poses.ready;
        Vector2 center = poses.visibleCenter != Vector2.zero ? poses.visibleCenter : new Vector2(0.5f, 0.5f);
        Vector2 local = (Vector2.Scale(center, pose.rect.size) - pose.pivot) / pose.pixelsPerUnit;
        netLocalCenter = new Vector3(faceLeft ? -local.x : local.x, local.y, -0.04f);

        if (towerNet == null && !netted) return;
        if (towerNet == null)
        {
            GameObject art = new GameObject("Netted Tower Overlay");
            art.transform.SetParent(visual, false);
            towerNet = art.AddComponent<SpriteRenderer>();
            towerNet.sprite = TowerNetVisual.NetSprite;
            towerNet.sharedMaterial = TowerCombatEffects.OverlayMaterial;
            towerNet.sortingOrder = 11;
        }

        towerNet.enabled = netted;
        if (!netted) return;

        float coverHeight = Mathf.Clamp(center.y * 2.2f, 0.64f, 1.12f);
        towerNet.transform.localPosition = netLocalCenter;
        towerNet.transform.localScale = new Vector3(pose.rect.width / pose.pixelsPerUnit * 1.10f,
            pose.rect.height / pose.pixelsPerUnit * coverHeight, 1f);
    }

    private void CenterSpriteOnGround(Poses poses, int first, int second)
    {
        if (!groundCenter.HasValue || spriteCamera == null || poses.visibleCenter == Vector2.zero) return;

        Sprite sprite = poses.ready;
        Vector2 pixels = Vector2.Scale(poses.visibleCenter, sprite.rect.size) - sprite.pivot;
        float x = pixels.x / sprite.pixelsPerUnit * height * (1f + first * 0.034f);
        float y = pixels.y / sprite.pixelsPerUnit * height * (1f + second * 0.035f);
        Vector3 restCenter = visual.position + visual.rotation * new Vector3(faceLeft ? -x : x, y, 0f);
        Vector3 desired = spriteCamera.WorldToScreenPoint(groundCenter.Value);
        desired.z = spriteCamera.WorldToScreenPoint(restCenter).z;
        visual.position += spriteCamera.ScreenToWorldPoint(desired) - restCenter;
    }

    private void UpdateRoarWave(bool roaring, float progress)
    {
        bool showWave = roaring && progress >= 0.2f && progress < 0.88f;
        if (roarWave == null && !showWave) return;

        if (roarWave == null)
        {
            roarWave = new GameObject("Roar Wave").AddComponent<LineRenderer>();
            roarWave.transform.SetParent(visual, false);
            roarWave.useWorldSpace = false;
            roarWave.alignment = LineAlignment.TransformZ;
            roarWave.positionCount = 13;
            roarWave.startWidth = 0.035f * TowerCombatEffects.VisualScale;
            roarWave.endWidth = roarWave.startWidth;
            roarWave.sortingOrder = spriteRenderer.sortingOrder + 1;
            roarWave.sharedMaterial = TowerCombatEffects.OverlayMaterial;
        }

        roarWave.enabled = showWave;
        if (!showWave) return;

        float pulse = Mathf.Repeat((progress - 0.2f) / 0.34f, 1f);
        float direction = faceLeft ? -1f : 1f;
        Sprite sprite = spriteRenderer.sprite;
        float mouthX = (sprite.rect.width * 0.85f - sprite.pivot.x) / sprite.pixelsPerUnit;
        float mouthY = (sprite.rect.height * 0.40f - sprite.pivot.y) / sprite.pixelsPerUnit;
        float radius = Mathf.Lerp(0.035f, abilityAction ? 0.36f : 0.27f, pulse) * TowerCombatEffects.VisualScale;
        Color waveColor = new Color(1f, 0.78f, 0.32f, 1f - pulse);
        roarWave.startColor = waveColor;
        roarWave.endColor = waveColor;

        for (int i = 0; i < roarWave.positionCount; i++)
        {
            float angle = Mathf.Lerp(-0.9f, 0.9f, (float)i / (roarWave.positionCount - 1));
            roarWave.SetPosition(i, new Vector3(
                direction * (mouthX + Mathf.Cos(angle) * radius),
                mouthY + Mathf.Sin(angle) * radius, 0f));
        }
    }

}
