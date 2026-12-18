using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Quản lý phiên chơi xuyên suốt giữa các Scene (DontDestroyOnLoad):
/// - Tự động khởi tạo trước khi Scene đầu tiên load (hỗ trợ bấm Play test trực tiếp ở mọi Scene).
/// - Lưu trạng thái nhân vật đang chơi (K9/Wand, HP, MP, Level, EXP, ô Skill đang chọn) trước khi chuyển map.
/// - Spawn đúng Prefab nhân vật tại điểm SpawnPoint/Cổng đích khi Scene mới tải xong và nạp lại toàn bộ chỉ số.
/// </summary>
public class GameSession : MonoBehaviour
{
    public const string DefaultCatalogResourcePath = "MapCatalog";
    public const string DefaultLoadingPrefabResourcePath = "LoadingScreenCanvas";
    private const float DefaultPortalArrivedCooldown = 0.5f;

    [Serializable]
    public struct PlayerSnapshot
    {
        public bool hasData;
        public string characterId;
        public float currentHp;
        public float maxHp;
        public float currentMp;
        public int level;
        public float currentExp;
        public int selectedSkillSlot;
    }

    public static GameSession Instance { get; private set; }

    private MapCatalog _catalog;
    private PlayerSnapshot _snapshot;
    private bool _hasPendingTransition;
    private string _pendingSpawnId;
    private float _portalImmunityUntil;

    public MapCatalog Catalog
    {
        get
        {
            if (_catalog == null)
            {
                LoadCatalog();
            }
            return _catalog;
        }
    }

    public bool IsPortalOnCooldown => Time.unscaledTime < _portalImmunityUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapBeforeSceneLoad()
    {
        EnsureInitialized();
    }

    public static GameSession EnsureInitialized()
    {
        if (Instance != null)
            return Instance;

        GameObject root = new GameObject("[Core] GameSession");
        DontDestroyOnLoad(root);

        Instance = root.AddComponent<GameSession>();
        Instance.LoadCatalog();

        if (SceneTransitionManager.Instance == null)
        {
            root.AddComponent<SceneTransitionManager>();
        }

        LoadingScreenUI.EnsureExists(root.transform);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadCatalog();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void LoadCatalog()
    {
        _catalog = Resources.Load<MapCatalog>(DefaultCatalogResourcePath);
        if (_catalog == null)
        {
            _catalog = MapCatalog.CreateRuntimeFallback();
        }
    }

    /// <summary>
    /// Chụp toàn bộ trạng thái hiện tại của người chơi trước khi bắt đầu rời Scene.
    /// </summary>
    public void CaptureFromActivePlayer()
    {
        PlayerController activePlayer = FindAnyObjectByType<PlayerController>();
        if (activePlayer == null)
            return;

        PlayerHealth health = activePlayer.GetComponent<PlayerHealth>();
        PlayerStats stats = activePlayer.GetComponent<PlayerStats>();
        SkillBarUI skillBar = FindAnyObjectByType<SkillBarUI>();

        _snapshot = new PlayerSnapshot
        {
            hasData = true,
            characterId = ResolveCharacterId(activePlayer.gameObject),
            currentHp = health != null ? health.CurrentHp : 100f,
            maxHp = health != null ? health.MaxHp : 100f,
            currentMp = stats != null ? stats.CurrentMp : 100f,
            level = stats != null ? stats.Level : 1,
            currentExp = stats != null ? stats.CurrentExp : 0f,
            selectedSkillSlot = skillBar != null ? skillBar.SelectedSlotIndex : 0
        };
    }

    public void PrepareTransition(string targetSpawnId)
    {
        CaptureFromActivePlayer();
        _hasPendingTransition = true;
        _pendingSpawnId = targetSpawnId;
    }

    public void CancelPendingTransition()
    {
        _hasPendingTransition = false;
        _pendingSpawnId = null;
    }

    public void NotifyPortalArrived(float cooldownSeconds = DefaultPortalArrivedCooldown)
    {
        _portalImmunityUntil = Mathf.Max(_portalImmunityUntil, Time.unscaledTime + Mathf.Max(0.1f, cooldownSeconds));
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!_hasPendingTransition)
        {
            // Khởi động trực tiếp tại Scene trong Editor: ghi nhận nhân vật đặt sẵn nếu chưa có snapshot.
            if (!_snapshot.hasData)
            {
                CaptureFromActivePlayer();
            }
            return;
        }

        _hasPendingTransition = false;
        string requestedSpawnId = _pendingSpawnId;
        _pendingSpawnId = null;

        ResolveSpawnTransform(requestedSpawnId, out Vector3 spawnPos, out Vector2 facingDir);

        PlayerController spawnedPlayer = SpawnOrReuseScenePlayer(spawnPos);
        if (spawnedPlayer != null)
        {
            spawnedPlayer.SetFacingDirection(facingDir);

            // Khóa tạm trong lúc màn hình Loading chuẩn bị fade-out; SceneTransitionManager sẽ mở lại sau 1 frame.
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)
            {
                spawnedPlayer.SetExternalInputLock(true);
            }

            ApplySnapshotToPlayer(spawnedPlayer);
            BindSceneSystemsToPlayer(spawnedPlayer);
        }

