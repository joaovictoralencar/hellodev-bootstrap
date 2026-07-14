using System;
using HelloDev.Logging;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Jobs;
using Logger = HelloDev.Logging.Logger;
using Random = Unity.Mathematics.Random;

namespace HelloDev.Bootstrap.UpdateSystem.Demo
{
    /// <summary>
    /// Interactive visual demo showing the UpdateSystem with Unity Jobs integration.
    /// Spawns balls that chase the mouse using parallel jobs for:
    /// - Spatial queries (find nearest to target)
    /// - Steering/boids behavior (seek + separation)
    /// - Transform movement (IJobParallelForTransform)
    /// </summary>
    public class JobsVisualDemo : MonoBehaviour, IUpdatable
    {
        [Header("References")]
        [SerializeField] private UpdateManagerBehaviour updateManager;
        [SerializeField] private Camera mainCamera;

        [Header("Spawn Settings")]
        [SerializeField] private int ballCount = 500;
        [SerializeField] private float spawnRadius = 20f;
        [SerializeField] private GameObject ballPrefab;

        [Header("Movement Settings")]
        [SerializeField] private float maxSpeed = 10f;
        [SerializeField] private float maxSteerForce = 5f;
        [SerializeField] private float separationRadius = 2f;
        [SerializeField] private float separationWeight = 1.5f;
        [SerializeField] private float seekWeight = 1f;
        [SerializeField] private float stoppingDistance = 3f;
        [SerializeField] private float arrivalSlowdownDistance = 8f;

        [Header("Visual Settings")]
        [SerializeField] private Gradient speedGradient;

        // IUpdateSystemEntry implementation
        public bool IsActive => _isInitialized && enabled;
        public int UpdateOrder => 0;

        // Runtime data
        private bool _isInitialized;
        private Transform[] _ballTransforms;
        private Renderer[] _ballRenderers;
        private MaterialPropertyBlock _propertyBlock;

        // Native arrays for jobs
        private NativeArray<float3> _positions;
        private NativeArray<float3> _velocities;
        private NativeArray<float3> _newVelocities;
        private TransformAccessArray _transformAccessArray;

        // Target (mouse position)
        private float3 _targetPosition;

        private void OnEnable()
        {
            if (updateManager != null)
            {
                updateManager.Register(this);
            }
        }

        private void OnDisable()
        {
            if (updateManager != null)
            {
                updateManager.Unregister(this);
            }
        }

        private void Start()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        [ContextMenu("Initialize Demo")]
        public void Initialize()
        {
            if (_isInitialized)
            {
                Cleanup();
            }

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            // Initialize property block for efficient material updates
            _propertyBlock = new MaterialPropertyBlock();

            // Create ball prefab if not assigned
            if (ballPrefab == null)
            {
                ballPrefab = CreateDefaultBallPrefab();
            }

            // Spawn balls
            _ballTransforms = new Transform[ballCount];
            _ballRenderers = new Renderer[ballCount];

            var random = new Random((uint)DateTime.Now.Ticks);

            for (int i = 0; i < ballCount; i++)
            {
                var ball = Instantiate(ballPrefab, transform);
                ball.name = $"Ball_{i}";

                // Random position within spawn radius
                float3 randomPos = random.NextFloat3Direction() * random.NextFloat(0f, spawnRadius);
                ball.transform.position = new Vector3(randomPos.x, randomPos.y, randomPos.z);

                _ballTransforms[i] = ball.transform;
                _ballRenderers[i] = ball.GetComponent<Renderer>();
            }

            // Initialize native arrays
            _positions = new NativeArray<float3>(ballCount, Allocator.Persistent);
            _velocities = new NativeArray<float3>(ballCount, Allocator.Persistent);
            _newVelocities = new NativeArray<float3>(ballCount, Allocator.Persistent);

            // Initialize velocities with small random values
            for (int i = 0; i < ballCount; i++)
            {
                _positions[i] = _ballTransforms[i].position;
                _velocities[i] = random.NextFloat3Direction() * random.NextFloat(0.1f, 1f);
            }

            // Create transform access array
            _transformAccessArray = new TransformAccessArray(_ballTransforms);

            _isInitialized = true;
            Logger.Log("UpdateSystem", $"JobsVisualDemo initialized with {ballCount} balls");
        }

