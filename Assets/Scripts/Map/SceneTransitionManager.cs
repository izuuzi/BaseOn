using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Điều phối quy trình chuyển Scene bất đồng bộ kèm màn hình Loading có thanh tiến độ & tên khu vực:
/// 1. Khóa điều khiển, hủy hành động dở (Dash/Cast) và bật miễn sát thương cho Player.
/// 2. Fade-in LoadingScreenUI hiển thị tên khu vực lấy từ MapCatalog.
/// 3. LoadSceneAsync sang map đích và cập nhật thanh tiến độ mượt.
/// 4. Đợi GameSession spawn Player + Camera snap đúng vị trí, rồi mới mở khóa điều khiển và Fade-out Loading.
/// </summary>
public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [Header("Timing")]
    [SerializeField] private float minLoadingDisplaySeconds = 0.35f;
    [SerializeField] private float progressSmoothSpeed = 4.5f;

    private bool _isTransitioning;

    public bool IsTransitioning => _isTransitioning;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    public bool TryTeleport(string targetSceneName, string targetSpawnId)
    {
        if (_isTransitioning)
            return false;

        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogWarning("[SceneTransitionManager] targetSceneName đang để trống.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.LogError(
                $"[SceneTransitionManager] Scene '{targetSceneName}' chưa được thêm vào File > Build Profiles / Build Settings!");
            return false;
        }

        StartCoroutine(TransitionRoutine(targetSceneName, targetSpawnId));
        return true;
    }

    private IEnumerator TransitionRoutine(string targetSceneName, string targetSpawnId)
    {
        _isTransitioning = true;

        GameSession session = GameSession.EnsureInitialized();
        LockActivePlayerForTransition(true);
        session.PrepareTransition(targetSpawnId);

        MapCatalog catalog = session.Catalog;
        string areaTitle = catalog != null ? catalog.GetDisplayName(targetSceneName) : targetSceneName;
        string areaSubtitle = catalog != null ? catalog.GetSubtitle(targetSceneName) : string.Empty;

        LoadingScreenUI loadingUi = LoadingScreenUI.EnsureExists(session.transform);
        if (loadingUi != null)
        {
            yield return loadingUi.ShowRoutine(areaTitle, areaSubtitle);
        }

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Single);
        if (loadOp == null)
        {
            Debug.LogError($"[SceneTransitionManager] Không thể LoadSceneAsync('{targetSceneName}').");
            session.CancelPendingTransition();
            LockActivePlayerForTransition(false);
            if (loadingUi != null) yield return loadingUi.HideRoutine();
            _isTransitioning = false;
            yield break;
        }

        loadOp.allowSceneActivation = false;
        float elapsed = 0f;
        float visualProgress = 0f;

        while (!loadOp.isDone)
        {
            elapsed += Time.unscaledDeltaTime;

            // Unity giữ loadOp.progress ở 0.9 cho tới khi allowSceneActivation = true
            float rawNormalized = Mathf.Clamp01(loadOp.progress / 0.9f);
            float timeGate = minLoadingDisplaySeconds > 0.001f
                ? Mathf.Clamp01(elapsed / minLoadingDisplaySeconds)
                : 1f;
            float targetProgress = Mathf.Min(rawNormalized, timeGate);

            visualProgress = Mathf.MoveTowards(visualProgress, targetProgress, progressSmoothSpeed * Time.unscaledDeltaTime);

            if (loadingUi != null)
            {
                loadingUi.SetProgress(visualProgress);
            }

            if (loadOp.progress >= 0.9f && elapsed >= minLoadingDisplaySeconds && visualProgress >= 0.99f)
            {
                if (loadingUi != null) loadingUi.SetProgress(1f);
                loadOp.allowSceneActivation = true;
            }

            yield return null;
        }

        // Chờ 1 frame để Start() của CameraController2D, SkillBarUI và PlayerStatusHUD hoàn tất liên kết
        yield return null;

        LockActivePlayerForTransition(false);

        if (loadingUi != null)
        {
            yield return loadingUi.HideRoutine();
        }

        _isTransitioning = false;
    }

    private static void LockActivePlayerForTransition(bool locked)
    {
        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        if (locked)
        {
            player.CancelDash();
            PlayerCombat combat = player.GetComponent<PlayerCombat>();
            if (combat != null)
            {
                combat.CancelActiveAction();
            }
        }

        player.SetExternalInputLock(locked);

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.SetInvulnerable(locked);
        }
    }
}
