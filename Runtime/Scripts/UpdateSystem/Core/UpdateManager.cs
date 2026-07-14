using System;
using System.Collections.Generic;
using System.Linq;

namespace HelloDev.Bootstrap.UpdateSystem
{
    /// <summary>
    /// Pure C# manager for centralized update processing.
    /// Follows Tip #2: Separate Logic from MonoBehaviors.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Design informed by:
    /// - Unity Official Documentation: Custom Update Manager
    /// - gilzoide/unity-update-manager: Extension methods, deferred registration
    /// - Gitspathe/update-loop-control: ~14x faster than built-in updates
    /// </para>
    /// <para>
    /// This class handles all update logic. Use UpdateManagerBehaviour
    /// as a thin MonoBehaviour wrapper to drive the Unity lifecycle.
    /// </para>
    /// </remarks>
    public class UpdateManager : IUpdateManager
    {
        private const string DefaultGroupName = "Default";

        private readonly Dictionary<string, UpdateGroup> _groups = new();
        private readonly List<UpdateGroup> _sortedGroups = new();

        // Deferred registration for thread-safety during iteration
        private readonly Queue<Action> _deferredActions = new();
        private bool _isProcessing;

        private bool _isInitialized;
        private bool _isPaused;

        #region IUpdateManager Properties

        public bool IsInitialized => _isInitialized;
        public bool IsPaused => _isPaused;

        public int Count => _groups.Values.Sum(g => g.Count);

        #endregion

        #region Lifecycle

        /// <summary>
        /// Initializes the update manager.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized) return;

            // Create default group
            GetOrCreateGroup(DefaultGroupName);

            _isInitialized = true;
        }

        /// <summary>
        /// Shuts down the update manager and clears all registrations.
        /// </summary>
        public void Shutdown()
        {
            foreach (var group in _groups.Values)
            {
                group.Clear();
            }
            _groups.Clear();
            _sortedGroups.Clear();
            _deferredActions.Clear();
            _isInitialized = false;
            _isPaused = false;
        }

        #endregion

        #region Processing

        /// <summary>
        /// Processes all Update callbacks. Call from MonoBehaviour.Update().
        /// </summary>
        public void ProcessUpdate(float deltaTime)
        {
            if (_isPaused || !_isInitialized) return;

            _isProcessing = true;

            foreach (var group in _sortedGroups)
            {
                group.ProcessUpdate(deltaTime);
            }

            _isProcessing = false;
            ProcessDeferredActions();
        }

        /// <summary>
        /// Processes all LateUpdate callbacks. Call from MonoBehaviour.LateUpdate().
        /// </summary>
        public void ProcessLateUpdate(float deltaTime)
        {
            if (_isPaused || !_isInitialized) return;

            _isProcessing = true;

            foreach (var group in _sortedGroups)
            {
                group.ProcessLateUpdate(deltaTime);
            }

            _isProcessing = false;
            ProcessDeferredActions();
        }

        /// <summary>
        /// Processes all FixedUpdate callbacks. Call from MonoBehaviour.FixedUpdate().
        /// </summary>
        public void ProcessFixedUpdate(float fixedDeltaTime)
        {
            if (_isPaused || !_isInitialized) return;

            _isProcessing = true;

            foreach (var group in _sortedGroups)
            {
                group.ProcessFixedUpdate(fixedDeltaTime);
            }

            _isProcessing = false;
            ProcessDeferredActions();
        }

        private void ProcessDeferredActions()
        {
            while (_deferredActions.Count > 0)
            {
                _deferredActions.Dequeue().Invoke();
            }
        }

        #endregion

        #region Registration

        public void Register(IUpdatable entry, string groupName = null)
        {
            if (entry == null) return;

            if (_isProcessing)
            {
                _deferredActions.Enqueue(() => Register(entry, groupName));
                return;
            }

            var group = GetOrCreateGroup(groupName ?? DefaultGroupName);
            group.Add(entry);
        }

        public void Unregister(IUpdatable entry)
        {
            if (entry == null) return;

            if (_isProcessing)
            {
                _deferredActions.Enqueue(() => Unregister(entry));
                return;
            }

            foreach (var group in _groups.Values)
            {
                if (group.Remove(entry))
                    break;
            }
        }

        #endregion

        #region Group Management

        public void CreateGroup(string groupName)
        {
            if (string.IsNullOrEmpty(groupName)) return;
            GetOrCreateGroup(groupName);
        }

        public void SetGroupEnabled(string groupName, bool enabled)
        {
            if (_groups.TryGetValue(groupName, out var group))
                group.IsEnabled = enabled;
        }

        public bool IsGroupEnabled(string groupName)
        {
            return _groups.TryGetValue(groupName, out var group) && group.IsEnabled;
        }

        public void RemoveGroup(string groupName)
        {
            if (groupName == DefaultGroupName) return; // Cannot remove default group

            if (_groups.TryGetValue(groupName, out var group))
            {
                group.Clear();
                _groups.Remove(groupName);
                _sortedGroups.Remove(group);
            }
        }

        private UpdateGroup GetOrCreateGroup(string groupName)
        {
            if (_groups.TryGetValue(groupName, out var existing))
                return existing;

            var group = new UpdateGroup(groupName);
            _groups[groupName] = group;
            _sortedGroups.Add(group);

            return group;
        }

        #endregion

        #region Global Control

        public void Pause() => _isPaused = true;
        public void Resume() => _isPaused = false;

        #endregion
    }
}