        [ContextMenu("Cleanup Demo")]
        public void Cleanup()
        {
            if (!_isInitialized) return;

            // Dispose native arrays
            if (_positions.IsCreated) _positions.Dispose();
            if (_velocities.IsCreated) _velocities.Dispose();
            if (_newVelocities.IsCreated) _newVelocities.Dispose();
            if (_transformAccessArray.isCreated) _transformAccessArray.Dispose();

            // Destroy balls
            if (_ballTransforms != null)
            {
                foreach (var t in _ballTransforms)
                {
                    if (t != null)
                    {
                        Destroy(t.gameObject);
                    }
                }
            }

            _ballTransforms = null;
            _ballRenderers = null;
            _isInitialized = false;

            Logger.Log("UpdateSystem", "JobsVisualDemo cleaned up");
        }

        /// <summary>
        /// Called by UpdateManager each frame.
        /// Uses Jobs for parallel computation of steering and movement.
        /// </summary>
        public void OnUpdate(float deltaTime)
        {
            if (!_isInitialized) return;

            // Update target position from mouse
            UpdateTargetFromMouse();

            // Step 1: Calculate steering velocities using parallel job
            var steeringJob = new SteeringJob
            {
                Positions = _positions,
                Velocities = _velocities,
                NewVelocities = _newVelocities,
                Target = _targetPosition,
                MaxSpeed = maxSpeed,
                MaxSteerForce = maxSteerForce,
                SeparationRadius = separationRadius,
                SeparationWeight = separationWeight,
                SeekWeight = seekWeight,
                StoppingDistance = stoppingDistance,
                ArrivalSlowdownDistance = arrivalSlowdownDistance,
                DeltaTime = deltaTime,
                EntityCount = ballCount
            };

            var steeringHandle = steeringJob.Schedule(ballCount, 64);

            // Step 2: Apply velocities to transforms using parallel transform job
            var movementJob = new MovementJob
            {
                Velocities = _newVelocities,
                Positions = _positions,
                DeltaTime = deltaTime
            };

            var movementHandle = movementJob.Schedule(_transformAccessArray, steeringHandle);
            movementHandle.Complete();

            // Copy new velocities to current velocities for next frame
            NativeArray<float3>.Copy(_newVelocities, _velocities);

            // Update visual colors based on speed (optional, can be disabled for more performance)
            UpdateBallColors();
        }

        private void UpdateTargetFromMouse()
        {
            if (mainCamera == null) return;
            if (Mouse.current == null) return;

            // Get mouse position in world space using new Input System
            Vector3 mousePos = Mouse.current.position.ReadValue();
            mousePos.z = 15f; // Distance from camera

            _targetPosition = mainCamera.ScreenToWorldPoint(mousePos);
        }

        private void UpdateBallColors()
        {
            if (speedGradient == null || _ballRenderers == null) return;

            for (int i = 0; i < ballCount; i++)
            {
                if (_ballRenderers[i] == null) continue;

                float speed = math.length(_velocities[i]);
                float normalizedSpeed = math.saturate(speed / maxSpeed);
                Color color = speedGradient.Evaluate(normalizedSpeed);

                _ballRenderers[i].GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor("_Color", color);
                _ballRenderers[i].SetPropertyBlock(_propertyBlock);
            }
        }

        private GameObject CreateDefaultBallPrefab()
        {
            var prefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            prefab.transform.localScale = Vector3.one * 0.5f;
            prefab.SetActive(false);

            // Remove collider for performance
            var collider = prefab.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            return prefab;
        }

        #region Job Structs

        /// <summary>
        /// Parallel job that calculates steering behavior:
        /// - Seek: Move towards target with arrival slowdown
        /// - Separation: Avoid nearby neighbors
        /// - Stopping: Stop when within stopping distance
        /// </summary>
        [BurstCompile]
        private struct SteeringJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float3> Velocities;
            [WriteOnly] public NativeArray<float3> NewVelocities;

