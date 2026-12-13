using System.Collections;
using UnityEngine;

public sealed class TowerNetVisual : MonoBehaviour
{
    private static Sprite netSprite;
    private Tower reservedTower;

    public static Sprite NetSprite
    {
        get
        {
            if (netSprite == null) netSprite = DrawNetSprite();
            return netSprite;
        }
    }

    public static bool TryThrow(Vector3 start, Tower target, float disableDuration, bool redirectsAttacks = false)
    {
        if (target == null || !target.CanReceiveNet) return false;

        GameObject net = new GameObject("Thrown Poacher Net");
        net.transform.position = start;
        TowerNetVisual effect = net.AddComponent<TowerNetVisual>();
        if (!target.TryReserveNet(effect))
        {
            Destroy(net);
            return false;
        }
        effect.reservedTower = target;

        SpriteRenderer renderer = net.AddComponent<SpriteRenderer>();
        renderer.sprite = NetSprite;
        renderer.sharedMaterial = TowerCombatEffects.OverlayMaterial;
        renderer.sortingOrder = 12;
        effect.StartCoroutine(effect.Fly(start, target, disableDuration, redirectsAttacks));
        return true;
    }

    private IEnumerator Fly(Vector3 start, Tower target, float disableDuration, bool redirectsAttacks)
    {
        if (target == null)
        {
            Destroy(gameObject);
            yield break;
        }

        TowerSpriteAnimation towerArt = target.GetComponent<TowerSpriteAnimation>();
        Vector3 destination = towerArt != null ? towerArt.NetCenter : target.transform.position;
        float flightTime = Mathf.Clamp(Vector3.Distance(start, destination) / 18f, 0.30f, 1.45f);
        for (float elapsed = 0f; elapsed < flightTime; elapsed += Time.deltaTime)
        {
            if (target == null || !target.isActiveAndEnabled)
            {
                Destroy(gameObject);
                yield break;
            }

            destination = towerArt != null ? towerArt.NetCenter : target.transform.position;
            Camera view = Camera.main;
            Quaternion rotation = view != null ? view.transform.rotation : Quaternion.identity;
            float travel = elapsed / flightTime;
            transform.position = Vector3.Lerp(start, destination, travel) +
                rotation * Vector3.up * (Mathf.Sin(travel * Mathf.PI) * 0.85f);
            transform.rotation = rotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(-85f, 12f, travel));
            float open = Mathf.SmoothStep(0f, 1f, travel);
            transform.localScale = new Vector3(Mathf.Lerp(0.35f, 1.9f, open), Mathf.Lerp(0.55f, 1.6f, open), 1f);
            yield return null;
        }

        if (target != null)
            target.LandNet(this, disableDuration, redirectsAttacks);

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (reservedTower != null)
            reservedTower.ReleaseNet(this);
    }

    private static Sprite DrawNetSprite()
    {
        const int size = 128;
        const float spacing = 0.27f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Woven Poacher Net",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = 2f * x / (size - 1) - 1f;
                float v = 2f * y / (size - 1) - 1f;
                float edge = new Vector2(u * 1.02f, v * 1.08f).magnitude;
                float a = WeaveDistance(u + v, spacing);
                float b = WeaveDistance(u - v, spacing);
                float mesh = Mathf.Min(a, b);
                float ropeDistance = edge <= 0.94f ? Mathf.Min(mesh, Mathf.Abs(edge - 0.92f)) : Mathf.Abs(edge - 0.92f);
                float knot = Mathf.Clamp01((0.038f - new Vector2(a, b).magnitude) * 45f);
                float alpha = Mathf.Max(knot * Mathf.Clamp01((0.92f - edge) * 90f),
                    Mathf.Clamp01((0.038f - ropeDistance) * 58f));
                float light = Mathf.Max(knot, Mathf.Clamp01((0.020f - ropeDistance) * 70f));
                Color color = Color.Lerp(new Color(0.26f, 0.12f, 0.05f), new Color(0.97f, 0.81f, 0.49f), light);
                color.a = alpha;
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            size, 0, SpriteMeshType.FullRect);
    }

    private static float WeaveDistance(float position, float spacing)
    {
        return Mathf.Abs(Mathf.Repeat(position + spacing * 0.5f, spacing) - spacing * 0.5f);
    }
}
