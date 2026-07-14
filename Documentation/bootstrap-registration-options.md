# Bootstrap System Registration Options

This document outlines various approaches for designer-friendly system registration in the GameBootstrap system. The goal is to allow designers to control initialization order without requiring prefabs or complex setup.

**Date:** 2025-01-22
**Status:** Implemented (Option G: Scene Configuration Component)

---

## Current Problem

The current implementation requires MonoBehaviour references in the BootstrapConfig_SO, which means:
- You need prefabs to reference the MonoBehaviours, OR
- You need scene references, which don't work well with ScriptableObjects (SOs can't reference scene objects)

We need a designer-friendly way to:
1. Register systems for initialization
2. Control initialization order
3. Toggle systems on/off
4. Work without prefabs

---

## Option A: Type-Based Registration with String Names

Store type names as strings. At runtime, find matching types in the scene via auto-discovery.

### Implementation

```csharp
[Serializable]
public class BootstrapSystemEntry
{
    [SerializeField] private bool enabled = true;
    [SerializeField] private string systemTypeName;  // "QuestManager", "TutorialManager"
    [SerializeField] private string displayName;     // Optional friendly name
}

public class BootstrapConfig_SO : ScriptableObject
{
    public List<BootstrapSystemEntry> systems;
}
```

### Runtime Behavior

```csharp
// Auto-discover all IBootstrapInitializable in scene
var discovered = FindObjectsOfType<MonoBehaviour>()
    .OfType<IBootstrapInitializable>()
    .ToDictionary(s => s.GetType().Name);

// Initialize in config order
foreach (var entry in config.Systems)
{
    if (discovered.TryGetValue(entry.TypeName, out var system))
        await system.InitializeAsync();
}
```

### Pros
- No prefabs needed
- Systems live in scene normally
- Simple to understand

### Cons
- String-based (can break with refactoring)
- Needs custom editor for type picker (or Odin TypeFilter)
- No compile-time safety

---

## Option B: Priority Overrides Only

Keep auto-discovery with priorities, but let the config override priority values per type.

### Implementation

```csharp
[Serializable]
public class PriorityOverride
{
    public string systemTypeName;
    public int priority;
}

public class BootstrapConfig_SO : ScriptableObject
{
    [Header("Priority Overrides")]
    [Tooltip("Override default priorities for specific systems")]
    public List<PriorityOverride> priorityOverrides;
}
```

### Runtime Behavior

```csharp
// Auto-discover systems
var systems = FindObjectsOfType<MonoBehaviour>().OfType<IBootstrapInitializable>();

// Apply overrides
foreach (var system in systems)
{
    var typeName = system.GetType().Name;
    var override = config.PriorityOverrides.FirstOrDefault(o => o.systemTypeName == typeName);
    var priority = override?.priority ?? system.InitializationPriority;
    // Sort by priority
}
```

### Pros
- Minimal change to existing system
- Backward compatible
- Systems have sensible defaults
- Only configure what you need to change

### Cons
- Still uses priority numbers (just configurable)
- Less visual than a reorderable list
- Designer needs to understand priority ranges

---

## Option C: Ordered Type List

Config stores an ordered list of type names. Auto-discovery finds systems, then sorts them by position in the config list. Types not in the list go last (or are excluded).

### Implementation

```csharp
public class BootstrapConfig_SO : ScriptableObject
{
    [Header("Initialization Order")]
    [Tooltip("Systems initialize in this order. Drag to reorder.")]
    #if ODIN_INSPECTOR
    [ValueDropdown("GetAvailableTypes")]
    #endif
    public List<string> initializationOrder;

    [Tooltip("If true, systems not in the list are skipped")]
    public bool excludeUnlisted = false;

#if ODIN_INSPECTOR && UNITY_EDITOR
    private IEnumerable<string> GetAvailableTypes()
    {
        return UnityEditor.TypeCache.GetTypesDerivedFrom<IBootstrapInitializable>()
            .Where(t => !t.IsAbstract)
            .Select(t => t.Name);
    }
#endif
}
```

