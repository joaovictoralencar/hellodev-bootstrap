using System.Diagnostics;
using HelloDev.Logging;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;
using Logger = HelloDev.Logging.Logger;
using Random = Unity.Mathematics.Random;

namespace HelloDev.Bootstrap.UpdateSystem.Demo
{
    /// <summary>
    /// Comprehensive Jobs integration test for the Update System.
    /// Demonstrates realistic workloads where Jobs + Burst provide significant benefits.
    ///
    /// Based on patterns from:
    /// - Unity's official Job System documentation
    /// - Real-world use cases (boids, spatial queries, steering)
    /// - Burst compiler optimization patterns
    /// </summary>
    public class JobsIntegrationTest : MonoBehaviour
    {
        [Header("Test Settings")]
        [Tooltip("Number of entities to process. Higher = more noticeable parallel gains.")]
        [SerializeField] private int entityCount = 10000;

        [Tooltip("Number of frames/iterations to run each test.")]
        [SerializeField] private int iterations = 100;

        [ContextMenu("Run All Jobs Tests")]
        public void RunAllTests()
        {
            Logger.Log("UpdateSystem", "=== JOBS INTEGRATION TESTS ===");
            Logger.Log("UpdateSystem", $"Entities: {entityCount}, Iterations: {iterations}");
            Logger.Log("UpdateSystem", "");

            RunSpatialQueryTest();
            RunSteeringTest();
            RunBatchSizeTest();
            RunTransformMovementTest();

            Logger.Log("UpdateSystem", "");
            Logger.Log("UpdateSystem", "=== ALL JOBS TESTS COMPLETE ===");
        }

        [ContextMenu("Run Spatial Query Test")]
        public void RunSpatialQueryTest()
        {
            Logger.Log("UpdateSystem", "--- SPATIAL QUERY TEST (Find Nearest) ---");

            // Generate random positions
            var positions = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var targets = new NativeArray<float3>(100, Allocator.TempJob); // 100 targets to search
            var results = new NativeArray<int>(entityCount, Allocator.TempJob);

            var random = new Random(12345);
            for (int i = 0; i < entityCount; i++)
                positions[i] = random.NextFloat3() * 1000f;
            for (int i = 0; i < 100; i++)
                targets[i] = random.NextFloat3() * 1000f;

            var sw = new Stopwatch();

            // Sequential test
            sw.Start();
            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < entityCount; i++)
                {
                    float minDist = float.MaxValue;
                    int nearest = 0;
                    for (int t = 0; t < targets.Length; t++)
                    {
                        float dist = math.distancesq(positions[i], targets[t]);
                        if (dist < minDist)
                        {
                            minDist = dist;
                            nearest = t;
                        }
                    }
                    results[i] = nearest;
                }
            }
            sw.Stop();
            float sequentialMs = sw.ElapsedMilliseconds;

            // Parallel Jobs test (with Burst)
            sw.Restart();
            for (int iter = 0; iter < iterations; iter++)
            {
                var job = new FindNearestJob
                {
                    Positions = positions,
                    Targets = targets,
                    Results = results
                };
                job.Schedule(entityCount, 64).Complete();
            }
            sw.Stop();
            float parallelMs = sw.ElapsedMilliseconds;

            float speedup = sequentialMs / math.max(parallelMs, 0.001f);

            Logger.Log("UpdateSystem", $"Sequential: {sequentialMs}ms");
            Logger.Log("UpdateSystem", $"Parallel+Burst: {parallelMs}ms");
            Logger.Log("UpdateSystem", $"Speedup: {speedup:F1}x faster");

