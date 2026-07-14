# HelloDev Bootstrap

A modular, AAA-quality system initialization framework for Unity. Provides centralized control over system initialization order while maintaining package independence for Asset Store distribution.

## Features

- **Named Groups** - Organize systems into logical groups like "Essentials", "UI", "Content"
- **Single Entry Point** - One place to control all system initialization
- **Explicit Ordering** - Groups and systems within groups are initialized in list order
- **Async Support** - Built-in async/await for systems that need it
- **Progress Tracking** - Events for group completion and errors
- **Modularity** - Each package works standalone OR with bootstrap
- **Auto-Discovery** - Automatically finds all IBootstrapInitializable in the scene
- **Timeout Handling** - Configurable timeout for stuck systems

## Getting Started

### 1. Install the Package

**Via Package Manager (Local):**
1. Open Unity Package Manager (Window > Package Manager)
2. Click "+" > "Add package from disk"
3. Navigate to this folder and select `package.json`

**Dependencies:** Ensure `com.hellodev.utils` is installed.

### 2. Quick Setup

1. **Add GameBootstrap to your scene:**
   - Create an empty GameObject named "GameBootstrap"
   - Add the **GameBootstrap** component

2. **Create system groups:**
   - Click "Add Common Groups" to add Essentials, Data Layer, Game Systems, UI, Audio groups
   - Or click "Add New Group" to create custom groups
   - Or use "Auto-Discover to Essentials Group" to find systems automatically

3. **Add systems to groups:**
   - Drag MonoBehaviours implementing `IBootstrapInitializable` into each group
   - Reorder systems within groups by dragging

4. **Disable self-initialization on managers:**
   - Select your QuestManager, WorldFlagManager, etc.
   - Uncheck "Self Initialize" or "Initialize On Awake"

5. **Play the scene!** The bootstrap will initialize groups in order, then systems within each group.

### 3. Check Console Output

```
[Bootstrap] Starting initialization...
[Bootstrap] Using 5 systems from 3 groups (list order)
[Bootstrap] Group: Essentials (2 systems)
[Bootstrap]   [1/5] LoggerInitializer...
[Bootstrap]   [2/5] WorldFlagManager...
[Bootstrap] Group: Game Systems (2 systems)
[Bootstrap]   [3/5] QuestManager...
[Bootstrap]   [4/5] SaveManager...
[Bootstrap] Group: UI (1 system)
[Bootstrap]   [5/5] UIManager...
[Bootstrap] Initialized 5 systems (0.45s)
```

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                      DEPENDENCY DIRECTION                            │
│                                                                      │
│  ┌─────────────────┐                                                 │
│  │ com.hellodev.   │ ◄──── Optional (user installs if desired)      │
│  │ bootstrap       │                                                 │
│  └────────┬────────┘                                                 │
│           │ References all HelloDev packages                         │
│           ▼                                                          │
│  ┌──────────────────────────────────────────────────────────────┐   │
│  │                    INDEPENDENT PACKAGES                       │   │
│  │                                                               │   │
│  │  ┌───────────┐ ┌───────────┐ ┌───────────┐ ┌───────────┐    │   │
│  │  │  utils    │ │  events   │ │conditions │ │ questsys  │    │   │
│  │  │           │ │           │ │           │ │           │    │   │
│  │  └───────────┘ └───────────┘ └───────────┘ └───────────┘    │   │
│  │                                                               │   │
│  │  Each package works STANDALONE with self-initialization       │   │
│  └──────────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────────┘
```

**Key Principle**: The bootstrap knows about packages, but packages don't know about the bootstrap.

## Installation

### Option 1: Standalone Mode (Default)
Simply install any HelloDev package. It will self-initialize using Unity's lifecycle.

### Option 2: Bootstrap Mode
1. Install `com.hellodev.bootstrap` package
2. Add `GameBootstrap` component to a GameObject in your scene
3. Create groups and add systems to them
4. On each manager, set `selfInitialize = false`

## Initialization Modes

### Standalone Mode (Default)
Each manager initializes itself in Unity's lifecycle:

```
Awake  → DontDestroyOnLoad, basic setup
OnEnable → Register with service, initialize data
Start  → Additional setup if needed
```

**When to use**: Single package, simple projects, Asset Store demos

### Bootstrap Mode (Groups)
GameBootstrap controls all initialization using named groups:

```
GameBootstrap.Awake (-1000 execution order)
  ├── Group: Essentials
  │   ├── LoggerInitializer
  │   └── WorldFlagManager
  ├── Group: Game Systems
  │   ├── QuestManager
  │   └── SaveManager
  └── Group: UI
      └── UIManager