### Runtime Behavior

```csharp
var discovered = FindObjectsOfType<MonoBehaviour>()
    .OfType<IBootstrapInitializable>()
    .ToDictionary(s => s.GetType().Name);

// Build ordered list from config
var ordered = new List<IBootstrapInitializable>();
foreach (var typeName in config.InitializationOrder)
{
    if (discovered.TryGetValue(typeName, out var system))
    {
        ordered.Add(system);
        discovered.Remove(typeName);
    }
}

// Add remaining (unlisted) systems at end, sorted by priority
if (!config.ExcludeUnlisted)
{
    ordered.AddRange(discovered.Values.OrderBy(s => s.InitializationPriority));
}
```

### Pros
- Designer-friendly ordering (drag & drop with Odin)
- Odin can provide dropdown of available types
- Flexible - can exclude or include unlisted systems
- No extra assets to create

### Cons
- Type names are strings (but Odin can validate)
- Requires Odin for best UX (basic Unity inspector is less friendly)

---

## Option D: Companion ScriptableObjects (Definition Pattern)

Each system has a lightweight "definition" SO that represents it. The config references these SOs instead of MonoBehaviours.

### Implementation

```csharp
// Base class for all system definitions
public abstract class BootstrapSystemDefinition_SO : ScriptableObject
{
    [SerializeField] private bool enabled = true;
    [SerializeField, TextArea] private string description;

    public bool Enabled => enabled;
    public string Description => description;
    public abstract string SystemName { get; }
    public abstract Type RuntimeType { get; }
}

// One definition per system (created once, ships with package)
[CreateAssetMenu(menuName = "HelloDev/Bootstrap/Systems/Quest Manager")]
public class QuestManagerDefinition_SO : BootstrapSystemDefinition_SO
{
    public override string SystemName => "Quest Manager";
    public override Type RuntimeType => typeof(QuestManager);
}

[CreateAssetMenu(menuName = "HelloDev/Bootstrap/Systems/World Flags")]
public class WorldFlagsDefinition_SO : BootstrapSystemDefinition_SO
{
    public override string SystemName => "World Flags";
    public override Type RuntimeType => typeof(WorldFlagManagerBehaviour);
}
```

### Config references definition SOs

```csharp
public class BootstrapConfig_SO : ScriptableObject
{
    [Header("Systems")]
    [Tooltip("Drag system definitions here in initialization order")]
    public List<BootstrapSystemDefinition_SO> systems;
}
```

### Runtime Behavior

```csharp
var discovered = FindObjectsOfType<MonoBehaviour>()
    .OfType<IBootstrapInitializable>()
    .ToDictionary(s => s.GetType());

foreach (var definition in config.Systems)
{
    if (!definition.Enabled) continue;

    if (discovered.TryGetValue(definition.RuntimeType, out var system))
    {
        await system.InitializeAsync();
    }
}
```

### Pros
- Pure SO-to-SO references (no prefabs, no strings)
- Each package ships its own definition SO
- Designer drags definition SOs into config (familiar workflow)
- Can add per-system settings to definition SO (e.g., timeout override)
- Type-safe (uses Type, not string)
- Definition SO can have description, icon, etc.

### Cons
- Need to create one SO asset per system type
- More files in project
- Need CreateAssetMenu for each system

---

## Option E: Attribute-Based with Editor Discovery

Systems declare themselves via attributes. Editor scans and shows available systems in a dropdown.

### Implementation

```csharp
// Attribute to mark bootstrap systems
[AttributeUsage(AttributeTargets.Class)]
public class BootstrapSystemAttribute : Attribute
{
    public string DisplayName { get; }
    public int DefaultOrder { get; }
    public string Category { get; }

    public BootstrapSystemAttribute(string displayName, int defaultOrder = 100, string category = "General")
    {
        DisplayName = displayName;
        DefaultOrder = defaultOrder;
        Category = category;
    }
}

// Usage on systems
[BootstrapSystem("Quest Manager", defaultOrder: 150, category: "Game Systems")]
public class QuestManager : MonoBehaviour, IBootstrapInitializable { }

[BootstrapSystem("World Flags", defaultOrder: 100, category: "Data Layer")]
public class WorldFlagManagerBehaviour : MonoBehaviour, IBootstrapInitializable { }

[BootstrapSystem("Save Manager", defaultOrder: 50, category: "Core")]
public class UnifiedSaveManager : MonoBehaviour, IBootstrapInitializable { }
```

