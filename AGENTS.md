# Agent Instructions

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

## Commit Granularity

- Do not put all pending work into a single commit. Split it into commits that each represent one logical change, such as a new contract, a bug fix, a rename, a feature built on top of them, and documentation updates.
- Order the commits so that each change comes after the changes it depends on.
- Intermediate commits are allowed to fail to compile; prefer clear logical boundaries over keeping every commit buildable.
- Keep user-written changes and agent-written changes in separate commits where practical, so `Co-Authored-By` can be applied accurately.
- When one file contains several logical changes, split them across commits instead of committing the file as a whole.
- Commit only the changes that belong to the requested work. Leave the user's unrelated working-tree and staged changes untouched.

## Commit Attribution

- Add an agent co-author trailer such as `Co-Authored-By` only to commits that include changes the agent actually wrote.
- Do not add it to commits whose changes were all written by the user, even when the agent staged them, wrote the commit message, and created the commit.
- Add it only when the agent's changes reflect its own independent judgment, such as designing an approach, working out a non-obvious implementation, or diagnosing and resolving a problem the user did not already pin down. Writing a substantial amount of code is not enough by itself.
- Do not add it when the agent's changes are, even if large:
  - simple or trivial edits that a person could make in a moment, such as fixing a typo, correcting a path or asset reference, or other small mechanical edits;
  - repetitive or mechanical work, such as renames, bulk replacements, applying the same pattern across files, or moving code;
  - simple bug fixes whose cause and fix are straightforward;
  - changes the user explicitly specified, where the agent only carried out what the user described without contributing its own design or reasoning.
- When a commit mixes user-written and agent-written changes, apply the same criteria to the agent's part alone.
- When unsure whether the agent's contribution qualifies, do not add it.

## Language

- Unless the user explicitly asks for another language, respond in Korean by default.
- Even if the user writes in English, respond in Korean by default unless the user explicitly asks to change languages.

## Project Context

- This project is a Unity/C# project.
- When the user asks a question that requires understanding this project's structure, do not guess the structure from imagination. Inspect the actual files first, usually under the `/Packages` folder.
- Before any C# investigation or change, inspect the relevant assembly's `GenericGlobalUsing`, `GenericEditorGlobalUsing`, and `AssemblyInfo` files. Decide whether a namespace may be omitted and whether `internal` access is available only from those live files; never infer either from convention.

## Unity Assembly Projects (.csproj)

- RuniOS assemblies under `Packages/io.github.rumi727.runios*` and `Assets/RuniOS.Test` are defined by hand-authored `Unity.Sdk` `.csproj` files, not by `.asmdef` files. The `.csproj` is the source of truth for the assembly name, root namespace, source globs, references, platforms (`UnityPlatformInclude`/`UnityPlatformExclude`), define constraints (`UnityDefineConstraint`), version defines (`UnityVersionDefine`), and compiler options.
- Compiler options that used to live in `csc.rsp` are MSBuild properties in these projects: `-langVersion` → `LangVersion`, `-nullable` → `Nullable`, `-warnaserror:` → `WarningsAsErrors`, `-nowarn:` → `NoWarn`, and `allowUnsafeCode` → `AllowUnsafeBlocks`. A `csc.rsp` next to a hand-authored `.csproj` is not read. Assemblies still defined by `.asmdef` (for example the FMOD plugin under `Assets/Plugins/FMOD`) keep using `csc.rsp`, including `Assets/csc.rsp`.
- When checking whether nullable is enabled or which language version applies, read the assembly's `.csproj` first, and fall back to `csc.rsp` only for `.asmdef`-based assemblies.
- `*.gen.csproj` files are generated by Unity from `.asmdef` files and are git-ignored. Do not edit them. Do not keep an `.asmdef` with the same name in a folder that has a hand-authored `.csproj`: the generated `X.gen.csproj` shadows `X.csproj`, and Unity then ignores the hand-authored project.
- Reference another hand-authored project as `<UpmProjectReference Include="X.csproj" />`, and a Unity package assembly that is still `.asmdef`-based as `<UpmProjectReference Include="X.gen.csproj" />`. `.asmdef` files cannot reference hand-authored projects, so an assembly that depends on a RuniOS assembly must also be a `.csproj`.
- Create new RuniOS assemblies as `.csproj` files, following an existing one such as `Packages/io.github.rumi727.runios.ui/Runtime/RuniOS.UI.csproj`. Unity does not exclude nested projects from a hand-authored project's `**/*.cs` glob, so when adding an assembly inside another project's folder, add its folder to the parent's `Compile` `Exclude`.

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

