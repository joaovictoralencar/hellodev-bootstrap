using System.Collections.Generic;

namespace HelloDev.Bootstrap.UpdateSystem
{
    /// <summary>
    /// A group of update system entries that are processed together.
    /// Groups can be enabled/disabled independently.
    /// </summary>
    /// <remarks>
    /// Design inspired by MadMoth125/Unity-Tick-System TickGroup concept.
    /// Groups are created dynamically at runtime via UpdateManager.CreateGroup().
    /// </remarks>
    public class UpdateGroup
    {
        private readonly List<IUpdatable> _entries = new();
        private bool _dirty;

        /// <summary>
        /// Name of this group.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Whether this group is enabled. Disabled groups skip all updates.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Number of IUpdateSystemEntry objects in this group.
        /// </summary>
        public int Count => _entries.Count;

        /// <summary>
        /// Creates a new update group.
        /// </summary>
        /// <param name="name">Name of the group.</param>
        public UpdateGroup(string name)
        {
            Name = name;
        }

        /// <summary>
        /// Adds an entry to this group if not already present.
        /// </summary>
        /// <param name="entry">The entry to add.</param>
        public void Add(IUpdatable entry)
        {
            if (entry == null || _entries.Contains(entry)) return;
            _entries.Add(entry);
            _dirty = true;
        }

        /// <summary>
        /// Removes an entry from this group.
        /// </summary>
        /// <param name="entry">The entry to remove.</param>
        /// <returns>True if the entry was removed.</returns>
        public bool Remove(IUpdatable entry)
        {
            return _entries.Remove(entry);
        }

        /// <summary>
        /// Checks if the group contains the specified entry.
        /// </summary>
        /// <param name="entry">The entry to check.</param>
        /// <returns>True if the entry is in this group.</returns>
        public bool Contains(IUpdatable entry)
        {
            return _entries.Contains(entry);
        }

        /// <summary>
        /// Processes all OnUpdate callbacks for active entries.
        /// </summary>
        /// <param name="deltaTime">Time since last frame.</param>
        public void ProcessUpdate(float deltaTime)
        {
            if (!IsEnabled) return;

            SortIfDirty();

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.IsActive)
                    entry.OnUpdate(deltaTime);
            }
        }

        /// <summary>
        /// Processes all OnLateUpdate callbacks for active entries.
        /// </summary>
        /// <param name="deltaTime">Time since last frame.</param>
        public void ProcessLateUpdate(float deltaTime)
        {
            if (!IsEnabled) return;

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.IsActive)
                    entry.OnLateUpdate(deltaTime);
            }
        }

        /// <summary>
        /// Processes all OnFixedUpdate callbacks for active entries.
        /// </summary>
        /// <param name="fixedDeltaTime">Fixed time step.</param>
        public void ProcessFixedUpdate(float fixedDeltaTime)
        {
            if (!IsEnabled) return;

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.IsActive)
                    entry.OnFixedUpdate(fixedDeltaTime);
            }
        }

        private void SortIfDirty()
        {
            if (_dirty)
            {
                _entries.Sort((a, b) => a.UpdateOrder.CompareTo(b.UpdateOrder));
                _dirty = false;
            }
        }

        /// <summary>
        /// Clears all registered entries from this group.
        /// </summary>
        public void Clear()
        {
            _entries.Clear();
        }
    }
}