### Config with editor support

```csharp
public class BootstrapConfig_SO : ScriptableObject
{
    [Serializable]
    public class SystemEntry
    {
        public string typeName;
        public bool enabled = true;
        [HideInInspector] public string displayName;  // Cached from attribute
        [HideInInspector] public string category;     // Cached from attribute
    }

    public List<SystemEntry> systems;

#if UNITY_EDITOR
    [ContextMenu("Scan for Bootstrap Systems")]
    private void ScanForSystems()
    {
        systems.Clear();
        var types = UnityEditor.TypeCache.GetTypesWithAttribute<BootstrapSystemAttribute>();

        foreach (var type in types.OrderBy(t => GetAttribute(t).DefaultOrder))
        {
            var attr = GetAttribute(type);
            systems.Add(new SystemEntry
            {
                typeName = type.FullName,
                displayName = attr.DisplayName,
                category = attr.Category,
                enabled = true
            });
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static BootstrapSystemAttribute GetAttribute(Type type)
    {
        return type.GetCustomAttribute<BootstrapSystemAttribute>();
    }
#endif
}
```

### Pros
- Self-documenting (attribute is next to class)
- Editor can discover all available systems automatically
- No extra assets to create
- Attributes can include metadata (category, description)
- "Scan" button populates config automatically

### Cons
- String-based storage (type names)
- Requires attribute on every system class
- Need to re-scan when adding new systems

---

## Option F: Reuse Existing Locators

You already have `LocatorBase_SO` for each system (WorldFlagLocator_SO, UpdateManagerLocator_SO, etc.). Extend them to include initialization metadata.

### Implementation

```csharp
public abstract class LocatorBase_SO : ScriptableObject
{
    // Existing
    public abstract bool IsAvailable { get; }
    public virtual void PrepareForBootstrap() { }

    // NEW: Bootstrap metadata
    [Header("Bootstrap Settings")]
    [SerializeField] private bool includeInBootstrap = true;
    [SerializeField] private string displayName;

    public bool IncludeInBootstrap => includeInBootstrap;
    public virtual string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    // NEW: How to find the manager at runtime
    public abstract IBootstrapInitializable FindManager();
}

// Example locator implementation
public class WorldFlagLocator_SO : LocatorBase_SO
{
    private WorldFlagManagerBehaviour _manager;

    public override bool IsAvailable => _manager != null;

    public override IBootstrapInitializable FindManager()
    {
        return Object.FindObjectOfType<WorldFlagManagerBehaviour>();
    }

    public void Register(WorldFlagManagerBehaviour manager) => _manager = manager;
    public void Unregister(WorldFlagManagerBehaviour manager) { if (_manager == manager) _manager = null; }
}
```

### Config references locators

```csharp
public class BootstrapConfig_SO : ScriptableObject
{
    [Header("Initialization Order")]
    [Tooltip("Drag locators here in initialization order")]
    public List<LocatorBase_SO> initializationOrder;
}
```

### Runtime Behavior

```csharp
foreach (var locator in config.InitializationOrder)
{
    if (!locator.IncludeInBootstrap) continue;

    var manager = locator.FindManager();
    if (manager != null && !manager.IsInitialized)
    {
        await manager.InitializeAsync();
    }
}
```

### Pros
- Reuses existing assets (no new SOs to create)
- Locators already exist for each system
- Designer already familiar with locators
- Single responsibility per locator (finding + providing access)
- Type-safe (locator knows its manager type)

### Cons
- Locators need FindManager() method added
- Couples locator to initialization concerns
- Locator files need modification

---

## Option G: Scene Configuration Component

Keep initialization config in a scene MonoBehaviour instead of SO. It can reference scene objects directly.

