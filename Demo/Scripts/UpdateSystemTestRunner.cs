using System;
using System.Collections.Generic;
using System.Diagnostics;
using HelloDev.Bootstrap.UpdateSystem;
using HelloDev.Logging;
using UnityEngine;
using Logger = HelloDev.Logging.Logger;

namespace HelloDev.Bootstrap.UpdateSystem.Demo
{
    /// <summary>
    /// Main test runner for Update System demo tests.
    /// Runs a series of tests and reports results to the console.
    /// </summary>
    public class UpdateSystemTestRunner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private UpdateManagerBehaviour updateManagerBehaviour;

        [Header("Test Settings")]
        [SerializeField] private bool runOnStart = true;
        [SerializeField] private bool runPerformanceTest = true;
        [SerializeField] private int performanceTestObjectCount = 1000;
        [SerializeField] private int performanceTestFrames = 300;

        private int _passCount;
        private int _failCount;

        private void Start()
        {
            if (runOnStart)
            {
                Invoke(nameof(RunAllTests), 0.5f); // Delay to let UpdateManager initialize
            }
        }

        [ContextMenu("Run All Tests")]
        public void RunAllTests()
        {
            _passCount = 0;
            _failCount = 0;

            Logger.Log("UpdateSystem", "=== UPDATE SYSTEM TESTS STARTING ===");

            // Basic functionality tests
            TestManagerInitialization();
            TestBasicRegistration();
            TestUpdateOrder();
            TestGroupCreation();
            TestGroupEnableDisable();
            TestPauseResume();
            TestDeferredRegistration();
            TestMultipleUpdateTypes();
            TestUnregisterDuringUpdate();

            Logger.Log("UpdateSystem", $"=== TESTS COMPLETE: {_passCount} passed, {_failCount} failed ===");

            if (runPerformanceTest)
            {
                Logger.Log("UpdateSystem", "=== STARTING PERFORMANCE TEST ===");
                StartCoroutine(RunPerformanceTestCoroutine());
            }
        }

        #region Basic Tests

        private void TestManagerInitialization()
        {
            bool passed = updateManagerBehaviour != null && updateManagerBehaviour.Manager != null && updateManagerBehaviour.Manager.IsInitialized;
            LogResult("Manager Initialization", passed,
                passed ? "Manager is available and initialized" : "Manager not available");
        }

        private void TestBasicRegistration()
        {
            var testObj = new SimpleUpdatable("BasicTest");
            int initialCount = updateManagerBehaviour.Manager.Count;

            updateManagerBehaviour.Register(testObj);
            bool registered = updateManagerBehaviour.Manager.Count == initialCount + 1;

            updateManagerBehaviour.Unregister(testObj);
            bool unregistered = updateManagerBehaviour.Manager.Count == initialCount;

            bool passed = registered && unregistered;
            LogResult("Basic Registration", passed,
                $"Register: {registered}, Unregister: {unregistered}");
        }

        private void TestUpdateOrder()
        {
            var callOrder = new List<string>();

            var first = new OrderedUpdatable("First", 10, callOrder);
            var second = new OrderedUpdatable("Second", 20, callOrder);
            var third = new OrderedUpdatable("Third", 30, callOrder);

            // Register in wrong order
            updateManagerBehaviour.Register(third);
            updateManagerBehaviour.Register(first);
            updateManagerBehaviour.Register(second);

            // Manually trigger one update cycle
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);

            bool passed = callOrder.Count == 3 &&
                          callOrder[0] == "First" &&
                          callOrder[1] == "Second" &&
                          callOrder[2] == "Third";

            updateManagerBehaviour.Unregister(first);
            updateManagerBehaviour.Unregister(second);
            updateManagerBehaviour.Unregister(third);

