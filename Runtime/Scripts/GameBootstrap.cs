using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using HelloDev.Logging;
using HelloDev.Utils;
using UnityEngine;
using static System.Threading.Tasks.Task;
using Logger = HelloDev.Logging.Logger;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

namespace HelloDev.Bootstrap
{
    /// <summary>
    /// Orchestrates the initialization of all systems implementing IBootstrapInitializable.
    /// Uses named groups for explicit ordering configured by designers.
    /// </summary>
    /// <remarks>
    /// <para>
    /// GameBootstrap runs with DefaultExecutionOrder(-1000) to ensure it initializes before
    /// any other MonoBehaviour in the scene. Groups and systems within groups are initialized
    /// in list order as configured in the inspector.
    /// </para>
    /// <para>
    /// If no groups are configured and autoDiscoverIfConfigEmpty is true, it will auto-discover
    /// all IBootstrapInitializable components and initialize them in discovery order.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        #region Serialized Fields

#if ODIN_INSPECTOR
        [Title("System Groups")]
        [InfoBox("Groups are initialized in list order. Systems within each group are initialized in list order. Leave empty to use auto-discovery.")]
        [ListDrawerSettings(
            ShowFoldout = true,
            DraggableItems = true,
            ShowIndexLabels = false
        )]
#else
        [Header("System Groups")]
        [Tooltip("Groups of systems to initialize in order. Leave empty for auto-discovery.")]
#endif
        [SerializeField]
        private List<BootstrapSystemGroup> groups = new();

#if ODIN_INSPECTOR
        [Title("Settings")]
        [ToggleLeft]
#else
        [Header("Settings")]
#endif
        [Tooltip("If true, initialization progress will be logged to the console.")]
        [SerializeField]
        private bool enableDebugLogging = true;

#if ODIN_INSPECTOR
        [PropertySpace(5)]
        [SuffixLabel("seconds")]
#endif
        [Tooltip("Maximum time in seconds to wait for each system to initialize before timing out.")]
        [SerializeField]
        [Range(1f, 60f)]
        private float initializationTimeout = 10f;

#if ODIN_INSPECTOR
        [Title("Options")]
        [ToggleLeft]
#else
        [Header("Options")]
#endif
        [SerializeField]
        [Tooltip("If true, this GameObject persists across scene loads.")]
        private bool persistent = true;

#if ODIN_INSPECTOR
        [ToggleLeft]
        [InfoBox("Only used if systems list is empty.", InfoMessageType.Info)]
#endif
        [SerializeField]
        [Tooltip("Fallback: If systems list is empty, auto-discover IBootstrapInitializable in scene.")]
        private bool autoDiscoverIfConfigEmpty = true;

#if ODIN_INSPECTOR
        [Title("Logger")]
#else
        [Header("Logger")]
#endif
        [SerializeField]
        [Tooltip("Optional: Logger settings to apply before initialization. If not set, logger uses defaults.")]
        private LoggerSettings_SO loggerSettings;

        #endregion


        #region Static Properties

        /// <summary>
        /// The singleton instance of GameBootstrap.
        /// </summary>
        public static GameBootstrap Instance { get; private set; }

        /// <summary>
        /// True when all systems have completed initialization.
        /// </summary>
        public static bool IsReady { get; private set; }

        /// <summary>
        /// The current initialization phase name.
        /// </summary>
        public static string CurrentPhase { get; private set; } = "Not Started";

        #endregion

        #region Static Events

        /// <summary>
        /// Fired when all bootstrap systems have completed initialization.
        /// Subscribe to this to perform post-bootstrap initialization (e.g., auto-adding quests).
        /// This is a static event, so subscribers should unsubscribe in OnDestroy to prevent leaks.
        /// </summary>
        public static event System.Action OnBootstrapComplete;

        #endregion

        #region Instance Properties

        /// <summary>
        /// Gets the list of configured system groups.
        /// </summary>
        public IReadOnlyList<BootstrapSystemGroup> ConfiguredGroups => groups;

