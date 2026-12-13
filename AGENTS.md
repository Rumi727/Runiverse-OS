# Agent Instructions

## Mandatory Skills

The skills below hold project rules that are as binding as this file. They are not optional references.

- Load the matching skill before starting the work, even if the task looks trivial or the user does not mention it. If several match, load all of them.
- If a skill cannot be invoked, read `.claude/skills/<name>/SKILL.md` directly.
- A skill already loaded in the current context does not need to be loaded again.

| Work | Skill |
| --- | --- |
| Creating, splitting, or amending commits, or writing commit messages | `commit-rules` |
| `.csproj`, `.asmdef`, or `csc.rsp` in the Unity project, adding an assembly, or checking an assembly's nullable setting, language version, defines, or references | `unity-csproj` |
| `.uss` or `.tss` files, or styling a UI Toolkit control | `uss-theme` |
| Anything under `RuniOS.CodeAnalysis*` | `code-analysis` |
| `lock`, `Interlocked`, `Volatile`, other synchronization, or state shared between threads | `thread-safety` |
| C# XML documentation comments | `csharp-xml-doc-style` |

## Change Authorization

- Do not modify any file unless the user explicitly asks for a change.
- Requests to inspect, diagnose, explain, review, or identify a cause authorize read-only investigation only.
- Do not infer permission to implement a fix from a reported bug or problem.
- After a read-only investigation, describe the proposed change and wait for explicit user authorization before editing files.

## Change Scope and Rationale

- Even though this project is under active development, do not casually change anything the user did not explicitly request. Preserve existing behavior, structure, APIs, and surrounding code unless the requested work makes a change necessary or there is a clear, concrete reason for it.
- Avoid unrelated refactoring, cleanup, style changes, or opportunistic behavior changes. Keep changes minimal and within the user's requested scope.
- This is not an absolute prohibition: when the user's request necessarily requires a structural change, make that necessary change directly. Do not force an unnecessary workaround merely to avoid changing the structure.
- If a change outside the explicit request is necessary, explain what changed and why. Always tell the user about structural, behavioral, or contract changes, especially any public API or other contract change, including the rationale and impact.

## Change Disclosure

- Do not make silent behavior changes while fixing or migrating code.
- If you notice and fix an issue outside the user's explicit request, call it out clearly in the response.
- This includes changes that look obviously correct, such as changing file-system operations to use a provider root (`targetPath + path`) instead of the raw path.
- Explain why the change was made, what behavior it changes, and that it can be reverted if the previous behavior was intentional.

## Public API Compatibility

- This project is under active development. Public API contracts do not need to be preserved solely for compatibility; break them when necessary.
- When breaking or materially changing a public API contract, explicitly explain the decision, the changed contract, and the resulting impact in the response.

## Language

- Unless the user explicitly asks for another language, respond in Korean by default.
- Even if the user writes in English, respond in Korean by default unless the user explicitly asks to change languages.

## Project Context

- This project is a Unity/C# project.
- When the user asks a question that requires understanding this project's structure, do not guess the structure from imagination. Inspect the actual files first, usually under the `/Packages` folder.
- Before any C# investigation or change, inspect the relevant assembly's `GenericGlobalUsing`, `GenericEditorGlobalUsing`, and `AssemblyInfo` files. Decide whether a namespace may be omitted and whether `internal` access is available only from those live files; never infer either from convention.
- RuniOS assemblies are defined by hand-authored `.csproj` files, not by `.asmdef` files. Never edit the generated `*.gen.csproj` files.

## Verification

- Do not run .NET build commands such as `dotnet build`, `dotnet test`, or generated or hand-authored Unity `.csproj`/`.sln` builds for verification of the Unity project. Unity compiles its own assemblies in a different way from the generated projects, so these commands do not reproduce its result.
- This restriction does not apply to standalone .NET projects that are independent of the Unity project, such as `RuniOS.APIBridge` and `RuniOS.CodeAnalysis`. Their build output is what the Unity project consumes (for example the bridge DLLs under `Packages/**/Plugins`), so run `dotnet build` there when a change requires regenerated output.
- Do not run syntax-only compile checks unless the user explicitly asks.
- For Unity/C# changes, prefer lightweight inspection such as reading the changed files and checking the intended API usage.

## C# Style

- Put `#nullable enable` at the very top of C# files.
- A class that declares a Unity lifecycle API method (for example one marked with `[OnAssemblyLoaded]` or `[OnAssemblyUnloading]` from `Unity.Scripting.LifecycleManagement`) must be declared `partial`. Do this even when the whole class lives in one file; follow the existing services such as `LinuxFileOpenService` (`sealed partial class`).

- Prefer `MathUtility` and its extensions over `System.Math` and `UnityEngine.Mathf`. Use `Math`/`Mathf` only when `MathUtility` and its extensions provide no equivalent.
- Do not use C# null-check syntax on `UnityEngine.Object`-derived objects (`?.`, `??`, `??=`, `is null`, `is not null`, `is { }`, and similar patterns). They bypass Unity's overloaded `==`/`!=` and its destroyed-object ("fake null") semantics. Use an explicit `if` or a ternary operator with `== null` / `!= null` (or an implicit `bool` conversion) instead.
- Do not look up assets by name with `Find`-style APIs such as `Shader.Find`. They only find assets that something else already pulled into the build, so they can silently return `null` in player builds. Put the asset in the package's `Resources/RuniOS/...` folder and load it with `Resources.Load`, or reference it from a serialized field. Follow existing loaders such as `WaveformRenderer`. Unity's built-in shaders (for example `Hidden/Internal-Colored`) are the exception: they cannot be placed in `Resources`, so `Shader.Find` is allowed for them.

