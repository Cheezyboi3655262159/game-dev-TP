using UnityEngine;
using UnityEngine.Splines;

[RequireComponent(typeof(BoxCollider), typeof(MeshRenderer))]
public sealed class JungleLevelMap : MonoBehaviour
{
    [SerializeField] private Texture2D artwork;
    [SerializeField] private Camera viewCamera;
    [SerializeField] private EnemyWaveSpawner spawner;
    [SerializeField, Min(0f)] private float hintDuration = 10f;
    [SerializeField, Min(1)] private int hintTrips = 3;
    [SerializeField, Min(0f)] private float roadHalfWidth = 1.9f;
    [SerializeField] private bool hasClearedBushes;
    [SerializeField] private JungleSceneryLayout sceneryLayout;

    private Sprite mapSprite;
    private GameObject mapVisual;
    private LineRenderer arrow;
    private LineRenderer arrowOutline;
    private float hintElapsed;
    private bool hintFinished;
    private Vector2[] roadCenterline;

    private void Awake()
    {
        if (artwork == null || viewCamera == null) return;

        BoxCollider floor = GetComponent<BoxCollider>();
        float floorY = floor.bounds.max.y;
        Vector3 center = viewCamera.transform.position;
        center.y = floorY;
        float viewHeight = HeightAt(floorY);
        float aspect = artwork.width / (float)artwork.height;

        // This level has a fixed overhead camera. The art, collider, and authored spline
        // use the same framing even if the Game view changes aspect ratio.
        viewCamera.aspect = aspect;
        transform.rotation = Quaternion.LookRotation(viewCamera.transform.up, Vector3.up);
        transform.position = center - Vector3.up * 0.5f;
        transform.localScale = new Vector3(viewHeight * aspect, 1f, viewHeight);
        floor.center = Vector3.zero;
        floor.size = Vector3.one;
        GetComponent<MeshRenderer>().enabled = false;

        const float artLift = 0.016f;
        mapVisual = new GameObject("Jungle Map Artwork");
        mapVisual.transform.SetPositionAndRotation(center + Vector3.up * artLift, viewCamera.transform.rotation);
        mapSprite = Sprite.Create(artwork, new Rect(0f, 0f, artwork.width, artwork.height),
            Vector2.one * 0.5f, artwork.height / HeightAt(floorY + artLift), 0, SpriteMeshType.FullRect);
        SpriteRenderer renderer = mapVisual.AddComponent<SpriteRenderer>();
        renderer.sprite = mapSprite;
        renderer.sortingOrder = -100;

        arrowOutline = CreateArrowLine("Route Arrow Outline", 0.47f, 8);
        arrow = CreateArrowLine("Route Arrow", 0.29f, 9);
        CacheRoadCenterline();
    }