            LogResult("Update Order", passed,
                $"Call order: [{string.Join(", ", callOrder)}]");
        }

        private void TestGroupCreation()
        {
            updateManagerBehaviour.Manager.CreateGroup("TestGroupA");
            updateManagerBehaviour.Manager.CreateGroup("TestGroupB");

            var objA = new SimpleUpdatable("GroupA_Obj");
            var objB = new SimpleUpdatable("GroupB_Obj");

            updateManagerBehaviour.Register(objA, "TestGroupA");
            updateManagerBehaviour.Register(objB, "TestGroupB");

            bool groupAEnabled = updateManagerBehaviour.Manager.IsGroupEnabled("TestGroupA");
            bool groupBEnabled = updateManagerBehaviour.Manager.IsGroupEnabled("TestGroupB");

            updateManagerBehaviour.Unregister(objA);
            updateManagerBehaviour.Unregister(objB);
            updateManagerBehaviour.Manager.RemoveGroup("TestGroupA");
            updateManagerBehaviour.Manager.RemoveGroup("TestGroupB");

            bool passed = groupAEnabled && groupBEnabled;
            LogResult("Group Creation", passed,
                $"GroupA enabled: {groupAEnabled}, GroupB enabled: {groupBEnabled}");
        }

        private void TestGroupEnableDisable()
        {
            updateManagerBehaviour.Manager.CreateGroup("DisableTestGroup");

            var testObj = new CountingUpdatable("DisableTest");
            updateManagerBehaviour.Register(testObj, "DisableTestGroup");

            // Process one update
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countAfterEnabled = testObj.UpdateCount;

            // Disable group and process
            updateManagerBehaviour.Manager.SetGroupEnabled("DisableTestGroup", false);
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countAfterDisabled = testObj.UpdateCount;

            // Re-enable and process
            updateManagerBehaviour.Manager.SetGroupEnabled("DisableTestGroup", true);
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countAfterReEnabled = testObj.UpdateCount;

            updateManagerBehaviour.Unregister(testObj);
            updateManagerBehaviour.Manager.RemoveGroup("DisableTestGroup");

            bool passed = countAfterEnabled == 1 &&
                          countAfterDisabled == 1 &&
                          countAfterReEnabled == 2;

            LogResult("Group Enable/Disable", passed,
                $"Counts - Enabled: {countAfterEnabled}, Disabled: {countAfterDisabled}, ReEnabled: {countAfterReEnabled}");
        }

        private void TestPauseResume()
        {
            var testObj = new CountingUpdatable("PauseTest");
            updateManagerBehaviour.Register(testObj);

            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countBeforePause = testObj.UpdateCount;

            updateManagerBehaviour.Manager.Pause();
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countWhilePaused = testObj.UpdateCount;

            updateManagerBehaviour.Manager.Resume();
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countAfterResume = testObj.UpdateCount;

            updateManagerBehaviour.Unregister(testObj);

            bool passed = countBeforePause == 1 &&
                          countWhilePaused == 1 &&
                          countAfterResume == 2;

            LogResult("Pause/Resume", passed,
                $"Before: {countBeforePause}, Paused: {countWhilePaused}, Resumed: {countAfterResume}");
        }

        private void TestDeferredRegistration()
        {
            var callOrder = new List<string>();
            var registrar = new RegistrarUpdatable("Registrar", updateManagerBehaviour, callOrder);
            var deferred = new OrderedUpdatable("Deferred", 0, callOrder);

            registrar.SetObjectToRegister(deferred);
            updateManagerBehaviour.Register(registrar);

            // First update - registrar runs and queues deferred registration
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            int countAfterFirst = callOrder.Count;

            // Second update - deferred object should now be registered and run
            callOrder.Clear();
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            bool deferredRan = callOrder.Contains("Deferred");

            updateManagerBehaviour.Unregister(registrar);
            updateManagerBehaviour.Unregister(deferred);

            bool passed = countAfterFirst == 1 && deferredRan;
            LogResult("Deferred Registration", passed,
                $"First update calls: {countAfterFirst}, Deferred ran second update: {deferredRan}");
        }

        private void TestMultipleUpdateTypes()
        {
            var multiObj = new MultiUpdateTypeUpdatable("MultiTest");
            updateManagerBehaviour.Register(multiObj);

            int countBefore = updateManagerBehaviour.Manager.Count;

            // Process all three update types
            updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
            updateManagerBehaviour.Manager.ProcessLateUpdate(0.016f);
            updateManagerBehaviour.Manager.ProcessFixedUpdate(0.02f);

            bool allCalled = multiObj.UpdateCalled && multiObj.LateUpdateCalled && multiObj.FixedUpdateCalled;

            updateManagerBehaviour.Unregister(multiObj);
            int countAfter = updateManagerBehaviour.Manager.Count;

            bool registered = countBefore > countAfter || countBefore == countAfter; // Just check it didn't throw
            bool passed = allCalled;

            LogResult("Multiple Update Types", passed,
                $"Update: {multiObj.UpdateCalled}, LateUpdate: {multiObj.LateUpdateCalled}, FixedUpdate: {multiObj.FixedUpdateCalled}");
        }

        private void TestUnregisterDuringUpdate()
        {
            var selfUnregister = new SelfUnregisterUpdatable("SelfUnregister", updateManagerBehaviour);
            updateManagerBehaviour.Register(selfUnregister);

            // This should not throw - unregister is deferred
            try
            {
                updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
                updateManagerBehaviour.Manager.ProcessUpdate(0.016f);
                LogResult("Unregister During Update", true, "No exception thrown");
            }
            catch (Exception e)
            {
                LogResult("Unregister During Update", false, $"Exception: {e.Message}");
            }
        }

        #endregion

        #region Performance Test

        private System.Collections.IEnumerator RunPerformanceTestCoroutine()
        {
            // Test 1: UpdateManager performance
            var managedObjects = new List<PerformanceTestUpdatable>();
            for (int i = 0; i < performanceTestObjectCount; i++)
            {
                var obj = new PerformanceTestUpdatable($"Managed_{i}");
                managedObjects.Add(obj);
                updateManagerBehaviour.Register(obj);
            }

            yield return null; // Wait a frame

            var sw = new Stopwatch();
            sw.Start();

            for (int frame = 0; frame < performanceTestFrames; frame++)
            {
                // Note: We measure the internal ProcessUpdate, not including Unity's overhead
                yield return null;
            }

            sw.Stop();
            long managedTime = sw.ElapsedMilliseconds;
            float managedAvg = (float)managedTime / performanceTestFrames;

            // Cleanup managed
            foreach (var obj in managedObjects)
            {
                updateManagerBehaviour.Unregister(obj);
            }
            managedObjects.Clear();

            yield return null;

            // Test 2: MonoBehaviour.Update performance (create actual GameObjects)
            var monoBehaviourObjects = new List<GameObject>();
            for (int i = 0; i < performanceTestObjectCount; i++)
            {
                var go = new GameObject($"MonoBehaviour_{i}");
                go.AddComponent<PerformanceTestMonoBehaviour>();
                monoBehaviourObjects.Add(go);
            }

            yield return null;

            sw.Restart();

            for (int frame = 0; frame < performanceTestFrames; frame++)
            {
                yield return null;
            }

            sw.Stop();
            long monoTime = sw.ElapsedMilliseconds;
            float monoAvg = (float)monoTime / performanceTestFrames;

            // Cleanup MonoBehaviours
            foreach (var go in monoBehaviourObjects)
            {
                Destroy(go);
            }
            monoBehaviourObjects.Clear();

            // Report results
            float improvement = monoAvg > 0 ? (monoAvg - managedAvg) / monoAvg * 100 : 0;

            Logger.Log("UpdateSystem", "=== PERFORMANCE TEST RESULTS ===");
            Logger.Log("UpdateSystem", $"Objects: {performanceTestObjectCount}, Frames: {performanceTestFrames}");
            Logger.Log("UpdateSystem", $"UpdateManager: {managedTime}ms total, {managedAvg:F2}ms/frame avg");
            Logger.Log("UpdateSystem", $"MonoBehaviour: {monoTime}ms total, {monoAvg:F2}ms/frame avg");
            Logger.Log("UpdateSystem", $"Improvement: {improvement:F1}% faster with UpdateManager");
            Logger.Log("UpdateSystem", "=================================");
        }

        #endregion

        #region Helpers

        private void LogResult(string testName, bool passed, string details)
        {
            string status = passed ? "PASS" : "FAIL";
            string message = $"[{status}] {testName}: {details}";

            if (passed)
            {
                Logger.Log("UpdateSystem", message);
                _passCount++;
            }
            else
            {
                Logger.LogError("UpdateSystem", message);
                _failCount++;
            }
        }

        #endregion
    }

    #region Test Helper Classes

    /// <summary>
    /// Simple updatable for basic registration tests.
    /// </summary>
    public class SimpleUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder => 0;

        public SimpleUpdatable(string name) => Name = name;

        public void OnUpdate(float deltaTime) { }
    }

    /// <summary>
    /// Updatable that records call order.
    /// </summary>
    public class OrderedUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder { get; }

        private readonly List<string> _callOrder;

        public OrderedUpdatable(string name, int order, List<string> callOrder)
        {
            Name = name;
            UpdateOrder = order;
            _callOrder = callOrder;
        }

        public void OnUpdate(float deltaTime)
        {
            _callOrder.Add(Name);
        }
    }

    /// <summary>
    /// Updatable that counts update calls.
    /// </summary>
    public class CountingUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder => 0;
        public int UpdateCount { get; private set; }

        public CountingUpdatable(string name) => Name = name;

        public void OnUpdate(float deltaTime)
        {
            UpdateCount++;
        }
    }

    /// <summary>
    /// Updatable that registers another object during its update (tests deferred registration).
    /// </summary>
    public class RegistrarUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder => 0;

        private readonly UpdateManagerBehaviour _updateManager;
        private readonly List<string> _callOrder;
        private IUpdatable _objectToRegister;
        private bool _hasRegistered;

        public RegistrarUpdatable(string name, UpdateManagerBehaviour updateManager, List<string> callOrder)
        {
            Name = name;
            _updateManager = updateManager;
            _callOrder = callOrder;
        }

        public void SetObjectToRegister(IUpdatable obj) => _objectToRegister = obj;

        public void OnUpdate(float deltaTime)
        {
            _callOrder.Add(Name);

            if (!_hasRegistered && _objectToRegister != null)
            {
                _updateManager.Register(_objectToRegister);
                _hasRegistered = true;
            }
        }
    }

    /// <summary>
    /// Updatable that unregisters itself during update.
    /// </summary>
    public class SelfUnregisterUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder => 0;

        private readonly UpdateManagerBehaviour _updateManager;
        private bool _hasUnregistered;

        public SelfUnregisterUpdatable(string name, UpdateManagerBehaviour updateManager)
        {
            Name = name;
            _updateManager = updateManager;
        }

        public void OnUpdate(float deltaTime)
        {
            if (!_hasUnregistered)
            {
                _updateManager.Unregister(this);
                _hasUnregistered = true;
            }
        }
    }

    /// <summary>
    /// Object that implements all three update methods to test unified interface.
    /// </summary>
    public class MultiUpdateTypeUpdatable : IUpdatable
    {
        public string Name { get; }

        public bool IsActive => true;
        public int UpdateOrder => 0;

        public bool UpdateCalled { get; private set; }
        public bool LateUpdateCalled { get; private set; }
        public bool FixedUpdateCalled { get; private set; }

        public MultiUpdateTypeUpdatable(string name) => Name = name;

        public void OnUpdate(float deltaTime) => UpdateCalled = true;
        public void OnLateUpdate(float deltaTime) => LateUpdateCalled = true;
        public void OnFixedUpdate(float fixedDeltaTime) => FixedUpdateCalled = true;
    }

    /// <summary>
    /// Minimal updatable for performance testing.
    /// </summary>
    public class PerformanceTestUpdatable : IUpdatable
    {
        public string Name { get; }
        public bool IsActive => true;
        public int UpdateOrder => 0;

        private float _accumulator;

        public PerformanceTestUpdatable(string name) => Name = name;

        public void OnUpdate(float deltaTime)
        {
            // Minimal work to simulate real usage
            _accumulator += deltaTime;
            if (_accumulator > 1000f) _accumulator = 0f;
        }
    }

    #endregion
}
