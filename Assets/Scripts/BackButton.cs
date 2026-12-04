using System.Collections;
using UnityEngine;

/// <summary>
/// Enables one GameObject, then disables a GameObject after a delay.
/// The object to enable and the object to disable can be the same or different.
/// Put this script on an object that stays ACTIVE (a disabled object can't run the timer).
/// </summary>
public class EnableThenDisable : MonoBehaviour
{
    [Header("Objects")]
    [Tooltip("The object to switch ON. Leave empty to skip the enable step.")]
    [SerializeField] private GameObject objectToEnable;

    [Tooltip("The object to switch OFF afterwards. Can be the same object as 'Object To Enable'. " +
             "Leave empty to skip the disable step.")]
    [SerializeField] private GameObject objectToDisable;

    [Header("Timing")]
    [Tooltip("Seconds to wait before enabling 'Object To Enable'. 0 = immediately.")]
    [SerializeField, Min(0f)] private float delayBeforeEnable = 0f;

    [Tooltip("Seconds AFTER the enable step before 'Object To Disable' is switched off.")]
    [SerializeField, Min(0f)] private float delayBeforeDisable = 3f;

    [Header("Trigger")]
    [Tooltip("If ticked, the sequence starts automatically when this object becomes active. " +
             "If unticked, call Play() yourself (from a button, UnityEvent, or another script).")]
    [SerializeField] private bool playOnEnable = true;

    [Header("Debug")]
    [Tooltip("Writes a line to the Console when an object is enabled or disabled.")]
    [SerializeField] private bool logChanges = false;

    private Coroutine routine;

    private void OnEnable()
    {
        if (playOnEnable)
            Play();
    }

    private void OnDisable()
    {
        routine = null; // Unity stops coroutines on a disabled object automatically.
    }

    /// <summary>Starts the sequence. Calling it again restarts the timer.</summary>
    public void Play()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(Sequence());
    }

    /// <summary>Cancels a sequence that is still waiting. Anything already switched stays as it is.</summary>
    public void Cancel()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
    }

    private IEnumerator Sequence()
    {
        // 1) Wait, then enable.
        if (delayBeforeEnable > 0f)
            yield return new WaitForSeconds(delayBeforeEnable);

        if (objectToEnable != null)
        {
            objectToEnable.SetActive(true);

            if (logChanges)
                Debug.Log($"[EnableThenDisable] '{name}': enabled '{objectToEnable.name}'.", this);
        }

        // 2) Wait, then disable.
        if (delayBeforeDisable > 0f)
            yield return new WaitForSeconds(delayBeforeDisable);

        if (objectToDisable != null)
        {
            objectToDisable.SetActive(false);

            if (logChanges)
                Debug.Log($"[EnableThenDisable] '{name}': disabled '{objectToDisable.name}'.", this);
        }

        routine = null;
    }
}