            positions.Dispose();
            targets.Dispose();
            results.Dispose();
        }

        [ContextMenu("Run Steering Test")]
        public void RunSteeringTest()
        {
            Logger.Log("UpdateSystem", "--- STEERING/BOIDS TEST ---");

            // Double-buffering: read from input, write to output, then swap
            var positionsA = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var positionsB = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var velocitiesA = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var velocitiesB = new NativeArray<float3>(entityCount, Allocator.TempJob);

            var random = new Random(54321);
            for (int i = 0; i < entityCount; i++)
            {
                positionsA[i] = random.NextFloat3() * 100f;
                velocitiesA[i] = math.normalize(random.NextFloat3() - 0.5f) * 5f;
            }

            float3 target = new float3(50f, 50f, 50f);
            float deltaTime = 0.016f;
            var sw = new Stopwatch();

            // Sequential test (doesn't need double-buffering since it's single-threaded)
            sw.Start();
            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < entityCount; i++)
                {
                    // Seek behavior
                    float3 desired = math.normalize(target - positionsA[i]) * 10f;
                    float3 steer = desired - velocitiesA[i];
                    steer = math.normalize(steer) * math.min(math.length(steer), 5f);

                    // Separation (simplified - check distance to neighbors)
                    float3 separation = float3.zero;
                    for (int j = math.max(0, i - 10); j < math.min(entityCount, i + 10); j++)
                    {
                        if (i != j)
                        {
                            float dist = math.distance(positionsA[i], positionsA[j]);
                            if (dist < 5f && dist > 0.001f)
                            {
                                separation += (positionsA[i] - positionsA[j]) / dist;
                            }
                        }
                    }

                    float3 accel = steer + separation * 0.5f;
                    velocitiesA[i] += accel * deltaTime;
                    velocitiesA[i] = math.normalize(velocitiesA[i]) * math.min(math.length(velocitiesA[i]), 10f);
                    positionsA[i] += velocitiesA[i] * deltaTime;
                }
            }
            sw.Stop();
            float sequentialMs = sw.ElapsedMilliseconds;

            // Reset data
            random = new Random(54321);
            for (int i = 0; i < entityCount; i++)
            {
                positionsA[i] = random.NextFloat3() * 100f;
                velocitiesA[i] = math.normalize(random.NextFloat3() - 0.5f) * 5f;
            }

            // Parallel Jobs test (without Burst - for comparison)
            // Uses double-buffering: read from A, write to B, then swap
            sw.Restart();
            for (int iter = 0; iter < iterations; iter++)
            {
                bool useAAsInput = (iter % 2) == 0;
                var inputPos = useAAsInput ? positionsA : positionsB;
                var outputPos = useAAsInput ? positionsB : positionsA;
                var inputVel = useAAsInput ? velocitiesA : velocitiesB;
                var outputVel = useAAsInput ? velocitiesB : velocitiesA;

                var job = new SteeringJobNoBurst
                {
                    InputPositions = inputPos,
                    OutputPositions = outputPos,
                    InputVelocities = inputVel,
                    OutputVelocities = outputVel,
                    Target = target,
                    DeltaTime = deltaTime,
                    EntityCount = entityCount
                };
                job.Schedule(entityCount, 64).Complete();
            }
            sw.Stop();
            float parallelNoBurstMs = sw.ElapsedMilliseconds;

            // Reset data again
            random = new Random(54321);
            for (int i = 0; i < entityCount; i++)
            {
                positionsA[i] = random.NextFloat3() * 100f;
                velocitiesA[i] = math.normalize(random.NextFloat3() - 0.5f) * 5f;
            }

            // Parallel Jobs test (with Burst)
            sw.Restart();
            for (int iter = 0; iter < iterations; iter++)
            {
                bool useAAsInput = (iter % 2) == 0;
                var inputPos = useAAsInput ? positionsA : positionsB;
                var outputPos = useAAsInput ? positionsB : positionsA;
                var inputVel = useAAsInput ? velocitiesA : velocitiesB;
                var outputVel = useAAsInput ? velocitiesB : velocitiesA;

                var job = new SteeringJob
                {
                    InputPositions = inputPos,
                    OutputPositions = outputPos,
                    InputVelocities = inputVel,
                    OutputVelocities = outputVel,
                    Target = target,
                    DeltaTime = deltaTime,
                    EntityCount = entityCount
                };
                job.Schedule(entityCount, 64).Complete();
            }
            sw.Stop();
            float parallelBurstMs = sw.ElapsedMilliseconds;

            float noBurstSpeedup = sequentialMs / math.max(parallelNoBurstMs, 0.001f);
            float burstSpeedup = sequentialMs / math.max(parallelBurstMs, 0.001f);

            Logger.Log("UpdateSystem", $"Sequential: {sequentialMs}ms");
            Logger.Log("UpdateSystem", $"Parallel (no Burst): {parallelNoBurstMs}ms ({noBurstSpeedup:F1}x)");
            Logger.Log("UpdateSystem", $"Parallel + Burst: {parallelBurstMs}ms ({burstSpeedup:F1}x)");

            positionsA.Dispose();
            positionsB.Dispose();
            velocitiesA.Dispose();
            velocitiesB.Dispose();
        }

        [ContextMenu("Run Batch Size Test")]
        public void RunBatchSizeTest()
        {
            Logger.Log("UpdateSystem", "--- BATCH SIZE COMPARISON ---");

            var positions = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var velocities = new NativeArray<float3>(entityCount, Allocator.TempJob);
            var results = new NativeArray<float3>(entityCount, Allocator.TempJob);

            var random = new Random(99999);
            for (int i = 0; i < entityCount; i++)
            {
                positions[i] = random.NextFloat3() * 100f;
                velocities[i] = random.NextFloat3() * 10f;
            }

            var sw = new Stopwatch();
            int[] batchSizes = { 1, 32, 64, 128 };
            float[] times = new float[4];

            for (int b = 0; b < batchSizes.Length; b++)
            {
                sw.Restart();
                for (int iter = 0; iter < iterations; iter++)
                {
                    var job = new SimpleMathJob
                    {
                        Positions = positions,
                        Velocities = velocities,
                        Results = results,
                        DeltaTime = 0.016f
                    };
                    job.Schedule(entityCount, batchSizes[b]).Complete();
                }
                sw.Stop();
                times[b] = sw.ElapsedMilliseconds;
            }

            Logger.Log("UpdateSystem", $"Batch 1: {times[0]}ms (fine-grained, more overhead)");
            Logger.Log("UpdateSystem", $"Batch 32: {times[1]}ms");
            Logger.Log("UpdateSystem", $"Batch 64: {times[2]}ms");
            Logger.Log("UpdateSystem", $"Batch 128: {times[3]}ms (coarse-grained, less overhead)");

            float bestTime = math.min(math.min(times[0], times[1]), math.min(times[2], times[3]));
            string bestBatch = times[0] == bestTime ? "1" : times[1] == bestTime ? "32" : times[2] == bestTime ? "64" : "128";
            Logger.Log("UpdateSystem", $"Optimal batch size for this workload: {bestBatch}");

            positions.Dispose();
            velocities.Dispose();
            results.Dispose();
        }

        [ContextMenu("Run Transform Movement Test")]
        public void RunTransformMovementTest()
        {
            Logger.Log("UpdateSystem", "--- TRANSFORM MOVEMENT TEST (IJobParallelForTransform) ---");

            // Use fewer objects for transform test since we're creating actual GameObjects
            int transformCount = math.min(entityCount, 5000);

            // Create GameObjects
            var gameObjects = new GameObject[transformCount];
            var transforms = new Transform[transformCount];

            for (int i = 0; i < transformCount; i++)
            {
                gameObjects[i] = new GameObject($"TransformTest_{i}");
                gameObjects[i].hideFlags = HideFlags.HideAndDontSave;
                transforms[i] = gameObjects[i].transform;
                transforms[i].position = UnityEngine.Random.insideUnitSphere * 100f;
            }

            // Create velocities
            var velocities = new NativeArray<float3>(transformCount, Allocator.TempJob);
            var random = new Random(77777);
            for (int i = 0; i < transformCount; i++)
            {
                velocities[i] = math.normalize(random.NextFloat3() - 0.5f) * 5f;
            }

            var sw = new Stopwatch();
            float deltaTime = 0.016f;

            // Sequential test - move transforms on main thread
            sw.Start();
            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < transformCount; i++)
                {
                    Vector3 pos = transforms[i].position;
                    Vector3 vel = velocities[i];

                    // Orbit around center
                    Vector3 toCenter = -pos;
                    float dist = toCenter.magnitude;
                    if (dist > 0.001f)
                    {
                        Vector3 tangent = Vector3.Cross(toCenter.normalized, Vector3.up).normalized;
                        vel = Vector3.Lerp(vel, tangent * 5f, deltaTime * 2f);
                    }

                    pos += vel * deltaTime;

                    // Boundary wrap
                    if (pos.magnitude > 100f)
                        pos = pos.normalized * -99f;

                    transforms[i].position = pos;
                    velocities[i] = vel;
                }
            }
            sw.Stop();
            float sequentialMs = sw.ElapsedMilliseconds;

            // Reset positions
            for (int i = 0; i < transformCount; i++)
            {
                transforms[i].position = UnityEngine.Random.insideUnitSphere * 100f;
            }
            random = new Random(77777);
            for (int i = 0; i < transformCount; i++)
            {
                velocities[i] = math.normalize(random.NextFloat3() - 0.5f) * 5f;
            }

            // Parallel test using TransformAccessArray
            var transformAccessArray = new TransformAccessArray(transforms);

            sw.Restart();
            for (int iter = 0; iter < iterations; iter++)
            {
                var job = new TransformMovementJob
                {
                    Velocities = velocities,
                    DeltaTime = deltaTime
                };
                job.Schedule(transformAccessArray).Complete();
            }
            sw.Stop();
            float parallelMs = sw.ElapsedMilliseconds;

            float speedup = sequentialMs / math.max(parallelMs, 0.001f);

            Logger.Log("UpdateSystem", $"Objects: {transformCount}");
            Logger.Log("UpdateSystem", $"Sequential: {sequentialMs}ms");
            Logger.Log("UpdateSystem", $"Parallel (IJobParallelForTransform): {parallelMs}ms");
            Logger.Log("UpdateSystem", $"Speedup: {speedup:F1}x faster");

            // Cleanup
            transformAccessArray.Dispose();
            velocities.Dispose();
            for (int i = 0; i < transformCount; i++)
            {
                DestroyImmediate(gameObjects[i]);
            }
        }

        #region Job Structs

        /// <summary>
        /// Spatial query job - finds nearest target for each entity.
        /// This is a common pattern in AI (finding nearest enemy, pickup, etc.)
        /// </summary>
        [BurstCompile]
        private struct FindNearestJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float3> Targets;
            [WriteOnly] public NativeArray<int> Results;

            public void Execute(int index)
            {
                float3 pos = Positions[index];
                float minDist = float.MaxValue;
                int nearest = 0;

                for (int t = 0; t < Targets.Length; t++)
                {
                    float dist = math.distancesq(pos, Targets[t]);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        nearest = t;
                    }
                }
                Results[index] = nearest;
            }
        }

        /// <summary>
        /// Steering job with Burst compilation.
        /// Simulates boids-like behavior with seek and separation.
        /// Uses double-buffering to avoid race conditions when reading neighbor positions.
        /// </summary>
        [BurstCompile]
        private struct SteeringJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> InputPositions;
            [WriteOnly] public NativeArray<float3> OutputPositions;
            [ReadOnly] public NativeArray<float3> InputVelocities;
            [WriteOnly] public NativeArray<float3> OutputVelocities;

            [ReadOnly] public float3 Target;
            [ReadOnly] public float DeltaTime;
            [ReadOnly] public int EntityCount;

            public void Execute(int index)
            {
                float3 pos = InputPositions[index];
                float3 vel = InputVelocities[index];

                // Seek behavior
                float3 desired = math.normalizesafe(Target - pos) * 10f;
                float3 steer = desired - vel;
                float steerMag = math.length(steer);
                if (steerMag > 0.001f)
                    steer = (steer / steerMag) * math.min(steerMag, 5f);

                // Separation (check nearby neighbors - safe because InputPositions is ReadOnly)
                float3 separation = float3.zero;
                int start = math.max(0, index - 10);
                int end = math.min(EntityCount, index + 10);

                for (int j = start; j < end; j++)
                {
                    if (index != j)
                    {
                        float3 diff = pos - InputPositions[j];
                        float dist = math.length(diff);
                        if (dist < 5f && dist > 0.001f)
                        {
                            separation += diff / dist;
                        }
                    }
                }

                float3 accel = steer + separation * 0.5f;

                // Update velocity and position
                vel += accel * DeltaTime;
                float velMag = math.length(vel);
                if (velMag > 0.001f)
                    vel = (vel / velMag) * math.min(velMag, 10f);

                OutputVelocities[index] = vel;
                OutputPositions[index] = pos + vel * DeltaTime;
            }
        }

        /// <summary>
        /// Same steering job without Burst for comparison.
        /// Uses double-buffering to avoid race conditions.
        /// </summary>
        private struct SteeringJobNoBurst : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> InputPositions;
            [WriteOnly] public NativeArray<float3> OutputPositions;
            [ReadOnly] public NativeArray<float3> InputVelocities;
            [WriteOnly] public NativeArray<float3> OutputVelocities;

            [ReadOnly] public float3 Target;
            [ReadOnly] public float DeltaTime;
            [ReadOnly] public int EntityCount;

            public void Execute(int index)
            {
                float3 pos = InputPositions[index];
                float3 vel = InputVelocities[index];

                float3 desired = math.normalizesafe(Target - pos) * 10f;
                float3 steer = desired - vel;
                float steerMag = math.length(steer);
                if (steerMag > 0.001f)
                    steer = (steer / steerMag) * math.min(steerMag, 5f);

                float3 separation = float3.zero;
                int start = math.max(0, index - 10);
                int end = math.min(EntityCount, index + 10);

                for (int j = start; j < end; j++)
                {
                    if (index != j)
                    {
                        float3 diff = pos - InputPositions[j];
                        float dist = math.length(diff);
                        if (dist < 5f && dist > 0.001f)
                        {
                            separation += diff / dist;
                        }
                    }
                }

                float3 accel = steer + separation * 0.5f;

                vel += accel * DeltaTime;
                float velMag = math.length(vel);
                if (velMag > 0.001f)
                    vel = (vel / velMag) * math.min(velMag, 10f);

                OutputVelocities[index] = vel;
                OutputPositions[index] = pos + vel * DeltaTime;
            }
        }

        /// <summary>
        /// Simple math job for batch size testing.
        /// </summary>
        [BurstCompile]
        private struct SimpleMathJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float3> Velocities;
            [WriteOnly] public NativeArray<float3> Results;
            [ReadOnly] public float DeltaTime;

            public void Execute(int index)
            {
                float3 pos = Positions[index];
                float3 vel = Velocities[index];

                // Simulate some real work
                float3 newPos = pos + vel * DeltaTime;
                float dist = math.length(newPos);
                float3 normalized = math.normalizesafe(newPos);
                float dot = math.dot(normalized, vel);

                Results[index] = newPos * dot / (dist + 1f);
            }
        }

        /// <summary>
        /// Transform movement job using IJobParallelForTransform.
        /// Moves actual Unity transforms in parallel - ideal for large groups of moving objects.
        /// Note: Transforms in the same hierarchy are processed on the same thread to avoid race conditions.
        /// </summary>
        [BurstCompile]
        private struct TransformMovementJob : IJobParallelForTransform
        {
            public NativeArray<float3> Velocities;
            [ReadOnly] public float DeltaTime;

            public void Execute(int index, TransformAccess transform)
            {
                float3 pos = transform.position;
                float3 vel = Velocities[index];

                // Orbit around center
                float3 toCenter = -pos;
                float dist = math.length(toCenter);
                if (dist > 0.001f)
                {
                    float3 tangent = math.normalize(math.cross(math.normalize(toCenter), new float3(0, 1, 0)));
                    vel = math.lerp(vel, tangent * 5f, DeltaTime * 2f);
                }

                pos += vel * DeltaTime;

                // Boundary wrap
                if (math.length(pos) > 100f)
                    pos = math.normalize(pos) * -99f;

                transform.position = pos;
                Velocities[index] = vel;
            }
        }

        #endregion
    }

    #region Future Jobs Interfaces (Reference Implementation)

    /// <summary>
    /// Interface for objects that want job-based parallel updates.
    /// NOT YET IMPLEMENTED IN UpdateManager - this is for future reference.
    /// </summary>
    /// <typeparam name="T">The job struct type.</typeparam>
    public interface IJobUpdatable<T> where T : struct, IJob
    {
        /// <summary>
        /// Creates the job struct for this frame's update.
        /// </summary>
        T CreateUpdateJob(float deltaTime);

        /// <summary>
        /// Called after the job completes to read results.
        /// </summary>
        void OnJobComplete(T job);
    }

    /// <summary>
    /// Interface for objects needing transform access in jobs.
    /// NOT YET IMPLEMENTED IN UpdateManager - this is for future reference.
    /// </summary>
    /// <typeparam name="T">The job struct type.</typeparam>
    public interface ITransformJobUpdatable<T> where T : struct, IJobParallelForTransform
    {
        /// <summary>
        /// Creates the transform job struct for this frame's update.
        /// </summary>
        T CreateTransformJob(float deltaTime);

        /// <summary>
        /// Called after the transform job completes.
        /// </summary>
        void OnTransformJobComplete(T job);
    }

    #endregion
}
