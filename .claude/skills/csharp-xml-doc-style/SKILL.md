---
name: csharp-xml-doc-style
description: Use when writing, adding, revising, or normalizing C# XML documentation comments for user-authored C# projects. Applies the user's bilingual English/Korean, function-focused XML documentation style with strict public/protected prioritization, cref, paramref, langword, returns, exception, async-return, nullable-reference-setting detection, line-break, and minimal-change conventions.
metadata:
  short-description: User C# XML doc comment style
---

# C# XML Documentation Style

Use this skill whenever the user asks to write, add, revise, normalize, or review C# XML documentation comments for C# projects the user authors or maintains.

## Scope

- These rules apply only to XML documentation comments.
- Do not change implementation behavior just to satisfy documentation.
- If documentation work reveals a real implementation issue, call it out separately before changing behavior.
- Do not emphasize Unity unless the documented API specifically depends on Unity-facing behavior.
- Describe what the code does, not which engine or framework it belongs to.

## Minimal Change Rule

- If an existing XML comment already matches this style, leave it unchanged.
- If an existing XML comment does not match this style, update only the parts needed to bring it into style.
- Do not rewrite correct comments just to make wording slightly different.
- Preserve accurate domain-specific explanations when they are already clear.
- When changing an existing comment, avoid changing the documented contract unless the code proves the old comment was wrong.

## Documentation Targets

Prioritize XML documentation for APIs that other developers can actually use:

- Public types.
- Public members declared inside public types.
- Protected or protected internal members declared inside public types, when derived types outside the assembly can realistically use them.
- Public members nested under non-public types are not externally reachable in practice, so do not prioritize them.
- Private, internal, file-local, and other non-public implementation details should usually not receive XML documentation.
- Add XML documentation to private/internal members only when the logic is complex enough that a normal inline comment would be insufficient, such as a dense static constructor, reflection registration pipeline, cache invalidation routine, or non-obvious ordering algorithm.

## Ask When Unclear

- If you are less than about 95% confident what a member does, ask the user what the API is meant to do before writing XML documentation.
- Do not invent contracts, guarantees, threading behavior, ownership rules, persistence behavior, or exception conditions.
- If code behavior is understandable but intent is unclear, document only observable behavior and ask about intent before adding stronger wording.

## Language And Tone

- Write XML documentation bilingually by default: English first, Korean second.
- Keep both languages concise, technical, and natural.
- Assume the reader is an experienced programmer.
- Explain API contracts, edge cases, side effects, and failure cases clearly.
- Prefer precise Korean endings such as `반환합니다`, `발생합니다`, `가져옵니다`, `설정합니다`, `확인합니다`, `등록합니다`, `제거합니다`.
- Avoid marketing-like wording, vague praise, and unnecessary background.

## Bilingual Layout

For each XML documentation block, write English first and Korean second.

For one-sentence English and one-sentence Korean content, append `<br/>` to the English line, then write the Korean line on the next XML comment line. Do not put a single `<br/>` on its own `///` line.

```xml
/// <summary>
/// Gets a value indicating whether the provider owns an independent file-system structure.<br/>
/// 프로바이더가 독립적인 파일 시스템 구조를 가지는지 여부를 나타내는 값을 가져옵니다.
/// </summary>
```

For content that is two or more lines in either language, write the full English block first. Use `<br/>` at the end of each English line that should visually continue to the next English line, then place `<br/><br/>` on its own line to separate the English and Korean blocks. Apply the same `<br/>`-at-line-end rule inside the Korean block.

```xml
/// <summary>
/// This abstract class serves as a registry and resolver for types that implement specific attribute-based logic.<br/>
/// It automatically discovers classes derived from <see cref="TBase"/> that are decorated with <see cref="TAttribute"/> and manages them for lookup.
/// <br/><br/>
/// 이 추상 클래스는 특정 특성 기반 로직을 구현하는 타입들을 위한 레지스트리 및 리졸버 역할을 합니다.<br/>
/// <see cref="TAttribute"/>가 지정된 <see cref="TBase"/>의 파생 클래스를 자동으로 발견하고 조회할 수 있도록 관리합니다.
/// </summary>
```

Apply the same English-first/Korean-second structure to `<param>`, `<typeparam>`, `<returns>`, `<remarks>`, and `<exception>` by default. Skip bilingual text only when preserving an existing acceptable comment or when the user explicitly asks for a different language/style.

