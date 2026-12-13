using UnityEngine;

/// <summary>
/// Looks straight down from the bottom of this object. If a collider on the 'Floor Layer'
/// is found directly underneath, the object is moved so its bottom sits on that floor.
/// If nothing is found directly below, the object is left where it is.
/// </summary>
public class SnapToFloor : MonoBehaviour
{
    [Header("Floor")]
    [Tooltip("Only colliders on these layers count as floor. Don't put this object itself on a floor layer.")]
    [SerializeField] private LayerMask floorLayer;

    [Tooltip("How far BELOW the bottom of the object to look for the floor (in world units). " +
             "If the floor is further away than this, nothing snaps.")]
    [SerializeField, Min(0f)] private float checkDistance = 2f;

    [Tooltip("The check starts this far ABOVE the bottom of the object, so it still works " +
             "when the object is slightly sunk into the floor.")]
    [SerializeField, Min(0f)] private float startHeightOffset = 0.1f;

    [Tooltip("Gap left between the bottom of the object and the floor. 0 = touching.")]
    [SerializeField] private float heightAboveFloor = 0f;

    [Header("When to snap")]
    [Tooltip("Snap once when the object starts.")]
    [SerializeField] private bool snapOnStart = true;

    [Tooltip("Keep snapping every frame (e.g. for a moving object that should stick to the floor). " +
             "Leave off for objects that should snap only once.")]
    [SerializeField] private bool snapContinuously = false;

    [Header("Bottom of the object")]
    [Tooltip("If ticked, the bottom is measured automatically from this object's colliders " +
             "(or its renderers if it has no colliders), including children.")]
    [SerializeField] private bool autoDetectBottom = true;

    [Tooltip("Only used when 'Auto Detect Bottom' is off, or nothing could be measured: " +
             "distance from the object's pivot DOWN to its bottom.")]
    [SerializeField] private float pivotToBottomDistance = 0f;

    [Header("Debug")]
    [Tooltip("Draws the downward check in the Scene view when this object is selected.")]
    [SerializeField] private bool drawGizmo = true;

    // Distance from the pivot (transform.position.y) down to the bottom of the object.
    // Measured once so it doesn't go stale while the object is being moved.
    private float bottomOffsetY;

    private readonly RaycastHit[] hits = new RaycastHit[8];

    private void Awake()
    {
        if (floorLayer.value == 0)
            Debug.LogWarning($"[SnapToFloor] '{name}': 'Floor Layer' is not set - nothing will snap.", this);

        CalculateBottom();
    }

    private void Start()
    {
        if (snapOnStart)
            SnapNow();
    }

    private void LateUpdate()
    {
        if (snapContinuously)
            SnapNow();
    }

    /// <summary>Re-measures the bottom of the object. Call this if its size changes at runtime.</summary>
    public void CalculateBottom()
    {
        bottomOffsetY = MeasureBottomOffset();
    }

    /// <summary>
    /// Checks directly below the bottom of the object and snaps to the floor if one is found.
    /// Returns true if it snapped, false if no floor was found.
    /// </summary>
    public bool SnapNow()
    {
        Vector3 origin = GetCheckOrigin(bottomOffsetY);
        float distance = startHeightOffset + checkDistance;

        int count = Physics.RaycastNonAlloc(
            origin, Vector3.down, hits, distance, floorLayer, QueryTriggerInteraction.Ignore);

        // Pick the closest hit that isn't part of this object itself.
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(transform))
                continue;

            if (hits[i].distance < bestDistance)
            {
                bestDistance = hits[i].distance;
                best = i;
            }
        }

        if (best < 0)
            return false; // Nothing directly below - leave the object where it is.

        Vector3 position = transform.position;
        position.y = hits[best].point.y + bottomOffsetY + heightAboveFloor;
        transform.position = position;

        return true;
    }

    // The point the check starts from: straight below the object's pivot, at its bottom (plus the small offset up).
    private Vector3 GetCheckOrigin(float offsetY)
    {
        Vector3 p = transform.position;
        return new Vector3(p.x, p.y - offsetY + startHeightOffset, p.z);
    }

    private float MeasureBottomOffset()
    {
        if (autoDetectBottom && TryGetBounds(out Bounds bounds))
            return transform.position.y - bounds.min.y;

        return pivotToBottomDistance;
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        // Colliders first (ignoring triggers and disabled ones).
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;

            if (!found) { bounds = c.bounds; found = true; }
            else bounds.Encapsulate(c.bounds);
        }

        if (found) return true;

        // No colliders: fall back to visible renderers (skipping particles/trails/lines).
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }

        return found;
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmo) return;

        float offset = Application.isPlaying ? bottomOffsetY : MeasureBottomOffset();
        Vector3 origin = GetCheckOrigin(offset);
        Vector3 end = origin + Vector3.down * (startHeightOffset + checkDistance);

        Gizmos.color = Color.green;
        Gizmos.DrawLine(origin, end);
        Gizmos.DrawWireSphere(origin, 0.05f);
        Gizmos.DrawWireSphere(end, 0.05f);
    }
}