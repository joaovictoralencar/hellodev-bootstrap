namespace HelloDev.Bootstrap.UpdateSystem
{
    /// <summary>
    /// Interface for the centralized update management system.
    /// Consolidates Update/LateUpdate/FixedUpdate calls to avoid MonoBehaviour proliferation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Design informed by:
    /// - Unity Official Documentation: Custom Update Manager pattern
    /// - gilzoide/unity-update-manager: Jobs integration pattern
    /// - MadMoth125/Unity-Tick-System: Dynamic group concept
    /// </para>
    /// <para>
    /// Groups are created dynamically at runtime. No predefined groups.
    /// If no group is specified during registration, the "Default" group is used.
    /// </para>
    /// </remarks>
    public interface IUpdateManager
    {
        /// <summary>
        /// Whether the manager has been initialized.
        /// </summary>
        bool IsInitialized { get; }

        /// <summary>
        /// Whether all updates are globally paused.
        /// </summary>
        bool IsPaused { get; }

        /// <summary>
        /// Total count of registered IUpdateSystemEntry objects.
        /// </summary>
        int Count { get; }

        #region Registration

        /// <summary>
        /// Registers an IUpdateSystemEntry to receive update callbacks.
        /// </summary>
        /// <param name="entry">The entry to register.</param>
        /// <param name="groupName">Optional group name. Uses "Default" if null.</param>
        void Register(IUpdatable entry, string groupName = null);

        /// <summary>
        /// Unregisters an IUpdateSystemEntry from receiving update callbacks.
        /// </summary>
        /// <param name="entry">The entry to unregister.</param>
        void Unregister(IUpdatable entry);

        #endregion

        #region Group Management

        /// <summary>
        /// Creates a new update group.
        /// Groups are processed in the order they are created.
        /// </summary>
        /// <param name="groupName">Name of the group.</param>
        void CreateGroup(string groupName);

        /// <summary>
        /// Enables or disables an entire group.
        /// Disabled groups skip all their registered entries.
        /// </summary>
        /// <param name="groupName">Name of the group.</param>
        /// <param name="enabled">Whether the group should be enabled.</param>
        void SetGroupEnabled(string groupName, bool enabled);

        /// <summary>
        /// Checks if a group is currently enabled.
        /// </summary>
        /// <param name="groupName">Name of the group.</param>
        /// <returns>True if enabled, false if disabled or not found.</returns>
        bool IsGroupEnabled(string groupName);

        /// <summary>
        /// Removes a group and all its registered entries.
        /// </summary>
        /// <param name="groupName">Name of the group to remove.</param>
        void RemoveGroup(string groupName);

        #endregion

        #region Global Control

        /// <summary>
        /// Pauses all updates globally.
        /// </summary>
        void Pause();

        /// <summary>
        /// Resumes all updates after a pause.
        /// </summary>
        void Resume();

        #endregion
    }
}