## General Style

- Prefer function-centered descriptions over framework-centered descriptions.
- Describe inputs, outputs, state changes, side effects, validity conditions, and lifecycle constraints when relevant.
- Keep `<summary>` short but specific.
- Use `<remarks>` for details that are useful but too long for `<summary>`.
- Use consistent Korean terms such as `메서드`, `속성`, `필드`, `인스턴스`, `컬렉션`, `식별자`, `핸들`, and `리소스`.
- Do not write comments that merely repeat the member name.

## XML Tags

Use the appropriate XML documentation tags:

- `<summary>`: What the member does.
- `<remarks>`: Additional behavior, algorithm notes, constraints, ordering, lifecycle, or examples.
- `<param name="...">`: Meaning of each parameter.
- `<typeparam name="...">`: Meaning or constraint of each generic type parameter.
- `<returns>`: Actual result observed by the caller.
- `<exception cref="...">`: Every exception that can reasonably be thrown by the method.
- `<inheritdoc/>`: Only when inherited documentation is fully accurate.
- `<see cref="..."/>`: Types, members, constants, properties, and methods.
- `<paramref name="..."/>`: Parameters.
- `<typeparamref name="..."/>`: Generic type parameters.
- `<see langword="..."/>`: C# language keywords.
- `<c>...</c>`: Inline code expressions or literal examples.
- `<b>...</b>`: Important emphasis inside XML documentation when it improves clarity.
- `<para>...</para>`: Paragraphs inside remarks or long descriptions.
- `<list type="bullet">`: Multiple cases, rules, or conditions.

## Keyword Formatting

Inside XML documentation, wrap C# language keywords with `<see langword="..."/>`.

Examples:

```xml
<see langword="true"/>
<see langword="false"/>
<see langword="null"/>
<see langword="default"/>
```

Do not write raw `true`, `false`, or `null` in prose unless they are inside `<c>` code examples.

## Line Breaks

Use `<br/>` for XML documentation line breaks, and attach it to the end of the text line that should break. Do not put a single `<br/>` on its own `///` line.

For a single line break between adjacent text lines:

```xml
/// First line.<br/>
/// Second line.
```

For a larger separation between English and Korean blocks, paragraphs, or sections, put `<br/><br/>` on its own `///` line:

```xml
/// First paragraph.
/// <br/><br/>
/// Second paragraph.
```

For multi-line content across English and Korean blocks:

```xml
/// First English line.<br/>
/// Second English line.
/// <br/><br/>
/// 첫 번째 한국어 줄입니다.<br/>
/// 두 번째 한국어 줄입니다.
```

For very long content with multiple logical paragraphs, use `<br/>` at the end of lines inside the same paragraph, and use `<br/><br/>` on its own XML comment line between paragraphs or major idea groups. Apply this pattern before and after the language boundary as needed:

```xml
/// First English paragraph, first line.<br/>
/// First English paragraph, second line.
/// <br/><br/>
/// Second English paragraph, first line.<br/>
/// Second English paragraph, second line.
/// <br/><br/>
/// 첫 번째 한국어 문단의 첫 줄입니다.<br/>
/// 첫 번째 한국어 문단의 두 번째 줄입니다.
/// <br/><br/>
/// 두 번째 한국어 문단의 첫 줄입니다.<br/>
/// 두 번째 한국어 문단의 두 번째 줄입니다.
```

Do not use malformed break tags such as `</br>`.

## Single-Line And Multi-Line Tags

Keep short tags on one line only when they are intentionally not bilingual, do not need visual line breaks, and contain no lists or multiple sentences. New bilingual parameter/type-parameter documentation should normally use a multi-line tag.

If a tag contains bilingual content, `<br/>`, `<br/><br/>`, a list, or multiple sentences that would be hard to read on one line, expand it to a multi-line tag. In multi-line tags, place `<br/>` at the end of the text line that should break.

```xml
/// <param name="identifier">
/// The identifier to resolve.<br/>
/// 확인할 식별자입니다.
/// </param>
```

Do not write bilingual or multi-line parameter documentation inline. Once a tag needs a visual line break, expand the tag body across multiple XML comment lines.