## C# Member Layout

- Order members by kind: constants, then static properties and fields, then instance properties and fields, then constructors, then methods.
- Constructors go either before all the properties and fields or after all of them; a type never splits its properties and fields around its constructors. After them is the default. Some types, mostly value-holding types such as records and structs, read better with constructors first. Choose the order that fits each type best.
- Keep a member next to what depends on it when the dependency is strong. A backing field used by a property goes directly below that property with no blank line, as in `HexColor.value` and `_value`. A field or helper used only by one method goes next to that method. Fields that are not tied to one member go below all the properties.
- Group related members, and separate the groups with blank lines by topic, for example:

  ```csharp
  public SerializableNullable<float> logicalLowValue { get; set; }
  public SerializableNullable<float> logicalHighValue { get; set; }

  public float lowValue { get; set; }
  public float highValue { get; set; }
  ```

- Use more blank lines for higher-level boundaries. Members tied as a pair (such as `operator ==` and `operator !=`) have no blank line between them, members within a group have one, and larger sections of a type (constructors, properties, interface implementations, overrides, operators, parsing methods) are separated by three blank lines. Follow `Identifier`, `HexColor`, and `RuniBaseCompositeField<TValueType>` as references.
- In a small type, or one with only a few members per section, separate the sections with one blank line instead of three. Three blank lines there only make the file look empty. Follow `UnclampedSliderDragger` as a reference.

## No Python-Style Code and Heap Allocation

- Do not write Python-style C#: code that reaches for a convenient temporary collection instead of the straightforward algorithm. Examples are a `new List<T>()` or `new HashSet<T>()` inside a method only to collect, deduplicate, or reorder values, or removing duplicates by converting a list to a set and back. Write the direct, conventional loop, binary search, in-place operation, or existing collection API instead.
- Avoid unnecessary heap allocations: temporary collections, closures and lambdas that capture state, boxing, `string` building, LINQ, and `params` arrays. This is not a total ban. Allocate when it is really needed, and say why in a comment.
- Tell hot paths from the others. Code that runs every frame or on every pointer, layout, repaint, or mesh-generation event is a hot path. Allocating there is almost forbidden; if a collection is really needed, cache it in a field and clear it for reuse. Loading, building, rebuilding on a changed input, and other work that runs rarely may allocate when it keeps the code simple.

## Code design philosophy

Prefer the smallest implementation that expresses the intended contract.

Do not add behavior, policy, validation, abstraction, state, or lifecycle management unless it is required by the existing design or fixes a concrete demonstrated problem.

### Preserve intentional freedom

Do not make unspecified behavior deterministic merely for reproducibility.

For example:

- If objects are sorted by `order`, compare only `order`.
- Do not add type names, assembly names, registration order, GUIDs, or other tie-breakers unless the code explicitly requires a total ordering.
- Equal priority means equal priority. Their relative order may remain unspecified.
- Do not clamp or validate values merely because they look unusual if the current representation can validly express them.

Undefined or unconstrained behavior is not automatically a bug.

### Do not invent contracts

Do not infer new requirements from implementation details.

A field name such as `index`, a collection boundary, a type name, or the presence of a lifecycle callback does not by itself imply additional validation or semantics.

Before adding a rule, ask:

1. Is this rule already part of the code's contract?
2. Is it required for correctness?
3. Is there a concrete failure without it?

If all answers are no, do not add it.

### Avoid defensive overengineering

Do not introduce extra:

- state flags
- lifecycle state machines
- attach/detach tracking
- cleanup orchestration
- helper abstractions
- fallback paths
- deterministic tie-breakers
- duplicate validation
- synchronization
- caching
- exception wrapping

solely because they might theoretically be useful.

Use framework lifecycle and guarantees directly when they are sufficient.

Do not reimplement behavior already supplied by Unity, C#, UI Toolkit, or the surrounding architecture.

### Keep abstractions proportional

Do not create a new class, interface, wrapper, service, or helper merely to make code look architecturally complete.

A small direct implementation is preferred when it accurately represents the responsibility.

Extract something only when the extraction has a concrete semantic purpose, not merely to reduce visible code in a method.

### Respect semantic ownership

Two collections or values containing the same objects are not necessarily redundant if they represent different contracts or ownership.

Do not merge state solely because the current values happen to be identical.

Reason about what each piece of state means, not only about its runtime contents.

### Prefer transparent code

Prefer code whose behavior can be understood locally.

Avoid bookkeeping state whose only purpose is to coordinate other bookkeeping state.

Prefer:
```javascript
_screens.Sort(static (x, y) => x.order.CompareTo(y.order));
```

over adding unrelated tie-breakers for deterministic ordering.

### Changes must earn their complexity

Every nontrivial addition should answer:

> What concrete requirement or bug makes this necessary?

If there is no strong answer, leave the code simpler.

When reviewing existing code, do not "improve" something merely because a more defensive, deterministic, generalized, or extensible version can be imagined.

Preserve intentional simplicity.

### When uncertain

If something looks unusual but is internally valid, do not silently normalize it into a conventional pattern.

Preserve the existing behavior and mention the concern separately rather than changing the design.
