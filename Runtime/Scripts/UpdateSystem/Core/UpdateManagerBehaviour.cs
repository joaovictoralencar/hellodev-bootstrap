using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HelloDev.Utils;
using UnityEngine;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

namespace HelloDev.Bootstrap.UpdateSystem
{
    /// <summary>
    /// Thin MonoBehaviour wrapper for UpdateManager.
    /// Handles Unity lifecycle and owns the pure C# UpdateManager instance.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Follows the same pattern as WorldFlagManagerBehaviour:
    /// - MonoBehaviour handles Unity lifecycle only
    /// - Pure C# class (UpdateManager) holds actual logic
    /// - Implements IBootstrapInitializable for bootstrap integration
    /// - Supports dual-mode initialization (standalone or bootstrap-managed)
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-500)] // After bootstrap, before most systems
    public class UpdateManagerBehaviour : MonoBehaviour, IBootstrapInitializable
    {
        #region Serialized Fields

#if ODIN_INSPECTOR
        [Title("System Groups")]
        [InfoBox("Groups are processed in list order. Systems within each group execute in list order by default, or by UpdateOrder if specified.")]
        [ListDrawerSettings(
            ShowFoldout = true,
            DraggableItems = true,
            ShowIndexLabels = false
        )]
#else
        [Header("System Groups")]
        [Tooltip("Groups of update systems to process in order.")]
#endif
        [SerializeField]
        private List<UpdateSystemGroup> groups = new();

#if ODIN_INSPECTOR
        [Title("Settings")]
        [ToggleLeft]
#else
        [Header("Settings")]
#endif
        [Tooltip("If true, this GameObject persists across scene loads.")]
        [SerializeField]
        private bool persistent = true;

#if ODIN_INSPECTOR
        [ToggleLeft]
#endif
        [Tooltip("If true, initializes independently. If false, waits for GameBootstrap.")]
        [SerializeField]
        private bool selfInitialize = true;

#if ODIN_INSPECTOR
        [ToggleLeft]
#endif
        [Tooltip("If true, update manager events will be logged to the console.")]
        [SerializeField]
        private bool enableDebugLogging;

        #endregion

        #region Runtime State

        private UpdateManager _manager;
        private GameContext _context;

        #endregion

        #region IBootstrapInitializable

        /// <inheritdoc/>
        public bool SelfInitialize
        {
            get => selfInitialize;
            set => selfInitialize = value;
        }

        /// <inheritdoc/>
        /// <inheritdoc/>
        public bool IsInitialized => _manager?.IsInitialized ?? false;

        #endregion

        #region Properties

        /// <summary>
        /// The UpdateManager instance managed by this behaviour.
        /// Used by demo/test code that needs direct access to manager operations.
        /// </summary>
        public UpdateManager Manager => _manager;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (persistent)
                DontDestroyOnLoad(gameObject);

            _manager = new UpdateManager();
        }

        private void OnEnable()
        {
            if (selfInitialize && !IsInitialized)
                _ = InitializeAsync();
        }

        private void OnDisable()
        {
            // Only shutdown if we're being disabled/destroyed
            // Don't shutdown on scene transitions if persistent
            if (!persistent || !Application.isPlaying)
            {
                Shutdown();
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        private void Update()
        {
            _manager?.ProcessUpdate(Time.deltaTime);
        }

        private void LateUpdate()
        {
            _manager?.ProcessLateUpdate(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            _manager?.ProcessFixedUpdate(Time.fixedDeltaTime);
        }

        #endregion

        #region IBootstrapInitializable Implementation

        /// <summary>
        /// Receives the game context from GameBootstrap.
        /// </summary>
        /// <param name="context">The game context for service registration.</param>
        public void ReceiveContext(GameContext context)
        {
            _context = context;
        }

        /// <inheritdoc/>
        public Task InitializeAsync()
        {
            if (_manager == null)
                _manager = new UpdateManager();

            if (_manager.IsInitialized)
                return Task.CompletedTask;

            _manager.Initialize();

            // Register configured systems from groups
            RegisterConfiguredSystems();

            // Self-register to context
            _context?.Register<IUpdateManager>(_manager);

            if (enableDebugLogging)
                Debug.Log($"[UpdateManager] Initialized with {_manager.Count} entries");

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public void Shutdown()
        {
            UnregisterConfiguredSystems();

            _context?.Unregister<IUpdateManager>();

            _manager?.Shutdown();

            if (enableDebugLogging)
                Debug.Log("[UpdateManager] Shutdown complete");
        }

        #endregion

        #region Configured Systems Registration

        private void RegisterConfiguredSystems()
        {
            foreach (var group in groups)
            {
                if (!group.Enabled)
                    continue;

                foreach (var system in group.GetSystems())
                {
                    _manager.Register(system, group.GroupName);
                }
            }
        }

        private void UnregisterConfiguredSystems()
        {
            foreach (var group in groups)
            {
                foreach (var system in group.GetSystems())
                {
                    _manager?.Unregister(system);
                }
            }
        }

        #endregion

        #region Public Registration Methods

        /// <summary>
        /// Registers an IUpdatable for OnUpdate callbacks.
        /// Use this for direct reference access (e.g., in demos).
        /// </summary>
        /// <param name="entry">The entry to register.</param>
        /// <param name="groupName">Optional group name.</param>
        public void Register(IUpdatable entry, string groupName = null)
            => _manager?.Register(entry, groupName);

        /// <summary>
        /// Unregisters an IUpdatable from OnUpdate callbacks.
        /// Use this for direct reference access (e.g., in demos).
        /// </summary>
        /// <param name="entry">The entry to unregister.</param>
        public void Unregister(IUpdatable entry)
            => _manager?.Unregister(entry);

        #endregion

        #region Editor Validation

#if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (var group in groups)
            {
                group.ResolveReferences();
            }
        }
#endif

        #endregion

        #region Auto-Discovery (Editor Only)

#if UNITY_EDITOR
#if ODIN_INSPECTOR
        [Title("Tools")]
        [Button("Auto-Discover to Default Group", ButtonSizes.Large)]
        [GUIColor(0.4f, 0.8f, 0.4f)]
        [PropertyOrder(200)]
#endif
        [ContextMenu("Auto-Discover to Default Group")]
        private void AutoDiscoverUpdatables()
        {
            // Find or create Default group
            var defaultGroup = groups.FirstOrDefault(g => g.GroupName == "Default");
            if (defaultGroup == null)
            {
                defaultGroup = new UpdateSystemGroup("Default");
                groups.Insert(0, defaultGroup);
            }

            defaultGroup.Clear();

            var allBehaviours = FindObjectsOfType<MonoBehaviour>(true);
            var discovered = new List<(MonoBehaviour mono, int order)>();

            foreach (var behaviour in allBehaviours)
            {
                if (behaviour == this) continue;
                if (behaviour is IUpdatable entry)
                    discovered.Add((behaviour, entry.UpdateOrder));
            }

            discovered.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var (mono, _) in discovered)
                defaultGroup.AddSystem(mono);

            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[UpdateManager] Auto-discovered {defaultGroup.ValidSystemCount} systems to Default group.");
        }

#if ODIN_INSPECTOR
        [Button("Add New Group")]
        [PropertyOrder(201)]
#endif
        [ContextMenu("Add New Group")]
        private void AddNewGroup()
        {
            groups.Add(new UpdateSystemGroup("New Group"));
            UnityEditor.EditorUtility.SetDirty(this);
        }

#if ODIN_INSPECTOR
        [Button("Add Common Groups")]
        [PropertyOrder(202)]
#endif
        [ContextMenu("Add Common Groups")]
        private void AddCommonGroups()
        {
            var commonNames = new[] { "Essentials", "Gameplay", "UI" };
            foreach (var name in commonNames)
            {
                if (!groups.Any(g => g.GroupName == name))
                    groups.Add(new UpdateSystemGroup(name));
            }
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log("[UpdateManager] Added common groups.");
        }
#endif

        #endregion

        #region Debug

#if ODIN_INSPECTOR && UNITY_EDITOR
        [Title("Debug")]
        [ShowInInspector, ReadOnly]
        [PropertyOrder(100)]
        private bool DebugIsInitialized => IsInitialized;

        [ShowInInspector, ReadOnly]
        [PropertyOrder(101)]
        private bool DebugIsPaused => _manager?.IsPaused ?? false;

        [ShowInInspector, ReadOnly]
        [PropertyOrder(102)]
        private int DebugEntryCount => _manager?.Count ?? 0;
#endif

        #endregion
    }
}
