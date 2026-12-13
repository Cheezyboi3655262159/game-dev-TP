using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Splines;

/// <summary>
/// Makes an enemy walk along a spline from start to end at the speed given by EnemyStats.
/// Slows applied to the enemy slow its walking automatically (it uses EnemyStats.CurrentMoveSpeed).
/// It also keeps EnemyStats.PathProgress updated, so towers' First/Last targeting works.
/// When the enemy reaches the end of the spline it is removed and EnemyReachedEnd is fired.
/// </summary>
[RequireComponent(typeof(EnemyStats))]
public class EnemyPathFollower : MonoBehaviour
{
    /// <summary>
    /// Fired when any enemy reaches the end of its path (just before it is destroyed).
    /// A lives/health-of-the-base script can subscribe to this and subtract enemy.LivesDamage.
    /// </summary>
    public static event Action<EnemyStats> EnemyReachedEnd;

    [Header("Path")]
    [Tooltip("The Spline Container to walk along (it uses the first spline in it). " +
             "A prefab can't hold a scene object, so for spawned enemies, a spawner should call SetPath().")]
    [SerializeField] private SplineContainer splineContainer;

    [Header("Position")]
    [Tooltip("Offset from the spline, e.g. (0, 0.5, 0) to walk half a unit above it.")]
    [SerializeField] private Vector3 positionOffset = Vector3.zero;

    [Header("Rotation")]
    [Tooltip("If ticked, the enemy turns to face the direction it is walking (left/right only). " +
             "Leave off if a billboard script controls the rotation.")]
    [SerializeField] private bool rotateToFaceDirection = false;

    [Header("Events")]
    [Tooltip("Invoked when this enemy reaches the end of the path.")]
    [SerializeField] private UnityEvent onReachedEnd;

    [Header("Runtime (for watching in Play Mode)")]
    [Tooltip("Read-only: how far along the path this enemy is, from 0 (start) to 1 (end).")]
    [SerializeField, Range(0f, 1f)] private float pathPosition;

    private EnemyStats stats;
    private float t;                 // position along the spline, 0 to 1
    private float distanceTravelled; // world units walked so far (used for PathProgress)
    private float pathLength;
    private bool reachedEnd;
    private bool started;
    private float startingDistance;

    private void Awake()
    {
        stats = GetComponent<EnemyStats>();
    }

    private void Start()
    {
        started = true;
        ResetToStart();
    }

    /// <summary>
    /// Gives this enemy a path to follow and puts it at the start. Call it right after spawning
    /// (a spawner script will do this).
    /// </summary>
    public void SetPath(SplineContainer container, float distanceFromStart = 0f)
    {
        splineContainer = container;
        startingDistance = distanceFromStart;

        if (started)
            ResetToStart();
    }

    private void ResetToStart()
    {
        t = 0f;
        distanceTravelled = 0f;
        reachedEnd = false;
        pathPosition = 0f;
        stats.PathProgress = 0f;
        pathLength = 0f;

        if (!HasValidPath())
            return;

        pathLength = splineContainer.CalculateLength();
        distanceTravelled = Mathf.Clamp(startingDistance, 0f, pathLength);
        t = pathLength > 0f ? distanceTravelled / pathLength : 0f;
        pathPosition = t;
        stats.PathProgress = distanceTravelled;
        transform.position = EvaluateWorldPosition(t) + positionOffset;
    }

    private void Update()
    {
        if (stats.IsDead || reachedEnd || pathLength <= 0f || !HasValidPath())
            return;

        // CurrentMoveSpeed already includes any slow on this enemy.
        float distanceThisFrame = stats.CurrentMoveSpeed * Time.deltaTime;
        if (distanceThisFrame <= 0f)
            return;

        // The spline's normalized parameter is based on distance along the whole route.
        distanceTravelled = Mathf.Min(pathLength, distanceTravelled + distanceThisFrame);
        t = distanceTravelled / pathLength;

        if (t >= 1f)
        {
            t = 1f;
            transform.position = EvaluateWorldPosition(1f) + positionOffset;
            ReachEnd();
            return;
        }

        transform.position = EvaluateWorldPosition(t) + positionOffset;

        if (rotateToFaceDirection)
            FaceDirection(EvaluateWorldTangent(t));

        pathPosition = t;
        stats.PathProgress = distanceTravelled;
    }

    private void ReachEnd()
    {
        reachedEnd = true;
        pathPosition = 1f;

        // Leave the target list straight away so towers stop shooting at it.
        EnemyStats.Active.Remove(stats);

        EnemyReachedEnd?.Invoke(stats);
        onReachedEnd?.Invoke();

        Destroy(gameObject);
    }

    private void FaceDirection(Vector3 worldTangent)
    {
        worldTangent.y = 0f;
        if (worldTangent.sqrMagnitude < 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(worldTangent.normalized, Vector3.up);
    }

    /// <summary>Estimates where the enemy will be if it keeps walking at its current speed.</summary>
    public Vector3 PredictPosition(float secondsAhead)
    {
        if (!started || reachedEnd || pathLength <= 0f || !HasValidPath() || secondsAhead <= 0f || stats.CurrentMoveSpeed <= 0f)
            return transform.position;

        float predictedT = Mathf.Clamp01((distanceTravelled + stats.CurrentMoveSpeed * secondsAhead) / pathLength);
        return EvaluateWorldPosition(predictedT) + positionOffset;
    }

    private Vector3 EvaluateWorldTangent(float splineT)
    {
        return splineContainer.EvaluateTangent(splineT);
    }

    private Vector3 EvaluateWorldPosition(float splineT)
    {
        return splineContainer.EvaluatePosition(splineT);
    }

    private bool HasValidPath()
    {
        if (splineContainer == null)
            return false;

        Spline spline = splineContainer.Spline;
        return spline != null && spline.Count >= 2;
    }
}