        /// <summary>
        /// Whether any systems are configured in this bootstrap.
        /// When false, GameBootstrap will use auto-discovery.
        /// </summary>
        public bool HasConfiguredSystems => groups != null && groups.Any(g => g.ValidSystemCount > 0);

        #endregion

        #region Private State

        private readonly List<IBootstrapInitializable> _systems = new();
        private readonly GameContext _context = new();
        private CancellationTokenSource _cancellationTokenSource;
        private float _initializationStartTime;
        private bool _useConfigOrder;

        #endregion

        #region Context

        /// <summary>
        /// The game context for service registration and lookup.
        /// Systems register themselves during InitializeAsync.
        /// </summary>
        public GameContext Context => _context;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                LogMessage($"Duplicate GameBootstrap found, destroying {name}");
                Destroy(gameObject);
                return;
            }

            Instance = this;

            // Initialize logger first so all systems can use it
            if (loggerSettings != null)
            {
                loggerSettings.ApplyToLogger();
            }

            if (persistent)
            {
                DontDestroyOnLoad(gameObject);
            }

            _cancellationTokenSource = new CancellationTokenSource();
            _ = InitializeAllSystemsAsync();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                ShutdownAllSystems();
                _cancellationTokenSource?.Cancel();
                _cancellationTokenSource?.Dispose();
                Instance = null;
                IsReady = false;
            }
        }

        #endregion

        #region Initialization

        private async Task InitializeAllSystemsAsync()
        {
            _initializationStartTime = Time.realtimeSinceStartup;
            IsReady = false;
            CurrentPhase = "Discovering Systems";

            LogMessage("Starting initialization...");

            try
            {
                // Discover systems
                DiscoverSystems();

                if (_systems.Count == 0)
                {
                    LogMessage("No systems to initialize.");
                    CompleteBootstrap();
                    return;
                }

                if (_useConfigOrder)
                {
                    // Config mode: Initialize in list order (no sorting)
                    await InitializeInOrderAsync();
                }
                else
                {
                    // Auto-discover mode: Initialize in discovery order
                    await InitializeByDiscoveryOrderAsync();
                }

                CompleteBootstrap();
            }
            catch (OperationCanceledException)
            {
                LogErrorMessage("Initialization cancelled.");
            }
            catch (Exception ex)
            {
                LogErrorMessage($"Initialization failed: {ex.Message},\n Stacktrace: {ex.StackTrace}");
            }
        }

        private void DiscoverSystems()
        {
            _systems.Clear();
            _useConfigOrder = false;

            // Priority 1: Use systems from configured groups (designer-configured order)
            if (HasConfiguredSystems)
            {
                _useConfigOrder = true;
                foreach (var group in groups)
                {
                    if (!group.Enabled)
                        continue;

                    foreach (var system in group.GetSystems())
                    {
                        _systems.Add(system);
                    }
                }

                var groupCount = groups.Count(g => g.Enabled);
                LogMessage($"Using {_systems.Count} systems from {groupCount} groups (list order)");
                return;
            }

            // Priority 2: Auto-discover if enabled and config has no systems
            if (autoDiscoverIfConfigEmpty)
            {
                var allBehaviours = FindObjectsOfType<MonoBehaviour>(true);
                foreach (var behaviour in allBehaviours)
                {
                    if (behaviour is IBootstrapInitializable initializable)
                    {
                        _systems.Add(initializable);
                    }
                }
                LogMessage($"Auto-discovered {_systems.Count} systems (will sort by priority)");
            }
        }

        /// <summary>
        /// Initializes systems in config list order (no phase grouping).
        /// Used when systems are configured in the groups list.
        /// </summary>
        private async UniTask InitializeInOrderAsync()
        {
            CurrentPhase = "Initializing";
            int totalIndex = 0;
            int totalCount = _systems.Count;

            foreach (var group in groups)
            {
                if (!group.Enabled)
                    continue;

                var groupSystems = group.GetSystems().ToList();
                if (groupSystems.Count == 0)
                    continue;

                LogMessage($"Group: {group.GroupName} ({groupSystems.Count} systems)");

                foreach (var system in groupSystems)
                {
                    _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                    var systemName = GetSystemDisplayName(system);

                    try
                    {
                        if (system.IsInitialized)
                        {
                            LogMessage($"[{totalIndex + 1}/{totalCount}] {systemName} (already initialized)");
                            totalIndex++;
                            continue;
                        }

                        LogMessage($"[{totalIndex + 1}/{totalCount}] {systemName}...");

                        // Pass context before initialization
                        system.ReceiveContext(_context);

                        Task initTask = system.InitializeAsync().AsTask();
                        Task timeoutTask = Task.Delay(TimeSpan.FromSeconds(initializationTimeout), _cancellationTokenSource.Token);

                        var completedTask = await Task.WhenAny(initTask, timeoutTask);

                        if (completedTask == timeoutTask)
                        {
                            throw new TimeoutException($"{systemName} initialization timed out after {initializationTimeout}s");
                        }

                        await initTask; // Ensure any exceptions are propagated
                        totalIndex++;
                    }
                    catch (Exception ex)
                    {
                        LogErrorMessage($"[{totalIndex + 1}/{totalCount}] {systemName} FAILED: {ex.Message}");
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Gets the display name for a system.
        /// </summary>
        private string GetSystemDisplayName(IBootstrapInitializable system)
        {
            var mono = system as MonoBehaviour;
            return mono?.GetType().Name ?? "Unknown";
        }

        /// <summary>
        /// Initializes systems in discovery order.
        /// Used when auto-discovering systems (fallback mode).
        /// </summary>
        private async UniTask InitializeByDiscoveryOrderAsync()
        {
            CurrentPhase = "Initializing";

            for (int i = 0; i < _systems.Count; i++)
            {
                _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                IBootstrapInitializable system = _systems[i];
                MonoBehaviour mono = system as MonoBehaviour;
                string systemName = mono?.GetType().Name ?? "Unknown";

                try
                {
                    if (system.IsInitialized)
                    {
                        LogMessage($"{i + 1}/{_systems.Count}] {systemName} (already initialized)");
                        continue;
                    }

                    LogMessage($"[{i + 1}/{_systems.Count}] {systemName}...");

                    system.ReceiveContext(_context);

                    Task initTask = system.InitializeAsync().AsTask();
                    Task timeoutTask = Delay(TimeSpan.FromSeconds(initializationTimeout), _cancellationTokenSource.Token);

                    Task completedTask = await WhenAny(initTask, timeoutTask);

                    if (completedTask == timeoutTask)
                    {
                        throw new TimeoutException($"{systemName} initialization timed out after {initializationTimeout}s");
                    }

                    await initTask;
                }
                catch (Exception ex)
                {
                    LogErrorMessage($"[{i + 1}/{_systems.Count}] {systemName} FAILED: {ex.Message}");
                    throw;
                }
            }
        }

        private void CompleteBootstrap()
        {
            var elapsed = Time.realtimeSinceStartup - _initializationStartTime;
            CurrentPhase = "Ready";
            IsReady = true;

            LogMessage($"Initialized {_systems.Count} systems ({elapsed:F2}s)");

            // Fire static event for post-bootstrap initialization
            OnBootstrapComplete?.Invoke();
        }

        #endregion

        #region Shutdown

        private void ShutdownAllSystems()
        {
            LogMessage("Shutting down...");

            // Shutdown in reverse order
            for (int i = _systems.Count - 1; i >= 0; i--)
            {
                var system = _systems[i];
                try
                {
                    if (system.IsInitialized)
                    {
                        system.Shutdown();
                        var mono = system as MonoBehaviour;
                        LogMessage($"Shutdown: {mono?.GetType().Name ?? "Unknown"}");
                    }
                }
                catch (Exception ex)
                {
                    var mono = system as MonoBehaviour;
                    LogErrorMessage($"Shutdown error ({mono?.GetType().Name ?? "Unknown"}): {ex.Message}");
                }
            }

            // Clear context
            _context.Clear();

            LogMessage("Shutdown complete.");

            // Clear logger last
            Logger.ClearAllSystems();
        }

        #endregion

        #region Logging

        private void LogMessage(string message)
        {
            if (enableDebugLogging)
            {
                Logger.Log("Bootstrap", message, this);
            }
        }

        private void LogErrorMessage(string message)
        {
            Logger.LogError("Bootstrap", message, this);
        }

        #endregion

        #region Editor Validation

#if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (var group in groups)
            {
                // Auto-resolve dragged GameObjects to their IBootstrapInitializable components
                group.ResolveReferences();

                foreach (var system in group.GetSystems())
                {
                    if (system.SelfInitialize)
                    {
                        system.SelfInitialize = false;
                        if (system is UnityEngine.Object obj)
                            UnityEditor.EditorUtility.SetDirty(obj);
                    }
                }
            }
        }
#endif

        #endregion

        #region Auto-Discovery (Editor Only)

#if UNITY_EDITOR
#if ODIN_INSPECTOR
        [Title("Tools")]
        [Button("Auto-Discover to Essentials Group", ButtonSizes.Large)]
        [GUIColor(0.4f, 0.8f, 0.4f)]
        [PropertyOrder(200)]
#endif
        [ContextMenu("Auto-Discover to Essentials Group")]
        private void AutoDiscoverToEssentials()
        {
            // Find or create Essentials group
            var essentials = groups.FirstOrDefault(g => g.GroupName == "Essentials");
            if (essentials == null)
            {
                essentials = new BootstrapSystemGroup("Essentials");
                groups.Insert(0, essentials);
            }

            essentials.Clear();

            var allBehaviours = FindObjectsOfType<MonoBehaviour>(true);

            foreach (var behaviour in allBehaviours)
            {
                if (behaviour == this) continue;
                if (behaviour is IBootstrapInitializable)
                    essentials.AddSystem(behaviour);
            }

            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[GameBootstrap] Auto-discovered {essentials.ValidSystemCount} systems to Essentials group.");
        }

#if ODIN_INSPECTOR
        [Button("Add New Group")]
        [PropertyOrder(201)]
#endif
        [ContextMenu("Add New Group")]
        private void AddNewGroup()
        {
            groups.Add(new BootstrapSystemGroup("New Group"));
            UnityEditor.EditorUtility.SetDirty(this);
        }

#if ODIN_INSPECTOR
        [Button("Add Common Groups")]
        [PropertyOrder(202)]
#endif
        [ContextMenu("Add Common Groups")]
        private void AddCommonGroups()
        {
            var commonNames = new[] { "Essentials", "Data Layer", "Game Systems", "UI", "Audio" };
            foreach (var name in commonNames)
            {
                if (!groups.Any(g => g.GroupName == name))
                    groups.Add(new BootstrapSystemGroup(name));
            }
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log("[GameBootstrap] Added common groups.");
        }
#endif

        #endregion

        #region Debug

#if ODIN_INSPECTOR && UNITY_EDITOR
        [Title("Debug")]
        [ShowInInspector, ReadOnly]
        [PropertyOrder(100)]
        private string DebugCurrentPhase => CurrentPhase;

        [ShowInInspector, ReadOnly]
        [PropertyOrder(101)]
        private bool DebugIsReady => IsReady;

        [ShowInInspector, ReadOnly]
        [PropertyOrder(102)]
        private int DebugSystemCount => _systems?.Count ?? 0;

        [Button("Log Registered Systems")]
        [PropertyOrder(103)]
        private void DebugLogSystems()
        {
            Logger.Log("Bootstrap", $"Registered systems ({_systems.Count}):");
            foreach (var system in _systems)
            {
                var mono = system as MonoBehaviour;
                Logger.Log("Bootstrap", $"{mono?.GetType().Name ?? "Unknown"} - Initialized: {system.IsInitialized}");
            }
        }
#endif

        #endregion
    }
}