## Locks and Thread Safety

- A lock exists only to make several operations atomic together. Before taking one, name the invariant it protects: the operations that must not interleave with another thread. If there is none, do not lock.
- A value that can be updated on its own, such as a counter, a flag, or a reference, does not need a lock. Update it with `Interlocked` or `Volatile` instead, even when it sits next to state that is locked.
- Do not put unrelated state under one lock for convenience, such as a single `gate` that guards everything in a class. Each lock guards one invariant. State with a different invariant gets its own lock, or none.
- A thread that takes a lock waits for all the work anyone else does under it. Lumping unrelated work under one lock makes threads wait for work they do not depend on, which defeats the point of using threads. This is worst when the waiting thread is the main thread on a hot path, for example a property setter called on every pointer event or every frame.
- Keep only the work that must be atomic inside the lock. Do expensive work, such as many native calls or long scans, outside it when correctness allows, or hand it to the thread that owns it instead of making the caller wait.
- When the same field is written both inside and outside a lock, every write must be atomic (`Interlocked`). A plain `field++` under the lock can lose an update made outside it.
- Write down what each lock protects next to its declaration.

## USS Theme Separation

- Each control's styles are split into a base USS imported by the control theme (`ROS Control Style.tss`) and theme USS files imported by a specific theme (for example `Editor/... Style.uss` imported by `ROS Editor Theme.tss`).
- The base control USS may contain only rules the control cannot work without and whose values every theme is guaranteed to share: structural layout such as `flex-direction`, `flex-grow`/`flex-shrink`, `align-items`, `position` and overlay insets, `display`/`visibility` toggles that implement a state, `overflow`, `white-space`, and text alignment.
- Everything that is a design decision belongs in the theme USS, even when it affects layout: colors, backgrounds, borders, border radius, opacity, images and icons, and sizes, padding, and margins whose values a theme may choose differently.
- When unsure, put the rule in the theme USS. Follow existing base USS files such as `Toolbar Style.uss` and `IO Browser Place Style.uss` as references.
- The control theme file `ROS Control Style.tss` itself contains legacy rules that do not follow this separation. Ignore those rules and do not use them as a reference.
- USS combinators (`>` and descendant) match against the logical parent (`VisualElement.parent`), not the hierarchy parent, while the ancestor filter used before matching is built from the hierarchy. Children added through a custom `contentContainer` have the control itself as their logical parent, and elements moved elsewhere in the hierarchy (such as a popup moved into an overlay) lose their logical ancestors from the hierarchy. Do not select such children with ancestor selectors; have the control add a class to them instead (for example `RuniMenu.childUssClassName`).

## Standalone RuniOS.CodeAnalysis

- `RuniOS.CodeAnalysis` is a standalone Roslyn/.NET project, independent of the Unity runtime and editor projects.
- Do not apply Unity-specific C# conventions to files under `RuniOS.CodeAnalysis`: do not add a file-level `#nullable enable` directive or block-scoped namespace declarations. Preserve the existing file-scoped namespace style.
- The general C# rule requiring `#nullable enable` does not apply to `RuniOS.CodeAnalysis`. Its project-level nullable configuration remains authoritative.
- For `RuniOS.CodeAnalysis`, inspect its own project and source configuration instead of requiring Unity assembly files such as `GenericGlobalUsing`, `GenericEditorGlobalUsing`, or `AssemblyInfo`.

### Generators and Diagnostics

- A source generator must not emit code that fails to compile. When the input does not meet its requirements, skip that output instead of emitting broken code.
- Generated code must compile with Unity's default C# version (C# 9) whenever the feature allows it. When a newer version enables better output, such as `params ReadOnlySpan` in C# 13, emit the better form there, fall back on older versions, and report the fallback as a warning.
- Whenever a generator skips or degrades its output, an analyzer must tell the user why: which symbol or argument caused it, and what to change. Never skip silently.
- A compiler error for the same code is not by itself a reason to omit or remove a diagnostic. Omit it only when the compiler message already explains the actual cause, or when the invalid state can no longer occur.
- Report rules from analyzers, not from generators. A generator reports only what it alone can detect.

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
