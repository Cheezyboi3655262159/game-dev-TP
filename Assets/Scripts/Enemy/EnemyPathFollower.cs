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
    private bool reachedEnd;
    private bool started;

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
    public void SetPath(SplineContainer container)
    {
        splineContainer = container;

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

        if (!HasValidPath())
            return;

        transform.position = EvaluateWorldPosition(0f) + positionOffset;
    }

    private void Update()
    {
        if (reachedEnd || !HasValidPath())
            return;

        // CurrentMoveSpeed already includes any slow on this enemy.
        float distanceThisFrame = stats.CurrentMoveSpeed * Time.deltaTime;
        if (distanceThisFrame <= 0f)
            return;

        // How many world units one full step of 't' covers right now. Used to turn "units walked"
        // into a step along the spline, so the enemy moves at an even speed on curves too.
        Vector3 worldTangent = EvaluateWorldTangent(t);
        float unitsPerT = Mathf.Max(worldTangent.magnitude, 0.0001f);

        t += distanceThisFrame / unitsPerT;
        distanceTravelled += distanceThisFrame;

        if (t >= 1f)
        {
            t = 1f;
            transform.position = EvaluateWorldPosition(1f) + positionOffset;
            ReachEnd();
            return;
        }

        transform.position = EvaluateWorldPosition(t) + positionOffset;

        if (rotateToFaceDirection)
            FaceDirection(worldTangent);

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
        if (!started || reachedEnd || !HasValidPath() || secondsAhead <= 0f || stats.CurrentMoveSpeed <= 0f)
            return transform.position;

        int steps = Mathf.Clamp(Mathf.CeilToInt(secondsAhead / 0.05f), 1, 32);
        float distancePerStep = stats.CurrentMoveSpeed * secondsAhead / steps;
        float predictedT = t;
        for (int i = 0; i < steps && predictedT < 1f; i++)
        {
            float unitsPerT = Mathf.Max(EvaluateWorldTangent(predictedT).magnitude, 0.0001f);
            predictedT = Mathf.Min(1f, predictedT + distancePerStep / unitsPerT);
        }

        return EvaluateWorldPosition(predictedT) + positionOffset;
    }

    private Vector3 EvaluateWorldTangent(float splineT)
    {
        Vector3 local = SplineUtility.EvaluateTangent(splineContainer.Spline, splineT);
        return splineContainer.transform.TransformVector(local);
    }

    private Vector3 EvaluateWorldPosition(float splineT)
    {
        Vector3 local = SplineUtility.EvaluatePosition(splineContainer.Spline, splineT);
        return splineContainer.transform.TransformPoint(local);
    }

    private bool HasValidPath()
    {
        if (splineContainer == null)
            return false;

        Spline spline = splineContainer.Spline;
        return spline != null && spline.Count >= 2;
    }
}
