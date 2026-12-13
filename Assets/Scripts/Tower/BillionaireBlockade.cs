using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class BillionaireBlockade : MonoBehaviour
{
    private static BillionaireBlockade active;
    private static int cooldownScene = -1;
    private static float nextDeployAt;

    private Vector3[] centers;
    private float radius;
    private float expiresAt;
    private TowerPlacementController forcedSale;

    public static bool Blocks(Scene scene, Vector3 point, float footprintRadius)
    {
        return active != null && active.gameObject.scene == scene && active.Overlaps(point, footprintRadius);
    }

    public static bool TryDeploy(JungleLevelMap map, float radius, float duration,
        float cooldown, Sprite bodyguardSprite, bool empowered = false)
    {
        Scene scene = map.gameObject.scene;
        if (bodyguardSprite == null || active != null ||
            (scene.handle == cooldownScene && Time.time < nextDeployAt))
            return false;

        TowerPlacementController placement = null;
        if (empowered)
        {
            foreach (TowerPlacementController controller in FindObjectsByType<TowerPlacementController>(FindObjectsSortMode.None))
            {
                if (controller.gameObject.scene != scene) continue;
                placement = controller;
                break;
            }

            if (placement == null)
                return false;
        }

        Tower[] towers = FindObjectsByType<Tower>(FindObjectsSortMode.None);
        Vector3[] centers = FindCenters(map, radius, towers, empowered);
        if (centers == null)
            return false;

        GameObject zone = new GameObject("Billionaire Bodyguard Blockade");
        SceneManager.MoveGameObjectToScene(zone, scene);
        active = zone.AddComponent<BillionaireBlockade>();
        active.centers = centers;
        active.radius = radius;
        active.expiresAt = Time.time + duration;
        active.forcedSale = placement;
        cooldownScene = scene.handle;
        nextDeployAt = active.expiresAt + cooldown;

        foreach (Vector3 center in centers)
            active.SpawnBodyguards(center, bodyguardSprite);

        foreach (Tower tower in towers)
        {
            if (tower.IsBlockaded && tower.TryGetComponent(out TowerAbilityRuntime abilities))
                abilities.Interrupt();
        }
        return true;
    }

    private bool Overlaps(Vector3 point, float footprintRadius)
    {
        float combinedRadius = radius + footprintRadius;
        foreach (Vector3 center in centers)
        {
            if (GroundDistanceSquared(center, point) < combinedRadius * combinedRadius)
                return true;
        }
        return false;
    }

    private static Vector3[] FindCenters(JungleLevelMap map, float radius, Tower[] towers, bool empowered)
    {
        Vector3 mapCenter = map.transform.position;
        const float centralTowerSearchRadius = 9f;
        var candidates = new List<Vector3>();
        foreach (Tower tower in towers)
        {
            if (!tower.isActiveAndEnabled || tower.gameObject.scene != map.gameObject.scene ||
                GroundDistanceSquared(mapCenter, tower.transform.position) > centralTowerSearchRadius * centralTowerSearchRadius ||
                !map.TryGetOpenGround(tower.transform.position, radius, out Vector3 ground))
                continue;

            candidates.Add(ground);
        }

        candidates.Sort((a, b) => GroundDistanceSquared(mapCenter, a).CompareTo(GroundDistanceSquared(mapCenter, b)));
        if (!empowered && candidates.Count > 0)
            return new[] { candidates[0] };

        if (map.TryGetOpenGround(mapCenter, radius, out Vector3 middle))
        {
            if (!empowered)
                return new[] { middle };

            candidates.Add(middle);
        }

        float searchRadius = 0.5f * Mathf.Max(map.transform.lossyScale.x, map.transform.lossyScale.z);
        for (float distance = 1.5f; distance <= searchRadius; distance += 1.5f)
        {
            int samples = Mathf.CeilToInt(distance * Mathf.PI);
            for (int i = 0; i < samples; i++)
            {
                float angle = i * Mathf.PI * 2f / samples;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (!map.TryGetOpenGround(mapCenter + offset, radius, out Vector3 ground))
                    continue;

                if (!empowered)
                    return new[] { ground };

                candidates.Add(ground);
            }
        }

        float separationSquared = 4f * radius * radius;
        for (int i = 0; i < candidates.Count; i++)
        {
            for (int j = i + 1; j < candidates.Count; j++)
            {
                if (GroundDistanceSquared(candidates[i], candidates[j]) >= separationSquared)
                    return new[] { candidates[i], candidates[j] };
            }
        }
        return null;
    }

    private void SpawnBodyguards(Vector3 center, Sprite sprite)
    {
        const int count = 3;
        Camera camera = Camera.main;
        Quaternion facing = camera != null ? camera.transform.rotation : Quaternion.Euler(90f, 0f, 0f);
        float scale = 3.1f / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        float footY = sprite.bounds.min.y + sprite.bounds.size.y * 0.0029f;
        Vector3 footOffset = facing * Vector3.up * (footY * scale);
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            GameObject guard = new GameObject("Blockade Bodyguard");
            guard.transform.SetParent(transform, false);
            guard.transform.SetPositionAndRotation(center + new Vector3(Mathf.Cos(angle) * radius * 0.68f, 0.18f,
                Mathf.Sin(angle) * radius * 0.68f) - footOffset, facing);
            guard.transform.localScale = Vector3.one * scale;
            SpriteRenderer art = guard.AddComponent<SpriteRenderer>();
            art.sprite = sprite;
            art.flipX = i == 1;
            art.sortingOrder = 7;
        }
    }

    private void Update()
    {
        if (Time.time < expiresAt)
            return;

        if (forcedSale != null)
        {
            foreach (Tower tower in FindObjectsByType<Tower>(FindObjectsSortMode.None))
            {
                if (tower.IsBlockaded)
                    forcedSale.SellTower(tower, forcedByBodyguards: true);
            }
        }

        active = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (active == this)
            active = null;
    }

    private static float GroundDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