Prefer multi-line tags for bilingual `<summary>`, `<remarks>`, `<returns>`, `<exception>`, and any non-trivial `<param>` or `<typeparam>`.

## Async Return Rules

For methods returning `UniTask<T>`, `Task<T>`, `ValueTask<T>`, or similar awaitable generic types, document the awaited result, not the wrapper type.

Example:

```csharp
/// <returns>
/// When the asynchronous operation completes, returns the loaded <see cref="Texture2D"/>.<br/>
/// 비동기 작업이 완료되면 로드된 <see cref="Texture2D"/>를 반환합니다.
/// </returns>
UniTask<Texture2D> LoadTextureAsync();
```

Do not say it returns `UniTask<Texture2D>` unless the method literally returns a task object as data rather than as an awaitable operation.

For non-generic async methods such as `UniTask`, `Task`, or `ValueTask`, describe completion:

```xml
/// <returns>
/// An asynchronous operation that represents completion of the work.<br/>
/// 작업 완료를 나타내는 비동기 작업입니다.
/// </returns>
```

## Exceptions

Document every exception that can reasonably occur from explicit throws, validation branches, delegated APIs with meaningful caller impact, or documented contract violations.

- Use the most specific exception type available.
- If an exception is possible but depends on an implementation detail, phrase it as `may be thrown` / `발생할 수 있습니다`.
- Mention the relevant parameter, state, or condition with `<paramref/>`, `<see cref/>`, and `<see langword/>` where possible.

Example:

```xml
/// <exception cref="ArgumentNullException">
/// Thrown when <paramref name="identifier"/> is <see langword="null"/>.<br/>
/// <paramref name="identifier"/>가 <see langword="null"/>인 경우 발생합니다.
/// </exception>
/// <exception cref="InvalidOperationException">
/// Thrown when the method is called before tracking has started.<br/>
/// 트래킹이 시작되지 않은 상태에서 호출한 경우 발생합니다.
/// </exception>
```

## Nullable Reference Types

Before documenting nullability-sensitive APIs, check whether nullable reference types are enabled for the relevant project or assembly.

- In SDK-style C# projects, inspect `.csproj`, `Directory.Build.props`, or related MSBuild files for `<Nullable>enable</Nullable>`, `<Nullable>annotations</Nullable>`, or equivalent settings.
- In Unity projects, do not assume nullable is disabled just because Unity commonly defaults that way. Check how the assembly being documented is defined, then read the matching source:
  - Assemblies defined by a hand-authored `.csproj` (newer, MSBuild-based Unity versions): read the `.csproj` first, then related MSBuild files, as in any SDK-style project. A `csc.rsp` next to it is not authoritative.
  - Assemblies defined by `.asmdef`, predefined assemblies such as `Assembly-CSharp`, and legacy Unity versions: read the relevant compiler response files such as `csc.rsp`, and treat compiler flags like `-nullable:enable`, `-nullable:annotations`, `-nullable+`, or equivalent enabled/annotation modes as authoritative.
  - Do not mistake a `.csproj` generated by Unity (for example `*.gen.csproj`, or the IDE project files of legacy versions) for a hand-authored one. Its settings come from the `.asmdef` and `csc.rsp`.
- If nullable is enabled at the compiler level for the assembly being documented, respect nullable reference types even in Unity projects.
- Reflect nullable behavior accurately in signatures and documentation when code edits are in scope.
- If a parameter, return value, field, or property can be null and nullable annotations are enabled, the C# type should use `?`.
- In XML documentation, mention null behavior with `<see langword="null"/>`.
- Do not imply non-null results when the signature or implementation can return null.
- If the nullable setting cannot be determined and changing signatures is not explicitly requested, avoid modifying nullability annotations solely for documentation work; document the observable null behavior and mention uncertainty if it matters.

## Summary Patterns

Good:

```xml
/// <summary>
/// Determines whether the specified <paramref name="identifier"/> is currently being tracked.<br/>
/// 지정된 <paramref name="identifier"/>가 현재 트래킹되고 있는지 여부를 확인합니다.
/// </summary>
```

Bad:

```xml
/// <summary>
/// IsTracking method.<br/>
/// IsTracking 메서드입니다.
/// </summary>
```

## Returns Patterns

For boolean returns, prefer this shape:

