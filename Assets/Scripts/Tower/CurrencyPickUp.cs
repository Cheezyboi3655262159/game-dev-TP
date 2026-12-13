using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// A piece of currency dropped by a farm. It is collected simply by moving the mouse cursor near it:
/// the money goes into PlayerMoney and the pickup disappears. If nobody collects it in time, it vanishes.
/// Put this on a small prefab (e.g. a yellow sphere with NO collider) that the farm spawns.
/// </summary>
public class CurrencyPickup : MonoBehaviour
{
    [Header("Collecting")]
    [Tooltip("How close the cursor must be to the pickup, measured in screen pixels, to collect it.")]
    [SerializeField, Min(1f)] private float collectRadiusPixels = 60f;

    [Tooltip("The camera used to work out where the cursor is. Leave empty to use the camera tagged 'MainCamera'.")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("Seconds before uncollected currency disappears. 0 = it never disappears.")]
    [SerializeField, Min(0f)] private float lifetime = 12f;

    [Header("Drop Animation")]
    [Tooltip("Seconds the pickup takes to hop from the farm to where it lands.")]
    [SerializeField, Min(0.05f)] private float dropTime = 0.4f;

    [Tooltip("How high the pickup hops on the way down.")]
    [SerializeField, Min(0f)] private float arcHeight = 0.8f;

    [Header("Pickup Audio")]
    [SerializeField] private AudioClip collectSound;
    [SerializeField, Range(0f, 1f)] private float collectVolume = 0.6f;

    [Header("Events")]
    [Tooltip("Invoked when the pickup is collected, with its value. Hook a sound or an effect here.")]
    [SerializeField] private UnityEvent<int> onCollected;

    [Header("Runtime (set by the farm)")]
    [Tooltip("Read-only: how much money this pickup is worth. The farm sets it when it spawns the pickup.")]
    [SerializeField] private int value = 1;

    public int Value => value;

    private const float EnemyCoinCollectDelay = 0.6f;
    private const float CollectSoundInterval = 0.06f;
    private static readonly HashSet<CurrencyPickup> pendingEnemyCoins = new();
    private static AudioSource pickupAudio;
    private static float nextCollectSoundTime;
    private bool autoCollect;

    public static bool HasPendingEnemyCoins(Scene scene)
    {
        foreach (CurrencyPickup coin in pendingEnemyCoins)
        {
            if (coin != null && coin.gameObject.scene == scene)
                return true;
        }

        return false;
    }

    private Vector3 startPosition;
    private Vector3 landPosition;
    private float dropTimer;
    private bool dropping;
    private float age;
    private bool collected;
    private bool warnedNoCamera;

    /// <summary>Called by the farm right after spawning. Sets the worth and where the pickup lands.</summary>
    public void Initialize(int amount, Vector3 landingPosition, bool autoCollect = false)
    {
        this.autoCollect = autoCollect;
        if (autoCollect)
            pendingEnemyCoins.Add(this);

        value = Mathf.Max(1, amount);
        startPosition = transform.position;
        landPosition = landingPosition;
        dropTimer = 0f;
        dropping = true;
    }

    private void Update()
    {
        if (collected || Time.timeScale == 0f)
            return;

        age += Time.deltaTime;
        if (!autoCollect && lifetime > 0f && age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (dropping)
            UpdateDrop();

        if ((autoCollect && !dropping && age >= dropTime + EnemyCoinCollectDelay) || IsCursorNear())
            Collect();
    }

    // A little hop from the farm to the landing spot.
    private void UpdateDrop()
    {
        dropTimer += Time.deltaTime;
        float t = Mathf.Clamp01(dropTimer / dropTime);

        Vector3 position = Vector3.Lerp(startPosition, landPosition, t);
        position.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
        transform.position = position;

        if (t >= 1f)
            dropping = false;
    }

    private bool IsCursorNear()
    {
        Camera cam = GetCamera();
        if (cam == null)
            return false;

        Vector3 screenPoint = cam.WorldToScreenPoint(transform.position);
        if (screenPoint.z <= 0f)
            return false; // behind the camera

        Vector2 cursor = GetCursorScreenPosition();
        return Vector2.Distance(new Vector2(screenPoint.x, screenPoint.y), cursor) <= collectRadiusPixels;
    }

    private void Collect()
    {
        collected = true;
        if (autoCollect) pendingEnemyCoins.Remove(this);

        if (PlayerMoney.Instance != null)
        {
            PlayerMoney.Instance.Add(value);
            PlayCollectSound();
        }
        else
            Debug.LogWarning($"[CurrencyPickup] '{name}': no PlayerMoney in the scene - the money was lost.", this);

        onCollected?.Invoke(value);
        Destroy(gameObject);
    }

    private void PlayCollectSound()
    {
        if (collectSound == null || collectVolume <= 0f) return;

        if (pickupAudio == null || pickupAudio.gameObject.scene != gameObject.scene)
        {
            var emitter = new GameObject("Coin Pickup Audio");
            SceneManager.MoveGameObjectToScene(emitter, gameObject.scene);
            pickupAudio = emitter.AddComponent<AudioSource>();
            pickupAudio.playOnAwake = false;
            pickupAudio.spatialBlend = 0f;
            nextCollectSoundTime = 0f;
        }

        // Nearby coins often get collected together. One chime is enough to confirm the pickup.
        if (Time.unscaledTime < nextCollectSoundTime) return;
        pickupAudio.PlayOneShot(collectSound, collectVolume * MusicSettings.SoundVolume);
        nextCollectSoundTime = Time.unscaledTime + CollectSoundInterval;
    }

    private void OnDestroy()
    {
        if (autoCollect) pendingEnemyCoins.Remove(this);
    }

    private Camera GetCamera()
    {
        if (targetCamera != null)
            return targetCamera;

        targetCamera = Camera.main;

        if (targetCamera == null && !warnedNoCamera)
        {
            warnedNoCamera = true;
            Debug.LogWarning($"[CurrencyPickup] '{name}': no camera found. Tag your camera 'MainCamera' or assign one.", this);
        }

        return targetCamera;
    }

    // Works with the new Input System, the old Input Manager, or both.
    private static Vector2 GetCursorScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null)
            return UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }
}
