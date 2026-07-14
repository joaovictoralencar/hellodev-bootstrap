using System;
using System.Collections.Generic;
using System.Linq;
using HelloDev.Utils;
using UnityEngine;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

namespace HelloDev.Bootstrap
{
    /// <summary>
    /// A named group of systems to be initialized by GameBootstrap.
    /// Groups allow designers to organize systems into logical categories like "Essentials", "UI", "Content".
    /// </summary>
    /// <remarks>
    /// <para>
    /// Systems within a group are initialized in list order.
    /// Groups themselves are initialized in the order they appear in GameBootstrap's groups list.
    /// </para>
    /// <para>
    /// The systems list accepts any UnityEngine.Object. GameObjects dragged into the list
    /// are automatically resolved to their IBootstrapInitializable component via OnValidate.
    /// </para>
    /// </remarks>
    [Serializable]
    public class BootstrapSystemGroup
    {
#if ODIN_INSPECTOR
        [FoldoutGroup("$groupName")]
        [HorizontalGroup("$groupName/Header", Width = 30)]
        [HideLabel, ToggleLeft]
#endif
        [SerializeField]
        private bool enabled = true;

#if ODIN_INSPECTOR
        [FoldoutGroup("$groupName")]
        [HorizontalGroup("$groupName/Header")]
        [HideLabel]
#endif
        [SerializeField]
        private string groupName = "Default";

#if ODIN_INSPECTOR
        [FoldoutGroup("$groupName")]
        [ListDrawerSettings(ShowFoldout = false, DraggableItems = true)]
        [ValidateInput("ValidateSystems", "All entries must implement IBootstrapInitializable")]
#endif
        [SerializeField]
        private List<UnityEngine.Object> systems = new();

        /// <summary>Whether this group should be initialized.</summary>
        public bool Enabled => enabled;

        /// <summary>The display name of this group.</summary>
        public string GroupName => groupName;

        /// <summary>The number of systems in this group (including invalid entries).</summary>
        public int SystemCount => systems.Count;

        /// <summary>The number of valid IBootstrapInitializable systems in this group.</summary>
        public int ValidSystemCount => systems.Count(obj => obj is IBootstrapInitializable);

        /// <summary>
        /// Gets all valid IBootstrapInitializable systems in this group.
        /// </summary>
        /// <returns>An enumerable of valid systems.</returns>
        public IEnumerable<IBootstrapInitializable> GetSystems()
        {
            foreach (var obj in systems)
            {
                if (obj is IBootstrapInitializable init)
                    yield return init;
            }
        }

        /// <summary>
        /// Gets the raw list of system objects (for editor display).
        /// </summary>
        internal IReadOnlyList<UnityEngine.Object> RawSystems => systems;

        /// <summary>
        /// Creates a new empty group with the default name.
        /// </summary>
        public BootstrapSystemGroup() { }

        /// <summary>
        /// Creates a new group with the specified name.
        /// </summary>
        /// <param name="name">The group name.</param>
        /// <param name="enabled">Whether the group is enabled.</param>
        public BootstrapSystemGroup(string name, bool enabled = true)
        {
            this.groupName = name;
            this.enabled = enabled;
        }

        /// <summary>
        /// Adds a system to this group if it implements IBootstrapInitializable and isn't already present.
        /// </summary>
        /// <param name="system">The system to add.</param>
        /// <returns>True if the system was added, false if invalid or already present.</returns>
        public bool AddSystem(UnityEngine.Object system)
        {
            if (system is IBootstrapInitializable && !systems.Contains(system))
            {
                systems.Add(system);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Removes a system from this group.
        /// </summary>
        /// <param name="system">The system to remove.</param>
        /// <returns>True if the system was removed.</returns>
        public bool RemoveSystem(UnityEngine.Object system)
        {
            return systems.Remove(system);
        }

        /// <summary>
        /// Clears all systems from this group.
        /// </summary>
        public void Clear()
        {
            systems.Clear();
        }

        /// <summary>
        /// Gets the display name for a system at the specified index.
        /// </summary>
        /// <param name="index">The index of the system.</param>
        /// <returns>The type name of the system, or "Unassigned" if null.</returns>
        public string GetSystemDisplayName(int index)
        {
            if (index < 0 || index >= systems.Count)
                return "Invalid Index";

            var obj = systems[index];
            return obj != null ? obj.GetType().Name : "Unassigned";
        }

#if ODIN_INSPECTOR
        private bool ValidateSystems(List<UnityEngine.Object> list)
        {
            return list.All(obj => obj == null || obj is IBootstrapInitializable);
        }
#endif

        /// <summary>
        /// Replaces any GameObject entries with their IBootstrapInitializable component reference.
        /// Called from GameBootstrap.OnValidate to auto-resolve dragged GameObjects to their components.
        /// </summary>
        /// <returns>True if any entries were replaced.</returns>
        public bool ResolveReferences()
        {
            bool changed = false;
            for (int i = 0; i < systems.Count; i++)
            {
                var obj = systems[i];
                if (obj is GameObject go)
                {
                    var component = go.GetComponent<IBootstrapInitializable>();
                    if (component is MonoBehaviour mono)
                    {
                        systems[i] = mono;
                        changed = true;
                    }
                }
            }
            return changed;
        }
    }
}