```xml
/// <returns>
/// <see langword="true"/> if the condition is met; otherwise, <see langword="false"/>.<br/>
/// 조건을 만족하면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
/// </returns>
```

For nullable returns:

```xml
/// <returns>
/// The matching instance if found; otherwise, <see langword="null"/>.<br/>
/// 값을 찾은 경우 해당 인스턴스를 반환하고, 그렇지 않으면 <see langword="null"/>을 반환합니다.
/// </returns>
```

For collection returns:

```xml
/// <returns>
/// A collection containing the elements that match the condition.<br/>
/// 조건에 맞는 요소를 포함하는 컬렉션을 반환합니다.
/// </returns>
```

## Remarks Patterns

Use `<remarks>` when behavior needs more detail than a summary can carry. Prefer this for confusing contracts, independent/externally mutable state, provider behavior, reflection discovery, caching, ordering, lifecycle, and ownership rules.

```xml
/// <remarks>
/// <para>This property depends on the concrete <see cref="IIOProvider"/> implementation.</para>
/// <list type="bullet">
/// <item><description>
///   Returns <see langword="true"/> when the provider refers to a structure that is controlled by the provider or developer, such as an asset bundle, compressed archive, or virtual directory.
/// </description></item>
/// <item><description>
///   Returns <see langword="false"/> when the provider refers to a normal file-system path that can be changed by the OS or other programs.
/// </description></item>
/// </list>
/// <br/><br/>
/// <para>이 속성은 <see cref="IIOProvider"/>의 구체적인 구현에 따라 다르게 동작합니다.</para>
/// <list type="bullet">
/// <item><description>
///   프로바이더 또는 개발자가 제어하는 에셋 번들, 압축 파일, 가상 디렉터리 같은 구조를 참조하는 경우 <see langword="true"/>를 반환합니다.
/// </description></item>
/// <item><description>
///   OS나 다른 프로그램이 변경할 수 있는 일반 파일 시스템 경로를 참조하는 경우 <see langword="false"/>를 반환합니다.
/// </description></item>
/// </list>
/// </remarks>
```

## Complex Non-Public Example

Document non-public implementation members only when they are unusually complex and important to maintain correctly.

```csharp
/// <summary>
/// Initializes the static members of the <see cref="AttributeTypeResolver{TBase,TAttribute}"/> class.<br/>
/// This process subscribes to <see cref="ReflectionUtility.onListUpdate"/> and immediately performs the initial discovery of handler types.
/// <br/><br/>
/// <see cref="AttributeTypeResolver{TBase,TAttribute}"/> 클래스의 정적 멤버를 초기화합니다.<br/>
/// 이 과정은 <see cref="ReflectionUtility.onListUpdate"/>에 구독하고 핸들러 타입의 초기 발견을 즉시 수행합니다.
/// </summary>
static AttributeTypeResolver()
{
}
```

## Complete Example

```csharp
/// <summary>
/// Asynchronously loads the resource associated with the specified <paramref name="identifier"/>.<br/>
/// 지정된 <paramref name="identifier"/>에 해당하는 리소스를 비동기로 로드합니다.
/// </summary>
/// <param name="identifier">
/// The value that identifies the resource to load.<br/>
/// 로드할 리소스를 식별하는 값입니다.
/// </param>
/// <param name="cancellationToken">
/// The cancellation token used to cancel the load operation.<br/>
/// 로드 작업을 취소하는 데 사용되는 취소 토큰입니다.
/// </param>
/// <returns>
/// When the asynchronous operation completes, returns the loaded <see cref="Texture2D"/>.<br/>
/// 비동기 작업이 완료되면 로드된 <see cref="Texture2D"/>를 반환합니다.
/// </returns>
/// <exception cref="ArgumentNullException">
/// Thrown when <paramref name="identifier"/> is <see langword="null"/>.<br/>
/// <paramref name="identifier"/>가 <see langword="null"/>인 경우 발생합니다.
/// </exception>
/// <exception cref="OperationCanceledException">
/// Thrown when the operation is canceled through <paramref name="cancellationToken"/>.<br/>
/// <paramref name="cancellationToken"/>을 통해 작업이 취소된 경우 발생합니다.
/// </exception>
public UniTask<Texture2D> LoadAsync(Identifier identifier, CancellationToken cancellationToken);
```