    private void CacheRoadCenterline()
    {
        SplineContainer path = spawner != null ? spawner.EnemyPath : null;
        if (path == null || path.Spline == null || path.Spline.Count < 2) return;

        const int segments = 256;
        roadCenterline = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            Vector3 point = path.EvaluatePosition(i / (float)segments);
            roadCenterline[i] = new Vector2(point.x, point.z);
        }
    }

    public bool IsOnRoad(Vector3 position, float clearance = 0f)
    {
        if (roadCenterline == null || roadHalfWidth <= 0f) return false;

        Vector2 point = new Vector2(position.x, position.z);
        float width = roadHalfWidth + Mathf.Max(0f, clearance);
        float widthSquared = width * width;
        for (int i = 1; i < roadCenterline.Length; i++)
        {
            Vector2 start = roadCenterline[i - 1];
            Vector2 segment = roadCenterline[i] - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared <= 0f) continue;

            float along = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
            if ((point - (start + segment * along)).sqrMagnitude <= widthSquared)
                return true;
        }

        return false;
    }

    public bool IsOnScenery(Vector3 position)
    {
        if (mapVisual == null || mapSprite == null) return false;

        Vector3 local = mapVisual.transform.InverseTransformPoint(position);
        Vector3 size = mapSprite.bounds.size;
        Vector2 artworkPixel = new Vector2(
            (local.x / size.x + 0.5f) * artwork.width,
            (0.5f - local.y / size.y) * artwork.height);
        return JunglePlacementScenery.IsBlocked(artworkPixel, hasClearedBushes, sceneryLayout);
    }

    public bool TryGetOpenGround(Vector3 worldPoint, float edgeMargin, out Vector3 ground)
    {
        ground = worldPoint;
        if (mapVisual == null || mapSprite == null)
            return false;

        ground.y = mapVisual.transform.position.y;
        Vector3 local = mapVisual.transform.InverseTransformPoint(ground);
        Vector3 extents = mapSprite.bounds.extents;
        return Mathf.Abs(local.x) + edgeMargin <= extents.x &&
            Mathf.Abs(local.y) + edgeMargin <= extents.y &&
            !IsOnRoad(ground, edgeMargin) && !IsOnScenery(ground);
    }

    private float HeightAt(float y)
    {
        return viewCamera.orthographic
            ? 2f * viewCamera.orthographicSize
            : 2f * (viewCamera.transform.position.y - y) * Mathf.Tan(viewCamera.fieldOfView * Mathf.Deg2Rad * 0.5f);
    }

    private LineRenderer CreateArrowLine(string objectName, float width, int sortingOrder)
    {
        GameObject lineObject = new GameObject(objectName);
        lineObject.transform.SetParent(mapVisual.transform, false);
        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.positionCount = 3;
        line.numCornerVertices = 4;
        line.numCapVertices = 4;
        line.startWidth = line.endWidth = width;
        line.sortingOrder = sortingOrder;
        line.sharedMaterial = TowerCombatEffects.OverlayMaterial;
        line.enabled = false;
        return line;
    }

    private void Update()
    {
        if (hintFinished || arrow == null || spawner == null) return;
        if (!spawner.IsPreparing || hintDuration <= 0f)
        {
            if (hintElapsed > 0f) HideHint();
            return;
        }

        SplineContainer path = spawner.EnemyPath;
        if (path == null || path.Spline == null || path.Spline.Count < 2) return;

        hintElapsed += Time.deltaTime;
        float timerProgress = hintElapsed / hintDuration;
        if (timerProgress >= 1f)
        {
            HideHint();
            return;
        }

        float progress = Mathf.Repeat(timerProgress * Mathf.Max(1, hintTrips), 1f);
        Vector3 point = path.transform.TransformPoint(SplineUtility.EvaluatePosition(path.Spline, progress));
        Vector3 tangent = path.transform.TransformVector(SplineUtility.EvaluateTangent(path.Spline, progress));
        tangent.y = 0f;
        if (tangent.sqrMagnitude < 0.0001f) return;
        tangent.Normalize();
        point += Vector3.up * 0.18f;
        Vector3 side = Vector3.Cross(Vector3.up, tangent);
        Vector3 tip = point + tangent * 0.42f;
        Vector3 shoulders = point - tangent * 0.42f;
        Vector3 wing = side * 0.64f;
        float alpha = Mathf.Clamp01(Mathf.Min(1f - progress, 1f - timerProgress) * 18f);
        DrawArrowhead(arrowOutline, shoulders - wing, tip, shoulders + wing, new Color(0.20f, 0.12f, 0.045f, alpha));
        DrawArrowhead(arrow, shoulders - wing, tip, shoulders + wing, new Color(1f, 0.87f, 0.28f, alpha));
    }

    private static void DrawArrowhead(LineRenderer line, Vector3 leftWing, Vector3 tip, Vector3 rightWing, Color color)
    {
        line.enabled = true;
        line.startColor = line.endColor = color;
        line.SetPosition(0, leftWing);
        line.SetPosition(1, tip);
        line.SetPosition(2, rightWing);
    }

    private void HideHint()
    {
        hintFinished = true;
        arrow.enabled = false;
        arrowOutline.enabled = false;
    }

    private void OnDestroy()
    {
        if (mapVisual != null) Destroy(mapVisual);
        if (mapSprite != null) Destroy(mapSprite);
    }
}