```

Groups are initialized in list order, and systems within each group are initialized in list order. Designers can easily reorder groups and systems in the inspector.

**When to use**: Multiple packages, complex dependencies, production games

### Auto-Discovery Mode (Fallback)
If no groups are configured and `autoDiscoverIfConfigEmpty` is enabled, GameBootstrap will automatically discover all `IBootstrapInitializable` components in the scene and sort them by priority.

```
GameBootstrap.Awake (-1000 execution order)
  ├── Phase: Core Services (priority 0-99)
  ├── Phase: Data Layer (priority 100-149)
  ├── Phase: Game Systems (priority 150-199)
  ├── Phase: Persistence (priority 200-249)
  ├── Phase: Data Loading (priority 250-299)
  └── Phase: Gameplay (priority 300+)
```

**When to use**: Quick prototyping, testing, or migrating to bootstrap mode

## Usage

### Making a Manager Bootstrap-Compatible

```csharp
using HelloDev.Utils;
using System.Threading.Tasks;
using UnityEngine;

public class MyManager : MonoBehaviour, IBootstrapInitializable
{
    [Header("Initialization Mode")]
    [SerializeField] private bool selfInitialize = true;  // Toggle this!

    private bool _isInitialized;

    // IBootstrapInitializable implementation
    public bool SelfInitialize => selfInitialize;
    public int InitializationPriority => 150;  // Game systems layer
    public bool IsInitialized => _isInitialized;

    private void OnEnable()
    {
        if (selfInitialize && !_isInitialized)
        {
            _ = InitializeAsync();  // Self-initialize
        }
        // Otherwise, GameBootstrap will call InitializeAsync()
    }

    public Task InitializeAsync()
    {
        if (_isInitialized) return Task.CompletedTask;

        // Your initialization logic here
        Debug.Log("MyManager initialized!");

        _isInitialized = true;
        return Task.CompletedTask;
    }

    public void Shutdown()
    {
        _isInitialized = false;
    }
}
```

### Waiting for Bootstrap Completion

```csharp
using HelloDev.Bootstrap;
using UnityEngine;
using System.Collections;

public class GameUI : MonoBehaviour
{
    private IEnumerator Start()
    {
        // Wait for all systems to be ready
        if (!GameBootstrap.IsReady)
            yield return new WaitUntil(() => GameBootstrap.IsReady);

        // Now safe to access all services
        InitializeUI();
    }

    // Or use the static event
    private void OnEnable()
    {
        if (GameBootstrap.IsReady)
            InitializeUI();
        else
            GameBootstrap.OnBootstrapComplete += InitializeUI;
    }

    private void OnDisable()
    {
        GameBootstrap.OnBootstrapComplete -= InitializeUI;
    }