            [ReadOnly] public float3 Target;
            [ReadOnly] public float MaxSpeed;
            [ReadOnly] public float MaxSteerForce;
            [ReadOnly] public float SeparationRadius;
            [ReadOnly] public float SeparationWeight;
            [ReadOnly] public float SeekWeight;
            [ReadOnly] public float StoppingDistance;
            [ReadOnly] public float ArrivalSlowdownDistance;
            [ReadOnly] public float DeltaTime;
            [ReadOnly] public int EntityCount;

            public void Execute(int index)
            {
                float3 pos = Positions[index];
                float3 vel = Velocities[index];

                // Seek behavior with arrival - steer towards target, slow down when approaching
                float3 toTarget = Target - pos;
                float distToTarget = math.length(toTarget);
                float3 seekForce = float3.zero;

                if (distToTarget > StoppingDistance)
                {
                    // Calculate desired speed based on distance (arrival behavior)
                    float desiredSpeed = MaxSpeed;
                    if (distToTarget < ArrivalSlowdownDistance)
                    {
                        // Linearly reduce speed as we approach stopping distance
                        float t = (distToTarget - StoppingDistance) / (ArrivalSlowdownDistance - StoppingDistance);
                        desiredSpeed = MaxSpeed * math.saturate(t);
                    }

                    float3 desired = (toTarget / distToTarget) * desiredSpeed;
                    seekForce = desired - vel;
                    seekForce = LimitMagnitude(seekForce, MaxSteerForce);
                }
                else
                {
                    // Within stopping distance - apply braking force
                    seekForce = -vel * 2f; // Brake towards zero velocity
                }

                // Separation behavior - avoid neighbors
                float3 separationForce = float3.zero;
                int neighborCount = 0;

                for (int j = 0; j < EntityCount; j++)
                {
                    if (index == j) continue;

                    float3 diff = pos - Positions[j];
                    float dist = math.length(diff);

                    if (dist < SeparationRadius && dist > 0.001f)
                    {
                        // Weight by distance (closer = stronger repulsion)
                        separationForce += (diff / dist) * (1f - dist / SeparationRadius);
                        neighborCount++;
                    }
                }

                if (neighborCount > 0)
                {
                    separationForce /= neighborCount;
                    separationForce = LimitMagnitude(separationForce, MaxSteerForce);
                }

                // Combine forces
                float3 totalForce = seekForce * SeekWeight + separationForce * SeparationWeight;

                // Apply force to velocity
                vel += totalForce * DeltaTime;

                // Limit velocity based on distance to target
                float currentMaxSpeed = MaxSpeed;
                if (distToTarget < ArrivalSlowdownDistance)
                {
                    float t = (distToTarget - StoppingDistance) / (ArrivalSlowdownDistance - StoppingDistance);
                    currentMaxSpeed = MaxSpeed * math.saturate(t);
                }
                vel = LimitMagnitude(vel, math.max(currentMaxSpeed, 0.1f));

                NewVelocities[index] = vel;
            }

            private float3 LimitMagnitude(float3 v, float max)
            {
                float mag = math.length(v);
                if (mag > max && mag > 0.001f)
                {
                    return (v / mag) * max;
                }
                return v;
            }
        }

        /// <summary>
        /// Parallel transform job that applies velocities to transforms.
        /// </summary>
        [BurstCompile]
        private struct MovementJob : IJobParallelForTransform
        {
            [ReadOnly] public NativeArray<float3> Velocities;
            public NativeArray<float3> Positions;
            [ReadOnly] public float DeltaTime;

            public void Execute(int index, TransformAccess transform)
            {
                float3 pos = transform.position;
                pos += Velocities[index] * DeltaTime;

                transform.position = pos;
                Positions[index] = pos;

                // Optional: Rotate to face movement direction
                if (math.lengthsq(Velocities[index]) > 0.01f)
                {
                    transform.rotation = quaternion.LookRotationSafe(Velocities[index], new float3(0, 1, 0));
                }
            }
        }

        #endregion
    }
}