### Implementation

```csharp
public class BootstrapSceneConfig : MonoBehaviour
{
    [Header("Systems to Initialize")]
    [Tooltip("Drag scene objects here in initialization order")]
    [Reorderable]  // Odin attribute for nice list
    public List<MonoBehaviour> systemsInOrder;

    [Header("Settings")]
    public bool excludeUnlisted = false;
    public float timeout = 10f;
}
```

### GameBootstrap checks for scene config

```csharp
public class GameBootstrap : MonoBehaviour
{
    private void DiscoverSystems()
    {
        // Priority 1: Scene config (if exists)
        var sceneConfig = FindObjectOfType<BootstrapSceneConfig>();
        if (sceneConfig != null && sceneConfig.systemsInOrder.Count > 0)
        {
            foreach (var mono in sceneConfig.systemsInOrder)
            {
                if (mono is IBootstrapInitializable init)
                    _systems.Add(init);
            }
            return;
        }

        // Priority 2: SO config
        // Priority 3: Auto-discover
    }
}
```

### Pros
- Direct scene references (no prefabs needed!)
- Very visual - drag scene objects directly
- Per-scene configuration possible
- Works with Unity's standard workflow
- No string-based type matching

### Cons
- Config lives in scene, not as reusable asset
- Need to set up in each scene (or use bootstrap scene pattern)
- Harder to share config across scenes
- Can't configure without opening scene

---

## Option H: Registry Pattern with Auto-Scan

Systems are discovered via editor scanning. Registry SO holds the discovered types. Designer reorders after scanning.

### Implementation

```csharp
[CreateAssetMenu(menuName = "HelloDev/Bootstrap/System Registry")]
public class BootstrapRegistry_SO : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string typeName;
        public string assemblyQualifiedName;
        public string displayName;
        public bool enabled = true;

        [HideInInspector] public int defaultPriority;
    }

    [Header("Registered Systems")]
    [Tooltip("Reorder to change initialization sequence")]
    public List<Entry> entries = new();

#if UNITY_EDITOR
    [Button("Scan Project for Systems")]
    [ContextMenu("Scan Project for Systems")]
    public void ScanForSystems()
    {
        entries.Clear();

        var types = UnityEditor.TypeCache.GetTypesDerivedFrom<IBootstrapInitializable>()
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(MonoBehaviour).IsAssignableFrom(t));

        foreach (var type in types)
        {
            // Try to get default priority from a temporary instance or attribute
            var priority = GetDefaultPriority(type);

            entries.Add(new Entry
            {
                typeName = type.Name,
                assemblyQualifiedName = type.AssemblyQualifiedName,
                displayName = FormatTypeName(type.Name),
                defaultPriority = priority,
                enabled = true
            });
        }

        // Sort by default priority initially
        entries = entries.OrderBy(e => e.defaultPriority).ToList();

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"Found {entries.Count} bootstrap systems");
    }

    private static int GetDefaultPriority(Type type)
    {
        // Option 1: Check for attribute
        var attr = type.GetCustomAttribute<BootstrapSystemAttribute>();
        if (attr != null) return attr.DefaultOrder;

        // Option 2: Use reflection to get InitializationPriority default
        // This is tricky without instantiation

        // Fallback
        return 100;
    }

    private static string FormatTypeName(string name)
    {
        // "QuestManager" -> "Quest Manager"
        return System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
    }
#endif
}
```

### Pros
- One-click discovery of all systems
- Designer reorders after scanning
- No manual creation of definition files
- Shows all available systems automatically
- Can re-scan when project changes

### Cons
- Types stored as strings
- Need to remember to re-scan when adding new systems
- Assembly-qualified names can be fragile

---

## Option I: Hybrid - Keep Priorities as Defaults, Config Overrides Order

Keep `InitializationPriority` in the interface as the **default**, but config can specify a custom order for specific types. Unspecified types use their default priority.

### Implementation