    private void InitializeUI()
    {
        // Your UI initialization here
    }
}
```

## Priority Ranges

| Range | Category | Examples |
|-------|----------|----------|
| 0-99 | Core Services | Logging, Analytics, Input System |
| 100-149 | Data Layer | WorldFlagManager, EventSystem |
| 150-199 | Game Systems | QuestManager, InventoryManager |
| 200-249 | Persistence | SaveManager, SettingsManager |
| 250-299 | Data Loading | Load save files, restore state |
| 300+ | Gameplay | UI, Audio, Scene-specific |

## Components

### IBootstrapInitializable (Interface)

Located in `com.hellodev.utils`, this interface enables bootstrap integration:

```csharp
public interface IBootstrapInitializable
{
    bool SelfInitialize { get; }           // True = self-init, False = wait for bootstrap
    int InitializationPriority { get; }    // Lower = earlier
    Task InitializeAsync();                 // Called by bootstrap
    void Shutdown();                        // Called on destroy
    bool IsInitialized { get; }             // Current state
}
```

### BootstrapSystemGroup

A named group of systems for organized initialization:

```csharp
[Serializable]
public class BootstrapSystemGroup
{
    public bool Enabled { get; }           // Whether this group is enabled
    public string GroupName { get; }       // Display name for the group
    public int SystemCount { get; }        // Number of systems in this group
    public int ValidSystemCount { get; }   // Number of valid IBootstrapInitializable systems

    public IEnumerable<IBootstrapInitializable> GetSystems();  // Get all valid systems
    public bool AddSystem(UnityEngine.Object system);          // Add a system
    public bool RemoveSystem(UnityEngine.Object system);       // Remove a system
    public void Clear();                                        // Remove all systems
}
```

**Inspector Features (with Odin):**
- Foldout groups named after the group (e.g., "Essentials", "UI")
- Enable/disable toggle per group
- Draggable system list within each group
- Validation ensuring all entries implement `IBootstrapInitializable`

### GameBootstrap

MonoBehaviour singleton that orchestrates initialization:

```csharp
[DefaultExecutionOrder(-1000)]
public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; }
    public static bool IsReady { get; }
    public static string CurrentPhase { get; }

    public static Task WaitForReadyAsync();
}
```

## Package Compatibility

| Package | Version | Bootstrap Support |
|---------|---------|-------------------|
| com.hellodev.utils | 1.0.0+ | Interface defined here |
| com.hellodev.conditions | 1.2.0+ | WorldFlagManager implements |
| com.hellodev.questsystem | 3.0.0+ | QuestManager implements |
| com.hellodev.events | 1.0.0 | N/A (no manager) |
| com.hellodev.ids | 1.0.0 | N/A (no manager) |

## API Reference

### GameBootstrap
| Member | Type | Description |
|--------|------|-------------|
| `Instance` | static | Singleton instance |
| `IsReady` | static bool | True when all systems initialized |
| `CurrentPhase` | static string | Current initialization phase name |
| `OnBootstrapComplete` | static event | Fires when all systems are ready |
| `Context` | GameContext | Service container for manager registration |

### IBootstrapInitializable
| Member | Type | Description |
|--------|------|-------------|
| `SelfInitialize` | bool | True = self-init in Unity lifecycle, False = wait for bootstrap |
| `InitializationPriority` | int | Sort order for initialization |
| `InitializeAsync()` | Task | Perform initialization |
| `Shutdown()` | void | Cleanup on destroy |
| `IsInitialized` | bool | Current state |

### BootstrapSystemGroup
| Member | Type | Description |
|--------|------|-------------|
| `Enabled` | bool | Whether this group is active |
| `GroupName` | string | Display name for the group |
| `SystemCount` | int | Number of systems in the list |
| `ValidSystemCount` | int | Number of valid IBootstrapInitializable systems |
| `GetSystems()` | IEnumerable | Iterator over valid systems |
| `AddSystem(Object)` | bool | Add a system to the group |
| `RemoveSystem(Object)` | bool | Remove a system from the group |
| `Clear()` | void | Remove all systems |

## Migration Guide

### From Standalone to Bootstrap Mode

1. **Install bootstrap package**

2. **Add GameBootstrap to scene**:
   - Create empty GameObject
   - Add GameBootstrap component

3. **Create system groups**:
   - Use "Add Common Groups" button to create standard groups
   - Or use "Auto-Discover to Essentials Group" to find systems automatically

4. **Organize systems into groups**:
   - Drag systems from the scene into appropriate groups
   - Reorder as needed

5. **Disable self-initialization on managers**:
   - Select each manager in scene
   - Uncheck "Self Initialize"

6. **Test initialization order**:
   - Play the scene
   - Check console for initialization log showing groups
   - Verify all systems report ready

---

## Update System

The bootstrap package includes a centralized Update Manager that consolidates Update/LateUpdate/FixedUpdate calls to avoid MonoBehaviour proliferation.

### Why Use a Centralized Update Manager?

Based on [Unity's official documentation](https://docs.unity3d.com/6000.0/Documentation/Manual/events-per-frame-optimization.html):
- Reduces native-to-managed interop overhead
- Enables selective subscription (unsubscribe when inactive)
- Provides centralized control and ordering
- ~14x faster than built-in updates for large object counts

### Quick Start

1. **Add UpdateManagerBehaviour to scene:**
   - Add component to your bootstrap GameObject (or any persistent GameObject)
   - The manager self-registers with GameContext during bootstrap

2. **Implement IUpdatable:**
   ```csharp
   public class EnemyAI : MonoBehaviour, IUpdatable
   {
       [SerializeField] private UpdateManagerBehaviour updateManager;

       public bool IsUpdateActive => gameObject.activeInHierarchy;
       public int UpdateOrder => 0;

       void OnEnable() => updateManager.Register(this);
       void OnDisable() => updateManager.Unregister(this);

       public void OnUpdate(float deltaTime)
       {
           // Your update logic here
       }
   }
   ```

### Update Interfaces

| Interface | Method | Use Case |
|-----------|--------|----------|
| `IUpdatable` | `OnUpdate(float deltaTime)` | General per-frame logic |
| `ILateUpdatable` | `OnLateUpdate(float deltaTime)` | Camera follow, UI after gameplay |
| `IFixedUpdatable` | `OnFixedUpdate(float fixedDeltaTime)` | Physics, consistent simulation |

Each interface has:
- `IsXxxActive` - Skip updates without unregistering
- `XxxOrder` - Execution order within group (lower = earlier)

### Dynamic Groups

Groups are created at runtime. No predefined groups.

```csharp
// Create groups as needed via the manager
updateManager.Manager.CreateGroup("Enemies", priority: 100);
updateManager.Manager.CreateGroup("Player", priority: 50);  // Runs before Enemies

