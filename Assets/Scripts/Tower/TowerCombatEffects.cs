using System;
using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class TowerCombatEffects : MonoBehaviour
{
    public const float VisualScale = 1.35f;

    private static Sprite slashSprite;
    private static Sprite eggSprite;
    private static Sprite cloudSprite;
    private static Material overlayMaterial;
    private bool billboard;
    private float billboardRoll;
    private SpriteRenderer[] cloudPuffs;
    private float cloudRoll;

    public static Material OverlayMaterial
    {
        get
        {
            if (overlayMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("TowerEffectsOverlay");
                overlayMaterial = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            }
            return overlayMaterial;
        }
    }

    private static readonly Color Gold = new Color(1f, 0.73f, 0.20f);
    private static readonly Color Dust = new Color(0.83f, 0.46f, 0.21f);
    private static readonly Color Venom = new Color(0.40f, 1f, 0.30f);

    public static Vector3 GroundAt(Vector3 point)
    {
        int floorMask = LayerMask.GetMask("Floor");
        if (Physics.Raycast(point + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 16f, floorMask))
            return hit.point + Vector3.up * 0.09f;

        return point + Vector3.up * 0.09f;
    }

    public static void Claws(Vector3 target, int first, int second)
    {
        bool rallyPath = second > 0 && second >= first;
        int tier = Mathf.Max(first, second);
        int count = 3 + tier / 2;
        Quaternion view = ViewRotation();
        Color tint = rallyPath ? Gold : Color.Lerp(new Color(1f, 0.79f, 0.58f), new Color(1f, 0.30f, 0.21f), first / 5f);
        float size = 0.85f + tier * 0.16f;
        Vector3 center = target + Vector3.up * 0.65f;
        Sprite sprite = SlashSprite();

        for (int i = 0; i < count; i++)
        {
            float offset = (i - (count - 1) * 0.5f) * size * 0.19f * VisualScale;
            Vector3 position = center + view * new Vector3(offset, offset * 0.48f, -0.06f);
            Toss(sprite, position, view * new Vector3(0.24f, 0.06f, 0f),
                size, rallyPath ? 32f : 59f, tint, 0.36f + tier * 0.024f, aspect: 0.41f);
        }
    }

    public static void SnakeBite(Vector3 target, int tier)
    {
        float size = 0.54f + tier * 0.09f;
        Quaternion view = ViewRotation();
        Vector3 center = target + Vector3.up * 0.58f;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 start = center + view * new Vector3(side * size * 0.35f, size * 0.43f, -0.08f);
            Toss(SlashSprite(), start, view * new Vector3(-side * size * 0.13f, -size * 0.50f, 0f),
                size, side * 14f - 90f, Color.Lerp(new Color(1f, 0.99f, 0.76f), Venom, tier * 0.12f), 0.37f, aspect: 0.53f);
        }
        Puffs(center, 2 + tier / 2, size * 0.6f, Venom, 0.30f, 0.62f);
    }

    public static void Smash(Vector3 center, int tier)
    {
        Vector3 ground = GroundAt(center);
        Ring(ground, 0.25f * VisualScale, (0.87f + tier * 0.39f) * VisualScale,
            0.27f + tier * 0.035f, Dust, 0.045f + tier * 0.013f);
        Puffs(ground, 3 + tier, 0.45f + tier * 0.17f, Dust, 0.35f, 0.43f);
    }

    public static void Shockwave(Vector3 ground, float radius, float duration, int tier, Func<bool> castActive)
    {
        Ring(ground, 0f, radius, duration, Color.Lerp(Dust, Gold, 0.55f), tier >= 5 ? 0.20f : 0.13f, castActive: castActive);
        Puffs(ground, tier >= 5 ? 12 : 8, radius * 0.22f, Dust, 0.46f, 0.72f);
    }

    public static void Rally(Vector3 center, float radius, float duration, Func<bool> castActive)
    {
        Vector3 ground = GroundAt(center);
        Ring(ground, radius, radius, duration, Gold, 0.105f, warning: true, castActive: castActive);
        Ring(ground, 0f, radius, Mathf.Min(0.47f, duration), Gold, 0.085f, castActive: castActive);
    }

    public static void EnemyRally(Vector3 center, float radius)
    {
        Ring(GroundAt(center), 0.2f, radius, 0.52f, new Color(0.52f, 1f, 0.42f), 0.10f);
    }

    private const float EggFlightTime = 0.62f;

    public static void DropEgg(Vector3 impact, float delay, Action onImpact, Func<bool> castActive,
        EagleSoundEffects sounds = null)
    {
        Quaternion view = ViewRotation();
        Vector3 start = impact + Vector3.up * 5.2f + view * new Vector3(-4.0f, 3.0f, -0.5f);
        TowerCombatEffects effect = Spawn("Eagle Egg", start);
        SpriteRenderer renderer = effect.MakeSprite(EggSprite(), Color.white);
        renderer.enabled = false;
        effect.StartCoroutine(effect.EggFall(renderer, start, impact, delay, onImpact, castActive, sounds));
    }

    public static void FeatherImpact(Sprite feather, Vector3 target, Vector3 direction)
    {
        if (feather == null) return;

        Quaternion view = ViewRotation();
        Vector3 right = view * Vector3.right;
        Vector3 up = view * Vector3.up;
        float sign = Vector3.Dot(direction, right) < 0f ? -1f : 1f;
        Vector3 center = target + Vector3.up * 0.50f;
        for (int i = -1; i <= 1; i++)
        {
            Vector3 drift = right * (sign * (0.25f + i * 0.20f)) + up * (0.35f + (1 - Mathf.Abs(i)) * 0.22f);
            Toss(feather, center, drift, 0.46f, sign * (35f + 31f * i), Color.white, 0.42f);
        }
    }

    public static void PoisonCloud(Vector3 ground, float radius, float duration, int tier, Func<bool> castActive)
    {
        if (duration <= 0f || radius <= 0f) return;

        bool stronger = tier >= 5;
        Color tint = stronger ? new Color(0.46f, 0.96f, 0.17f) : new Color(0.62f, 0.90f, 0.28f);
        TowerCombatEffects effect = Spawn("Snake Poison Cloud", ground);
        effect.StartCoroutine(effect.CloudAnimation(radius, duration, stronger, tint, castActive));
    }

    private static TowerCombatEffects Spawn(string effectName, Vector3 position)
    {
        GameObject instance = new GameObject(effectName);
        instance.transform.position = position;
        return instance.AddComponent<TowerCombatEffects>();
    }

    private static Quaternion ViewRotation()
    {
        Camera view = Camera.main;
        return view != null ? view.transform.rotation : Quaternion.identity;
    }

    private SpriteRenderer MakeSprite(Sprite sprite, Color color)
    {
        billboard = true;
        SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = 6;
        renderer.sharedMaterial = OverlayMaterial;
        return renderer;
    }

    private void LateUpdate()
    {
        if (!billboard && cloudPuffs == null) return;

        Quaternion view = ViewRotation();
        if (billboard)
            transform.rotation = view * Quaternion.Euler(0f, 0f, billboardRoll);
        if (cloudPuffs == null) return;

        for (int i = 0; i < cloudPuffs.Length; i++)
            cloudPuffs[i].transform.rotation = view * Quaternion.Euler(0f, 0f, i * 23f + cloudRoll);
    }

    private static void Toss(Sprite sprite, Vector3 start, Vector3 drift, float size, float angle, Color tint,
        float duration, float aspect = 1f)
    {
        TowerCombatEffects effect = Spawn("Tower Hit Effect", start);
        SpriteRenderer renderer = effect.MakeSprite(sprite, tint);
        effect.StartCoroutine(effect.TossAnimation(renderer, start, drift, size, angle, tint, duration, aspect));
    }

    private IEnumerator TossAnimation(SpriteRenderer renderer, Vector3 start, Vector3 drift, float size,
        float angle, Color tint, float duration, float aspect)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            transform.position = start + drift * t;
            billboardRoll = angle + 19f * t;
            float scale = size * VisualScale * Mathf.Lerp(0.77f, 1.23f, t);
            transform.localScale = new Vector3(scale, scale * aspect, 1f);
            tint.a = 1f - t;
            renderer.color = tint;
            yield return null;
        }
        Destroy(gameObject);
    }

    private static void Puffs(Vector3 center, int count, float size, Color color, float duration, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            Vector3 drift = new Vector3(Mathf.Cos(angle) * spread, 0.44f, Mathf.Sin(angle) * spread);
            Toss(CloudSprite(), center + drift * 0.35f, drift, size, i * 31f, color, duration, 0.72f);
        }
    }

    private static void Ring(Vector3 center, float from, float to, float duration, Color color, float width,
        bool warning = false, Func<bool> castActive = null)
    {
        if (duration <= 0f) return;
        TowerCombatEffects effect = Spawn("Tower Effect Ring", center);
        LineRenderer line = effect.MakeRing(width);
        effect.StartCoroutine(effect.RingAnimation(line, from, to, duration, color, warning, castActive));
    }

    private LineRenderer MakeRing(float width)
    {
        LineRenderer line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.alignment = LineAlignment.View;
        line.loop = true;
        line.positionCount = 64;
        line.startWidth = line.endWidth = width * VisualScale;
        line.sortingOrder = 4;
        line.sharedMaterial = OverlayMaterial;
        return line;
    }

    private IEnumerator RingAnimation(LineRenderer ring, float from, float to, float duration, Color color,
        bool warning, Func<bool> castActive)
    {
        for (float elapsed = 0f; elapsed < duration && (castActive == null || castActive()); elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            float radius = Mathf.Lerp(from, to, t);
            float remaining = duration - elapsed;
            float alpha = warning
                ? remaining <= 1f ? (Mathf.Repeat(remaining * 4f, 1f) > 0.48f ? 1f : 0.14f) : 0.9f
                : Mathf.Lerp(1f, 0.28f, t);
            ring.startColor = ring.endColor = new Color(color.r, color.g, color.b, alpha);
            DrawRing(ring, radius);
            yield return null;
        }
        if (castActive == null || castActive())
        {
            DrawRing(ring, to);
            yield return null;
        }
        Destroy(gameObject);
    }

    private static void DrawRing(LineRenderer ring, float radius)
    {
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
    }

    private IEnumerator EggFall(SpriteRenderer renderer, Vector3 start, Vector3 impact, float delay, Action onImpact,
        Func<bool> castActive, EagleSoundEffects sounds)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (!castActive())
        {
            Destroy(gameObject);
            yield break;
        }

        renderer.enabled = true;
        transform.localScale = Vector3.one * (1.22f * VisualScale);
        AudioSource fallAudio = sounds != null ? sounds.StartEggFall(gameObject) : null;

        for (float elapsed = 0f; elapsed < EggFlightTime && castActive(); elapsed += Time.deltaTime)
        {
            if (fallAudio != null)
                fallAudio.pitch = Time.timeScale;

            float t = elapsed / EggFlightTime;
            Vector3 drop = Vector3.Lerp(start, impact, t);
            drop.y = Mathf.Lerp(start.y, impact.y, t * t);
            transform.position = drop;
            billboardRoll = -23f - t * 8f;
            yield return null;
        }

        if (castActive())
        {
            if (sounds != null)
                sounds.PlayEggCrack();
            Puffs(impact, 5, 0.65f, new Color(1f, 0.90f, 0.63f), 0.34f, 0.75f);
            Ring(impact, 0.15f * VisualScale, 1.30f * VisualScale, 0.28f, Gold, 0.07f);
            onImpact?.Invoke();
        }
        Destroy(gameObject);
    }

    private IEnumerator CloudAnimation(float radius, float duration, bool stronger, Color tint, Func<bool> castActive)
    {
        int count = stronger ? 14 : 8;
        cloudPuffs = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            GameObject puff = new GameObject("Venom Puff");
            puff.transform.SetParent(transform, false);
            cloudPuffs[i] = puff.AddComponent<SpriteRenderer>();
            cloudPuffs[i].sprite = CloudSprite();
            cloudPuffs[i].sortingOrder = 3;
            cloudPuffs[i].sharedMaterial = OverlayMaterial;
        }
        LineRenderer boundary = MakeRing(stronger ? 0.10f : 0.065f);
        DrawRing(boundary, radius);

        for (float elapsed = 0f; elapsed < duration && castActive(); elapsed += Time.deltaTime)
        {
            float fade = Mathf.Clamp01((duration - elapsed) * 3f);
            float swell = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(elapsed * 3f));
            boundary.startColor = boundary.endColor = new Color(tint.r, tint.g, tint.b, fade * 0.64f);
            cloudRoll = elapsed * 8f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.39996f + elapsed * (i % 2 == 0 ? 0.18f : -0.13f);
                float offset = Mathf.Sqrt((i + 0.5f) / count) * radius * 0.76f;
                Transform puff = cloudPuffs[i].transform;
                puff.localPosition = new Vector3(Mathf.Cos(angle) * offset, 0.42f + 0.29f * (i % 3), Mathf.Sin(angle) * offset);
                float scale = radius * (stronger ? 0.86f : 0.72f) * VisualScale
                    * swell * (1f + 0.07f * Mathf.Sin(elapsed * 4f + i));
                puff.localScale = new Vector3(scale, scale * 0.71f, 1f);
                cloudPuffs[i].color = new Color(tint.r, tint.g, tint.b, fade * (stronger ? 0.60f : 0.43f));
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    private static Sprite SlashSprite()
    {
        if (slashSprite == null) slashSprite = DrawSprite("Claw and Fang", 64, (x, y) =>
        {
            float taper = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));
            float middle = 0.30f * (1f - x * x);
            float distance = Mathf.Abs(y - middle);
            float alpha = Mathf.Clamp01((0.23f * taper - distance) * 13f) * Mathf.Clamp01((0.97f - Mathf.Abs(x)) * 22f);
            float edge = Mathf.Lerp(0.52f, 1f, Mathf.Clamp01(1f - distance * 4f));
            return new Color(1f, edge, edge, alpha);
        });
        return slashSprite;
    }

    private static Sprite EggSprite()
    {
        if (eggSprite == null) eggSprite = DrawSprite("Ivory Egg", 80, (x, y) =>
        {
            float width = Mathf.Lerp(0.78f, 0.54f, (y + 1f) * 0.5f);
            float body = Mathf.Sqrt(x * x / (width * width) + y * y / 0.84f);
            float shade = Mathf.Clamp01(1f - Mathf.Abs(x + 0.25f) * 0.9f + y * 0.09f);
            Color shell = Color.Lerp(new Color(0.65f, 0.42f, 0.23f), new Color(1f, 0.97f, 0.78f), shade);
            float glint = Mathf.Clamp01(1f - new Vector2((x + 0.22f) * 5f, (y - 0.30f) * 3.1f).magnitude);
            shell = Color.Lerp(shell, Color.white, glint * 0.74f);
            shell.a = Mathf.Clamp01((1f - body) * 28f);
            return shell;
        });
        return eggSprite;
    }

    private static Sprite CloudSprite()
    {
        if (cloudSprite == null) cloudSprite = DrawSprite("Cloud Puff", 72, (x, y) =>
        {
            float left = SoftPuff(x + 0.42f, y + 0.03f, 0.50f);
            float right = SoftPuff(x - 0.40f, y + 0.17f, 0.52f);
            float top = SoftPuff(x - 0.04f, y - 0.29f, 0.56f);
            float bottom = SoftPuff(x + 0.07f, y + 0.28f, 0.57f);
            float alpha = 1f - (1f - left) * (1f - right) * (1f - top) * (1f - bottom);
            float shade = Mathf.Clamp01(0.68f + 0.28f * y + top * 0.17f);
            return new Color(shade, shade, shade, alpha);
        });
        return cloudSprite;
    }

    private static float SoftPuff(float x, float y, float radius)
    {
        float d = Mathf.Sqrt(x * x + y * y) / radius;
        return 0.81f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 1f, d)));
    }

    private static Sprite DrawSprite(string spriteName, int size, Func<float, float, Color> draw)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = draw(2f * x / (size - 1) - 1f, 2f * y / (size - 1) - 1f);

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
    }
}