```csharp
public class BootstrapConfig_SO : ScriptableObject
{
    [Serializable]
    public class OrderOverride
    {
        #if ODIN_INSPECTOR
        [ValueDropdown("GetAvailableTypes")]
        #endif
        public string systemType;

        [Tooltip("Position in initialization order (0 = first)")]
        public int position;

        public bool enabled = true;
    }

    [Header("Order Overrides")]
    [Tooltip("Override initialization order for specific systems")]
    public List<OrderOverride> orderOverrides = new();

    [Header("Fallback Behavior")]
    [Tooltip("How to handle systems not in override list")]
    public UnlistedBehavior unlistedBehavior = UnlistedBehavior.UsePriority;

    public enum UnlistedBehavior
    {
        UsePriority,      // Use their InitializationPriority
        InitializeLast,   // After all overridden systems
        Exclude           // Don't initialize
    }
}
```

### Runtime Behavior

```csharp
var discovered = FindObjectsOfType<MonoBehaviour>()
    .OfType<IBootstrapInitializable>()
    .ToDictionary(s => s.GetType().Name);

var ordered = new List<IBootstrapInitializable>();

// First: Add overridden systems in specified order
var overrides = config.OrderOverrides
    .Where(o => o.enabled)
    .OrderBy(o => o.position);

foreach (var ov in overrides)
{
    if (discovered.TryGetValue(ov.systemType, out var system))
    {
        ordered.Add(system);
        discovered.Remove(ov.systemType);
    }
}

// Then: Handle unlisted systems
switch (config.UnlistedBehavior)
{
    case UnlistedBehavior.UsePriority:
        ordered.AddRange(discovered.Values.OrderBy(s => s.InitializationPriority));
        break;
    case UnlistedBehavior.InitializeLast:
        ordered.AddRange(discovered.Values);
        break;
    case UnlistedBehavior.Exclude:
        // Don't add
        break;
}
```

### Pros
- Minimal config (only specify what you want to change)
- Systems have sensible defaults via InitializationPriority
- Backward compatible with existing systems
- Flexible fallback behavior

### Cons
- Mix of two ordering systems (positions + priorities)
- Can be confusing which takes precedence
- More complex mental model

---

## Comparison Matrix

| Option | No Prefabs | No Strings | No Extra Assets | Designer UX | Backward Compatible |
|--------|------------|------------|-----------------|-------------|---------------------|
| A: Type Names | Yes | No | Yes | Medium | Yes |
| B: Priority Overrides | Yes | No | Yes | Medium | Yes |
| C: Ordered Type List | Yes | No | Yes | Good (with Odin) | Yes |
| D: Companion SOs | Yes | Yes | No | Excellent | Yes |
| E: Attributes | Yes | No | Yes | Good | No (needs attributes) |
| F: Reuse Locators | Yes | Yes | Yes | Good | Partial |
| G: Scene Config | Yes | Yes | Yes | Excellent | Yes |
| H: Registry Scan | Yes | No | Yes | Good | Yes |
| I: Hybrid | Yes | No | Yes | Medium | Yes |

---

## Recommendations by Use Case

### "I want the cleanest SO-only workflow"
**Option D: Companion SOs**
- Type-safe, no strings
- Each package ships its definition SO
- Familiar drag-and-drop workflow

### "I want minimal new assets to create"
**Option F: Reuse Locators** or **Option C: Ordered Type List**
- Locators already exist
- Or just store type names with Odin dropdown

### "I want zero configuration for defaults"
**Option H: Registry with Scan** or **Option E: Attributes**
- Auto-discover systems
- One-click population of config

### "I want scene-based setup without prefabs"
**Option G: Scene Config**
- Direct scene references
- Most visual approach

### "I want self-documenting code"
**Option E: Attributes**
- Metadata lives with the class
- Easy to understand system's role

### "I want maximum backward compatibility"
**Option B: Priority Overrides** or **Option I: Hybrid**
- Existing systems work unchanged
- Only configure exceptions

---

## Current Implementation Status

**Status: Implemented (Named Groups Architecture)**

The bootstrap system uses named groups to organize systems for designer-friendly initialization order.

