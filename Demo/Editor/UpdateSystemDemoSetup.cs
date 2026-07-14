using HelloDev.Bootstrap.UpdateSystem;
using UnityEditor;
using UnityEngine;

namespace HelloDev.Bootstrap.UpdateSystem.Demo.Editor
{
    /// <summary>
    /// Editor utility to set up the Update System demo scene.
    /// </summary>
    public static class UpdateSystemDemoSetup
    {
        private const string MenuPath = "HelloDev/Update System/Setup Demo Scene";
        private const string VisualDemoMenuPath = "HelloDev/Update System/Setup Visual Demo Scene";

        [MenuItem(MenuPath)]
        public static void SetupDemoScene()
        {
            // Create UpdateManagerBehaviour in scene
            var existingManager = Object.FindObjectOfType<UpdateManagerBehaviour>();
            UpdateManagerBehaviour managerBehaviour;

            if (existingManager != null)
            {
                managerBehaviour = existingManager;
                Debug.Log("UpdateManagerBehaviour already exists in scene.");
            }
            else
            {
                var managerGO = new GameObject("UpdateManager");
                managerBehaviour = managerGO.AddComponent<UpdateManagerBehaviour>();

                // Use SerializedObject to set private serialized fields
                var serializedManager = new SerializedObject(managerBehaviour);
                serializedManager.FindProperty("selfInitialize").boolValue = true;
                serializedManager.ApplyModifiedProperties();

                Undo.RegisterCreatedObjectUndo(managerGO, "Create UpdateManager");
                Debug.Log("Created UpdateManagerBehaviour GameObject.");
            }

            // Create TestRunner in scene
            var existingRunner = Object.FindObjectOfType<UpdateSystemTestRunner>();
            if (existingRunner != null)
            {
                Debug.Log("UpdateSystemTestRunner already exists in scene.");
            }
            else
            {
                var runnerGO = new GameObject("UpdateSystemTestRunner");
                var runner = runnerGO.AddComponent<UpdateSystemTestRunner>();

                // Use SerializedObject to set private serialized fields
                var serializedRunner = new SerializedObject(runner);
                serializedRunner.FindProperty("updateManagerBehaviour").objectReferenceValue = managerBehaviour;
                serializedRunner.ApplyModifiedProperties();

                Undo.RegisterCreatedObjectUndo(runnerGO, "Create TestRunner");
                Debug.Log("Created UpdateSystemTestRunner GameObject.");
            }

            // Create JobsIntegrationTest in scene
            var existingJobsTest = Object.FindObjectOfType<JobsIntegrationTest>();
            if (existingJobsTest != null)
            {
                Debug.Log("JobsIntegrationTest already exists in scene.");
            }
            else
            {
                var jobsGO = new GameObject("JobsIntegrationTest");
                jobsGO.AddComponent<JobsIntegrationTest>();
                Undo.RegisterCreatedObjectUndo(jobsGO, "Create JobsIntegrationTest");
                Debug.Log("Created JobsIntegrationTest GameObject.");
            }

            Debug.Log("=== Update System Demo Scene Setup Complete ===\n" +
                      "1. Enter Play Mode to run UpdateSystem tests automatically\n" +
                      "2. Use Context Menu on JobsIntegrationTest:\n" +
                      "   - 'Run All Jobs Tests' - Runs all benchmarks\n" +
                      "   - 'Run Spatial Query Test' - Find nearest target benchmark\n" +
                      "   - 'Run Steering Test' - Boids-like behavior benchmark\n" +
                      "   - 'Run Batch Size Test' - Optimal batch size comparison\n" +
                      "   - 'Run Transform Movement Test' - IJobParallelForTransform benchmark\n" +
                      "3. Check Console for test results (uses [UpdateSystem] logger)");

            Selection.activeObject = Object.FindObjectOfType<UpdateSystemTestRunner>()?.gameObject;
        }

        [MenuItem(VisualDemoMenuPath)]
        public static void SetupVisualDemoScene()
        {
            // Create UpdateManagerBehaviour in scene
            var existingManager = Object.FindObjectOfType<UpdateManagerBehaviour>();
            UpdateManagerBehaviour managerBehaviour;

            if (existingManager != null)
            {
                managerBehaviour = existingManager;
                Debug.Log("UpdateManagerBehaviour already exists in scene.");
            }
            else
            {
                var managerGO = new GameObject("UpdateManager");
                managerBehaviour = managerGO.AddComponent<UpdateManagerBehaviour>();

                var serializedManager = new SerializedObject(managerBehaviour);
                serializedManager.FindProperty("selfInitialize").boolValue = true;
                serializedManager.ApplyModifiedProperties();

                Undo.RegisterCreatedObjectUndo(managerGO, "Create UpdateManager");
                Debug.Log("Created UpdateManagerBehaviour GameObject.");
            }

            // Create JobsVisualDemo in scene
            var existingVisualDemo = Object.FindObjectOfType<JobsVisualDemo>();
            if (existingVisualDemo != null)
            {
                Debug.Log("JobsVisualDemo already exists in scene.");
            }
            else
            {
                var visualDemoGO = new GameObject("JobsVisualDemo");
                var visualDemo = visualDemoGO.AddComponent<JobsVisualDemo>();

                // Set up the updateManager reference
                var serializedDemo = new SerializedObject(visualDemo);
                serializedDemo.FindProperty("updateManager").objectReferenceValue = managerBehaviour;
                serializedDemo.FindProperty("ballCount").intValue = 500;
                serializedDemo.FindProperty("spawnRadius").floatValue = 20f;
                serializedDemo.FindProperty("maxSpeed").floatValue = 10f;
                serializedDemo.FindProperty("maxSteerForce").floatValue = 5f;
                serializedDemo.FindProperty("separationRadius").floatValue = 2f;
                serializedDemo.FindProperty("separationWeight").floatValue = 1.5f;
                serializedDemo.FindProperty("seekWeight").floatValue = 1f;

                // Create a speed gradient (slow=blue, fast=red)
                var gradient = new Gradient();
                gradient.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(new Color(0.2f, 0.4f, 1f), 0f),   // Blue (slow)
                        new GradientColorKey(new Color(1f, 1f, 0.2f), 0.5f),   // Yellow (medium)
                        new GradientColorKey(new Color(1f, 0.3f, 0.2f), 1f)    // Red (fast)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(1f, 1f)
                    }
                );

                // Note: Gradients can't be set via SerializedProperty easily,
                // but the default will work. User can customize in inspector.

                serializedDemo.ApplyModifiedProperties();

                Undo.RegisterCreatedObjectUndo(visualDemoGO, "Create JobsVisualDemo");
                Debug.Log("Created JobsVisualDemo GameObject.");
            }

            Debug.Log("=== Jobs Visual Demo Scene Setup Complete ===\n" +
                      "1. Enter Play Mode to see balls chase your mouse\n" +
                      "2. Move mouse to change target position\n" +
                      "3. Balls use Jobs + Burst for:\n" +
                      "   - Steering (seek target + separation from neighbors)\n" +
                      "   - Transform movement (IJobParallelForTransform)\n" +
                      "4. Adjust parameters in JobsVisualDemo inspector:\n" +
                      "   - Ball Count: Number of entities\n" +
                      "   - Max Speed / Steer Force: Movement dynamics\n" +
                      "   - Separation Radius/Weight: Boids behavior\n" +
                      "5. Uses [UpdateSystem] logger for diagnostics");

            Selection.activeObject = Object.FindObjectOfType<JobsVisualDemo>()?.gameObject;
        }
    }
}
