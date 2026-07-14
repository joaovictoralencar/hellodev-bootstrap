using UnityEngine;

namespace HelloDev.Bootstrap.UpdateSystem.Demo
{
    /// <summary>
    /// MonoBehaviour used for performance comparison testing.
    /// Does minimal work in Update to compare against UpdateManager.
    /// </summary>
    public class PerformanceTestMonoBehaviour : MonoBehaviour
    {
        private float _accumulator;

        private void Update()
        {
            // Minimal work to simulate real usage - same as PerformanceTestUpdatable
            _accumulator += Time.deltaTime;
            if (_accumulator > 1000f) _accumulator = 0f;
        }
    }
}