### Current Implementation:
- **`BootstrapSystemGroup.cs`** - Named group of systems with:
  - `groupName` - Display name (e.g., "Essentials", "UI", "Content")
  - `enabled` - Toggle to enable/disable entire group
  - `List<UnityEngine.Object> systems` - Systems in this group (validated to be IBootstrapInitializable)
  - Odin support: Foldout groups using group name as label, draggable system list
- **`GameBootstrap.cs`** - All configuration lives here:
  - `List<BootstrapSystemGroup> groups` - Named groups of systems (Odin-enhanced)
  - `bool enableDebugLogging` - Toggle console output
  - `float initializationTimeout` - Max seconds per system (1-60s range)
  - Instance UnityEvents: `onBootstrapStarted`, `onPhaseCompleted`, `onAllSystemsReady`, `onBootstrapFailed`
  - **Auto-Discover to Essentials** button - Find systems and add to "Essentials" group
  - **Add New Group** button - Create empty group
  - **Add Common Groups** button - Create Essentials, Data Layer, Game Systems, UI, Audio groups

### Deleted Files:
- `BootstrapConfig_SO.cs` - Removed (consolidated into GameBootstrap)
- `BootstrapSystemEntry.cs` - Removed (replaced by BootstrapSystemGroup)

### Key Behaviors:
1. **Groups order = init order** - Groups initialize in list order, systems within each group in list order
2. **Named organization** - Designers can name groups to match their project structure
3. **Auto-discovery fallback** - If no groups configured and `autoDiscoverIfConfigEmpty` is true, find all IBootstrapInitializable and sort by priority
4. **Direct scene references** - Designers drag scene objects directly into groups
5. **Odin + vanilla support** - Uses `#if ODIN_INSPECTOR` for enhanced UX, `[ContextMenu]` for vanilla Unity

### Console Output Example:
```
[Bootstrap] Using 5 systems from 3 groups (list order)
[Bootstrap] Group: Essentials (2 systems)
[Bootstrap]   [1/5] LoggerInitializer...
[Bootstrap]   [2/5] WorldFlagManager...
[Bootstrap] Group: Game Systems (2 systems)
[Bootstrap]   [3/5] QuestManager...
[Bootstrap]   [4/5] SaveManager...
[Bootstrap] Group: UI (1 system)
[Bootstrap]   [5/5] UIManager...
```

---

## References

### Unity Patterns & Architecture
- [ScriptableObject-Based Service Locator](https://github.com/PaulNonatomic/ServiceLocator) - SO-based service management
- [Unity Service Locator Pattern](https://github.com/adammyhre/Unity-Service-Locator) - Bootstrap and registration patterns
- [Service Locator - Game Programming Patterns](https://gameprogrammingpatterns.com/service-locator.html) - Pattern overview
- [ScriptableObject DI Pattern](https://medium.com/glassblade/awesome-unity-dependency-injection-through-scriptableobjects-d58e0fc8f87c) - Dependency injection via SOs
- [Unity Architecture: Scriptable Object Pattern](https://medium.com/@simon.nordon/unity-architecture-scriptable-object-pattern-0a6c25b2d741) - SO architecture patterns

### Unity API & Features
- [RuntimeInitializeOnLoadMethodAttribute](https://docs.unity3d.com/ScriptReference/RuntimeInitializeOnLoadMethodAttribute.html) - Auto-initialization
- [TypeCache (Editor)](https://docs.unity3d.com/ScriptReference/TypeCache.html) - Fast type discovery in editor

### DI Frameworks (for reference)
- [Zenject/Extenject](https://github.com/modesttree/Zenject) - Full DI framework with ScriptableObjectInstaller
- [VContainer](https://github.com/hadashiA/VContainer) - Lightweight DI alternative

### Discussions
- [Scriptable Objects as DI Tool](https://discussions.unity.com/t/scriptable-objects-as-dependency-injection-tool/907964)
- [Game Architecture Patterns](https://discussions.unity.com/t/game-architecture-and-patterns-so-events-unityevents-servicelocator-singleton/1515336)