// Register to specific group
updateManager.Register(enemyAI, "Enemies");

// Enable/disable entire group
updateManager.Manager.SetGroupEnabled("Enemies", false);  // Pause all enemies
```

### Pure C# Pattern (Recommended)

Separate logic from MonoBehaviour for testability:

```csharp
// Pure C# logic class - testable without Unity
public class EnemyAILogic : IUpdatable
{
    public bool IsUpdateActive { get; set; } = true;
    public int UpdateOrder => 0;

    public void OnUpdate(float deltaTime)
    {
        // Pure logic
    }
}

// MonoBehaviour wrapper - just wiring
public class EnemyBehaviour : MonoBehaviour
{
    [SerializeField] private UpdateManagerBehaviour updateManager;
    private EnemyAILogic _ai;

    void Awake() => _ai = new EnemyAILogic();
    void OnEnable() => updateManager.Register(_ai);
    void OnDisable() => updateManager.Unregister(_ai);
}
```

### Update System API

#### IUpdateManager
| Method | Description |
|--------|-------------|
| `Register(IUpdatable, groupName)` | Register for OnUpdate callbacks |
| `Unregister(IUpdatable)` | Stop receiving callbacks |
| `RegisterAll(object, groupName)` | Register for all interfaces object implements |
| `UnregisterAll(object)` | Unregister from all interfaces |
| `CreateGroup(name, priority)` | Create a new update group |
| `SetGroupEnabled(name, enabled)` | Enable/disable a group |
| `Pause()` / `Resume()` | Global pause/resume |

#### UpdateManagerBehaviour
MonoBehaviour wrapper that provides direct access:
- `Register(IUpdatable, groupName)` / `Unregister(IUpdatable)` - Direct registration
- `Manager` property - Access underlying IUpdateManager for advanced operations

### Demo Scenes

The package includes two demo options:
1. **Test Demo** - Automated tests for Update System functionality
2. **Visual Demo** - Interactive Jobs + Boids visualization

---

#### Test Demo (Automated Tests)

##### Quick Setup

1. Open any scene in Unity
2. Go to menu: **HelloDev > Update System > Setup Demo Scene**
3. Enter Play Mode - tests run automatically
4. Check Console for test results

The setup wizard automatically creates:
- `UpdateManager` GameObject with `UpdateManagerBehaviour`
- `UpdateSystemTestRunner` GameObject with test orchestrator
- `JobsIntegrationTest` GameObject for Jobs performance testing

#### Manual Setup

1. **Create UpdateManager GameObject:**
   - Create empty GameObject named "UpdateManager"
   - Add `UpdateManagerBehaviour` component
   - Enable "Self Initialize"

3. **Create Test Runner GameObject:**
   - Create empty GameObject named "UpdateSystemTestRunner"
   - Add `UpdateSystemTestRunner` component
   - Assign Locator and UpdateManagerBehaviour references

4. **Create Jobs Test GameObject (Optional):**
   - Create empty GameObject named "JobsIntegrationTest"
   - Add `JobsIntegrationTest` component

#### Running Tests

**Functional Tests (Automatic):**
- Enter Play Mode - tests run automatically after 0.5s delay
- Tests verify: initialization, registration, update order, groups, pause/resume, deferred registration, multiple interfaces, self-unregister

**Performance Test:**
- Runs automatically after functional tests (if enabled in inspector)
- Compares UpdateManager vs MonoBehaviour.Update() performance
- Creates 1000 objects, runs 300 frames for each approach

**Jobs Integration Tests:**
Right-click on `JobsIntegrationTest` component for these options:
- **Run All Jobs Tests** - Runs all benchmarks below
- **Run Spatial Query Test** - Find nearest among 100 targets (10k entities)
- **Run Steering Test** - Boids-like seek + separation behavior
- **Run Batch Size Test** - Compares batch sizes 1, 32, 64, 128
- **Run Transform Movement Test** - IJobParallelForTransform with real GameObjects

Tests compare: Sequential vs Parallel vs Parallel+Burst, showing realistic speedups (5-500x typical)

##### Test Output

Tests use the HelloDev Logger with `[UpdateSystem]` tag (green):

```
[UpdateSystem] • === UPDATE SYSTEM TESTS STARTING ===
[UpdateSystem] • [PASS] Manager Initialization: Manager is available and initialized
[UpdateSystem] • [PASS] Basic Registration: Register: True, Unregister: True
[UpdateSystem] • [PASS] Update Order: Call order: [First, Second, Third]
[UpdateSystem] • [PASS] Group Creation: GroupA enabled: True, GroupB enabled: True
[UpdateSystem] • [PASS] Group Enable/Disable: Counts - Enabled: 1, Disabled: 1, ReEnabled: 2
[UpdateSystem] • [PASS] Pause/Resume: Before: 1, Paused: 1, Resumed: 2
[UpdateSystem] • [PASS] Deferred Registration: First update calls: 1, Deferred ran second update: True
[UpdateSystem] • [PASS] Multiple Interfaces: Registered all: True, Unregistered all: True
[UpdateSystem] • [PASS] Unregister During Update: No exception thrown
[UpdateSystem] • === TESTS COMPLETE: 9 passed, 0 failed ===
```

##### Enabling Logger Output

To see the `[UpdateSystem]` logs:
1. Select your `LoggerSettings` asset
2. Right-click > **Add All HelloDev Systems** (or add manually)
3. Ensure "UpdateSystem" entry is enabled
4. Logs appear with green `[UpdateSystem]` tag

---

#### Visual Demo (Interactive Boids)

An interactive visualization showing the UpdateSystem with Unity Jobs integration. Balls chase your mouse cursor using parallel jobs for steering and movement.

##### Quick Setup

1. Open any scene in Unity
2. Go to menu: **HelloDev > Update System > Setup Visual Demo Scene**
3. Enter Play Mode
4. Move your mouse - balls will chase the cursor!

The setup wizard creates:
- `UpdateManager` GameObject with `UpdateManagerBehaviour`
- `JobsVisualDemo` GameObject with interactive demo

##### How It Works

The demo implements `IUpdatable` and uses Jobs for:

1. **Steering Job (Burst compiled)**
   - Seek: Steer towards mouse position
   - Separation: Avoid nearby neighbors (boids behavior)
   - Reads from all positions (ReadOnly) for neighbor detection
   - Writes new velocities

2. **Movement Job (IJobParallelForTransform)**
   - Applies velocities to actual Unity transforms in parallel
   - Updates position cache for next frame

##### Inspector Parameters

| Parameter | Default | Description |
|-----------|---------|-------------|
| Ball Count | 500 | Number of entities (increase for stress test) |
| Spawn Radius | 20 | Initial spawn area |
| Max Speed | 10 | Maximum velocity magnitude |
| Max Steer Force | 5 | Steering responsiveness |
| Separation Radius | 2 | Distance at which balls repel |
| Separation Weight | 1.5 | Strength of separation force |
| Seek Weight | 1 | Strength of mouse-seeking force |
| Speed Gradient | - | Color based on speed (blue=slow, red=fast) |

##### Performance Tips

- Start with 500 balls, increase to 2000+ for stress testing
- Reduce separation radius for faster computation (fewer neighbor checks)
- The demo shows how IUpdatable + Jobs scales efficiently

##### Code Example

```csharp
public class JobsVisualDemo : MonoBehaviour, IUpdatable
{
    public bool IsUpdateActive => _isInitialized && enabled;
    public int UpdateOrder => 0;

