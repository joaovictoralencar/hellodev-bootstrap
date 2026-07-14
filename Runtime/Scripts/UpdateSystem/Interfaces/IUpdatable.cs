namespace HelloDev.Bootstrap.UpdateSystem
{
    /// <summary>
    /// Unified interface for all update system entries.
    /// Implement only the update methods you need; others have default empty implementations.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Based on Unity's official recommendation for custom update managers:
    /// https://docs.unity3d.com/6000.0/Documentation/Manual/events-per-frame-optimization.html
    /// </para>
    /// <para>
    /// Benefits over MonoBehaviour.Update():
    /// - Reduced native-to-managed interop overhead
    /// - Selective subscription (unsubscribe when inactive)
    /// - Centralized control and ordering
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// public class EnemyAI : IUpdateSystemEntry
    /// {
    ///     public bool IsActive => _isEnabled;
    ///     public int UpdateOrder => 100;
    ///
    ///     public void OnUpdate(float deltaTime)
    ///     {
    ///         // AI logic here - only override what you need
    ///     }
    /// }
    /// </code>
    /// </example>
    public interface IUpdatable
    {
        /// <summary>
        /// Whether this entry should receive any updates.
        /// Return false to skip all update callbacks without unregistering.
        /// Useful for disabled GameObjects or paused entities.
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// Execution order within the group. Lower values execute first. Default is 0.
        /// </summary>
        int UpdateOrder => 0;

        /// <summary>
        /// Called every frame. Override to implement per-frame logic.
        /// </summary>
        /// <param name="deltaTime">Time since last frame (Time.deltaTime).</param>
        void OnUpdate(float deltaTime) { }

        /// <summary>
        /// Called every frame after all OnUpdate calls. Override for camera follow, UI updates, etc.
        /// </summary>
        /// <param name="deltaTime">Time since last frame (Time.deltaTime).</param>
        void OnLateUpdate(float deltaTime) { }

        /// <summary>
        /// Called at fixed time intervals. Override for physics and consistent simulation.
        /// </summary>
        /// <param name="fixedDeltaTime">Fixed time step (Time.fixedDeltaTime).</param>
        void OnFixedUpdate(float fixedDeltaTime) { }
    }
}