        NotifyPortalArrived(DefaultPortalArrivedCooldown);
    }

    private PlayerController SpawnOrReuseScenePlayer(Vector3 spawnPos)
    {
        PlayerController[] scenePlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        PlayerController desiredPrefab = _snapshot.hasData ? Catalog.GetCharacterPrefab(_snapshot.characterId) : null;

        if (desiredPrefab != null)
        {
            // Tắt active ngay lập tức trước khi Destroy để các hệ thống Start/OnEnable khác không bind nhầm vào nhân vật mẫu của Scene.
            for (int i = 0; i < scenePlayers.Length; i++)
            {
                if (scenePlayers[i] != null)
                {
                    scenePlayers[i].gameObject.SetActive(false);
                    Destroy(scenePlayers[i].gameObject);
                }
            }

            PlayerController spawned = Instantiate(desiredPrefab, spawnPos, Quaternion.identity);
            spawned.name = desiredPrefab.name;
            return spawned;
        }

        if (scenePlayers.Length > 0 && scenePlayers[0] != null)
        {
            PlayerController fallbackPlayer = scenePlayers[0];
            string sceneCharId = ResolveCharacterId(fallbackPlayer.gameObject);
            if (_snapshot.hasData && !string.Equals(sceneCharId, _snapshot.characterId, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning(
                    $"[GameSession] Chưa cấu hình Prefab cho '{_snapshot.characterId}' trong MapCatalog (Resources/MapCatalog.asset). " +
                    $"Tạm dùng nhân vật '{sceneCharId}' có sẵn trong Scene.");
            }

            fallbackPlayer.transform.position = spawnPos;
            Rigidbody2D rb = fallbackPlayer.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            for (int i = 1; i < scenePlayers.Length; i++)
            {
                if (scenePlayers[i] != null)
                {
                    scenePlayers[i].gameObject.SetActive(false);
                    Destroy(scenePlayers[i].gameObject);
                }
            }

            return fallbackPlayer;
        }

        Debug.LogError("[GameSession] Scene mới không có PlayerController và MapCatalog cũng chưa gán Character Prefab!");
        return null;
    }

    private void ApplySnapshotToPlayer(PlayerController player)
    {
        if (!_snapshot.hasData || player == null)
            return;

        PlayerStats stats = player.GetComponent<PlayerStats>();
        if (stats != null)
        {
            stats.RestoreState(_snapshot.currentMp, _snapshot.level, _snapshot.currentExp);
        }

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            float targetMaxHp = stats != null ? stats.MaxHp : _snapshot.maxHp;
            health.RestoreState(_snapshot.currentHp, targetMaxHp);
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)
            {
                health.SetInvulnerable(true);
            }
        }
    }

    private void BindSceneSystemsToPlayer(PlayerController player)
    {
        if (player == null) return;

        if (CameraController2D.Instance != null)
        {
            CameraController2D.Instance.SetFollowTarget(player.transform, snapImmediately: true);
        }

        SkillBarUI skillBar = FindAnyObjectByType<SkillBarUI>();
        if (skillBar != null)
        {
            skillBar.BindToCharacter(player, player.GetComponent<PlayerCombat>());
            if (_snapshot.hasData)
            {
                skillBar.SelectSlot(_snapshot.selectedSkillSlot);
            }
        }

        PlayerStatusHUD statusHud = FindAnyObjectByType<PlayerStatusHUD>();
        if (statusHud != null)
        {
            statusHud.BindToPlayer(player.GetComponent<PlayerHealth>(), player.GetComponent<PlayerStats>());
        }
    }

    /// <summary>
    /// Tìm vị trí xuất hiện theo thứ tự ưu tiên:
    /// 1. MapSpawnPoint có spawnId khớp với targetSpawnId
    /// 2. MapPortal có portalId khớp với targetSpawnId (dùng exitPoint đặt lệch ngoài Trigger)
    /// 3. MapSpawnPoint mặc định hoặc GameObject tên "PlayerSpawnPoint" trong Scene
    /// 4. MapSpawnPoint bất kỳ đầu tiên, hoặc (0, 0, 0)
    /// </summary>
    private static void ResolveSpawnTransform(string targetSpawnId, out Vector3 position, out Vector2 facingDir)
    {
        MapSpawnPoint[] spawnPoints = FindObjectsByType<MapSpawnPoint>(FindObjectsSortMode.None);

        if (!string.IsNullOrWhiteSpace(targetSpawnId))
        {
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null && string.Equals(spawnPoints[i].SpawnId, targetSpawnId, StringComparison.OrdinalIgnoreCase))
                {
                    position = spawnPoints[i].transform.position;
                    facingDir = spawnPoints[i].FacingDirection;
                    return;
                }
            }

            MapPortal[] portals = FindObjectsByType<MapPortal>(FindObjectsSortMode.None);
            for (int i = 0; i < portals.Length; i++)
            {
                if (portals[i] != null && string.Equals(portals[i].PortalId, targetSpawnId, StringComparison.OrdinalIgnoreCase))
                {
                    position = portals[i].GetArrivalPosition();
                    facingDir = portals[i].ArrivalFacingDirection;
                    return;
                }
            }

            Debug.LogWarning($"[GameSession] Không tìm thấy điểm spawn '{targetSpawnId}' trong Scene '{SceneManager.GetActiveScene().name}'. Đang fallback về điểm mặc định.");
        }

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            if (spawnPoints[i] != null && spawnPoints[i].IsDefaultSpawn)
            {
                position = spawnPoints[i].transform.position;
                facingDir = spawnPoints[i].FacingDirection;
                return;
            }
        }

        GameObject legacySpawn = GameObject.Find("PlayerSpawnPoint");
        if (legacySpawn != null)
        {
            position = legacySpawn.transform.position;
            facingDir = Vector2.down;
            return;
        }

        if (spawnPoints.Length > 0 && spawnPoints[0] != null)
        {
            position = spawnPoints[0].transform.position;
            facingDir = spawnPoints[0].FacingDirection;
            return;
        }

        position = Vector3.zero;
        facingDir = Vector2.down;
    }

    public static string ResolveCharacterId(GameObject playerObj)
    {
        if (playerObj == null) return string.Empty;
        string rawName = playerObj.name;
        const string cloneSuffix = "(Clone)";
        if (rawName.EndsWith(cloneSuffix, StringComparison.Ordinal))
        {
            rawName = rawName.Substring(0, rawName.Length - cloneSuffix.Length);
        }
        return rawName.Trim();
    }
}