    public void OnUpdate(float deltaTime)
    {
        // 1. Schedule steering job (parallel, Burst-compiled)
        var steeringHandle = steeringJob.Schedule(ballCount, 64);

        // 2. Schedule movement job (depends on steering)
        var movementHandle = movementJob.Schedule(transformAccessArray, steeringHandle);
        movementHandle.Complete();
    }
}
```

##### Demo Files Location

```
Assets/HelloDev/com.hellodev.bootstrap/Demo/
├── Scripts/
│   ├── UpdateSystemTestRunner.cs      # Test orchestrator
│   ├── JobsIntegrationTest.cs         # Jobs benchmarks
│   ├── JobsVisualDemo.cs              # Interactive boids demo
│   └── PerformanceTestMonoBehaviour.cs
├── Editor/
│   └── UpdateSystemDemoSetup.cs       # Scene setup wizard
├── HelloDev.Bootstrap.Demo.asmdef
└── Editor/
    └── HelloDev.Bootstrap.Demo.Editor.asmdef
```

---

## Troubleshooting

### "Service not available" errors
- Ensure manager has `selfInitialize = false` when using bootstrap
- Check that GameBootstrap is in the scene and has config assigned

### Initialization timeout
- Increase `initializationTimeout` in config
- Check for async operations that never complete
- Look for exceptions in InitializeAsync

### Order issues in standalone mode
- Can't guarantee order without bootstrap
- Use service availability checks: `if (service.IsAvailable)`

## Best Practices

1. **Keep default selfInitialize = true** for Asset Store compatibility
2. **Use appropriate priority ranges** - don't put everything at priority 0
3. **Make InitializeAsync idempotent** - safe to call multiple times
4. **Handle initialization failures** - subscribe to OnBootstrapFailed
5. **Don't assume initialization order** in standalone mode
6. **Use IsReady checks** before accessing services during startup

## Dependencies

- com.hellodev.utils (1.5.0+) - Includes GameContext and IBootstrapInitializable

## License

MIT License
