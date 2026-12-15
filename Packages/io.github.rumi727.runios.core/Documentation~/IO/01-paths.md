# 1. 경로: `RuniPath`, `PhysicalPath`, `FileExtension`

> 기준 커밋: `b3e1a343`. 1.1~1.3절과 1.5절의 경로 정규화·결합 부분은 그 뒤의 `.`·`..` 정규화 변경을 반영했습니다. [← 목차](README.md) · 다음: [2. 공급자와 노드](02-providers-and-nodes.md)

IO 시스템에는 경로 타입이 둘 있습니다.

- **`RuniPath`**는 공급자(provider) 루트를 기준으로 한 **논리 경로**입니다. 구분자는 항상 `/`이고 앞에 루트가 붙지 않습니다. 모든 `IIOProvider` API가 이 타입을 받습니다.
- **`PhysicalPath`**는 운영체제가 이해하는 **절대 경로**입니다. 디스크에 닿는 공급자([4장](04-physical-and-sandbox.md))만 씁니다.

두 타입이 나뉘어 있어서 공급자 API는 "실제 파일이 어디에 있는가"를 몰라도 됩니다. 같은 `RuniPath`가 로컬 폴더, APK 안의 에셋, 메모리 속 가상 파일 중 어디로도 갈 수 있습니다. 이 장은 두 타입의 정규화 규칙과, `RuniPath`가 `PhysicalPath`로 바뀌는 순간 규칙이 어떻게 달라지는지를 다룹니다.

- [1.1 `RuniPath`의 정규화](#11-runipath의-정규화)
- [1.2 결합과 파생 경로](#12-결합과-파생-경로)
- [1.3 상위·상대 경로 판정](#13-상위상대-경로-판정)
- [1.4 `FileExtension`과 확장자 규칙](#14-fileextension과-확장자-규칙)
- [1.5 `PhysicalPath`: 디스크에 닿을 때](#15-physicalpath-디스크에-닿을-때)
- [1.6 직렬화](#16-직렬화)
- [1.7 정리: 경로가 디스크에 닿기까지](#17-정리-경로가-디스크에-닿기까지)

## 1.1 `RuniPath`의 정규화

[`RuniPath`](../../Runtime/IO/RuniPath.cs#L21)는 문자열 하나(`_value`)를 감싼 구조체입니다. 값이 들어오는 길은 생성자와 `value` setter 두 가지이고, 둘 다 `NormalizePath`를 거칩니다.

```csharp
// Runtime/IO/RuniPath.cs
45  public string value
    {
47      readonly get => _value ?? string.Empty;                      // ① default(RuniPath)도 빈 경로
48      set => _value = NormalizePath(value ?? string.Empty);
    }
50  [SerializeField, FieldName("runios-editor:gui.value"), NotNullField, Delayed, JsonIgnore] string? _value;
…
60  public RuniPath(string path) => _value = NormalizePath(path);
```

① `_value`가 `null`이어도 `value`는 빈 문자열을 돌려줍니다. 그래서 `default(RuniPath)`, `RuniPath.empty`, `new RuniPath("")`가 모두 같은 "공급자 루트"를 뜻합니다.

정규화의 목표는 **같은 위치는 언제나 같은 문자열**이 되게 하는 것입니다. 그래야 `RuniPath`를 비교하거나 딕셔너리 키로 쓸 때, 그리고 어느 공급자에 넘겨도 같은 위치를 가리킵니다. 규칙은 다음과 같습니다.

- 빈 세그먼트(`//`, 앞뒤 `/`)와 `.` 세그먼트는 버립니다.
- `..` 세그먼트는 바로 앞의 이름을 지웁니다.
- 지울 이름이 없는 `..`은 결과의 **맨 앞**에 남습니다. 맨 앞의 `..`은 "기준 루트보다 위"를 뜻합니다([1.3절](#13-상위상대-경로-판정)).

정규화는 [`NormalizePath`](../../Runtime/IO/RuniPath.cs#L384)입니다. `..`이 자기 **앞의** 이름을 지우기 때문에, 세그먼트를 **뒤에서부터** 읽으면 "아직 지워야 할 이름의 개수"를 정수 하나(`skip`)로 들고 갈 수 있습니다. 스택에 쌓일 것이 모두 `..`이라 개수만 알면 되기 때문입니다. 길이를 먼저 세고(`CalculateNormalizeLength`, 같은 순서로 읽음) `string.Create`로 결과를 뒤에서부터 채워, 중간 문자열이나 컬렉션을 만들지 않습니다.

```csharp
// Runtime/IO/RuniPath.cs
384 public static string NormalizePath(ReadOnlySpan<char> path)
    {
        …
389     int length = CalculateNormalizeLength(path);                    // ① 결과 길이를 먼저 계산 (아래와 같은 규칙)
        …
394     return string.Create(length, path, static (span, path) =>
        {
            …
398         int skip = 0;
399         while (TryGetPreviousSegment(path, ref end, out ReadOnlySpan<char> segment))   // ② 뒤에서부터 세그먼트를 읽음
            {
401             if (segment.IsEmpty || segment is ".")                    // ③ 빈 세그먼트와 "."은 버림
402                 continue;
404             if (segment is "..")                                       // ④ 지울 이름이 하나 늘어남
                {
406                 skip++;
407                 continue;
                }
410             if (skip > 0)                                              // ⑤ 이 이름은 뒤의 ".."이 지움
                {
412                 skip--;
413                 continue;
                }
416             if (dst < span.Length)
417                 span[--dst] = directorySeparatorChar;
419             dst -= segment.Length;                                     // ⑥ 남는 이름을 뒤에서부터 채움
420             segment.CopyTo(span.Slice(dst));
            }
424         for (; skip > 0; skip--)                                       // ⑦ 지울 이름이 바닥나고 남은 ".."은 맨 앞에
            { … ".." 쓰기 … }
        });
    }
```

| 입력 | 결과 | 이유 |
| --- | --- | --- |
| `"/a//b/"` | `"a/b"` | 앞뒤 `/` 제거, 빈 조각 제거 |
| `"a/./b"` | `"a/b"` | `.`은 버림 |
| `"a/../b"` | `"b"` | `..`이 `a`를 지움 |
| `"a/../../b"` | `"../b"` | 지울 이름이 없는 `..`은 맨 앞에 남음 |
| `"."`, `""`, `"/"` | `""` | 빈 경로 = 공급자 루트 |
| `"a\b"` | `"a\b"` | `\`는 구분자가 아니라 이름의 일부 ([1.5절](#15-physicalpath-디스크에-닿을-때)) |
| `"A/B"` | `"A/B"` | 대소문자 유지 |

`\`를 이름으로 두는 것은 의도입니다. 리눅스에는 이름에 `\`가 들어간 파일이 실제로 있을 수 있고, 이를 `/`로 바꾸면 그 파일을 나타낼 수 없습니다. 반대로 `.`과 `..`이라는 이름의 파일은 어느 운영체제에도 없으므로, `RuniPath`에서 해석해도 잃는 것이 없습니다.

`..`이 해석된 뒤에 남을 수 있는 곳은 맨 앞뿐입니다. 그래서 "루트 바깥을 가리키는가"는 첫 세그먼트만 보면 됩니다. 이것이 [`IsOutsideRoot`](../../Runtime/IO/RuniPath.cs#L252)이고, 각 공급자는 이 값으로 루트 바깥 경로를 처리합니다([2장](02-providers-and-nodes.md)).

허용하지 않는 문자는 검사하지 않습니다. [`RuniPathUtility.FixPathChars`](../../Runtime/Utility/RuniPathUtility.cs#L38)와 `FixFileNameChars`가 있지만 IO 코드 안에서는 부르지 않습니다.

**비교는 정규화된 문자열의 ordinal 비교입니다.** [`Equals`](../../Runtime/IO/RuniPath.cs#L526)는 `value == other.value`이고, `GetHashCode`도 `value`의 해시입니다. 대소문자를 구분합니다. 정규화 덕분에 `RuniPath.From("a/../b") == RuniPath.From("b")`입니다.

> **관찰된 동작:** `RuniPath == string` 연산자([`#L655`](../../Runtime/IO/RuniPath.cs#L655), [`#L673`](../../Runtime/IO/RuniPath.cs#L673))는 오른쪽 문자열을 정규화하지 않고 비교합니다. `RuniPath.From("a/b") == "/a/b"`는 `false`입니다.

## 1.2 결합과 파생 경로

`/` 연산자는 [`Combine`](../../Runtime/IO/RuniPath.cs#L308)입니다.

```csharp
// Runtime/IO/RuniPath.cs
308 public readonly RuniPath Combine(RuniPath path)
    {
310     if (length == 0 && path.length == 0)
311         return empty;
312     else if (length == 0)                     // ① 루트 / x = x
313         return path;
314     else if (path.length == 0)                // ② x / 루트 = x
315         return this;
318     if (path.IsOutsideRoot())                 // ③ 오른쪽이 ".."으로 시작하면 이어 붙여 다시 정규화
319         return new RuniPath { _value = NormalizePath(string.Concat(value, "/", path.value)) };
321     return new RuniPath
        {
            _value = string.Create(length + 1 + path.length, (left: this, right: path), static (span, state) =>
            { … 왼쪽 복사, '/' 하나, 오른쪽 복사 … })   // ④ 그 밖에는 이어 붙이기만
        };
    }
…
356 public readonly RuniPath Combine(string path) => Combine(new RuniPath(path));   // ⑤ 문자열은 먼저 정규화
```

④ 양쪽이 정규화되어 있고 오른쪽에 `..`이 없으면, 이어 붙인 결과도 정규화되어 있으므로 `/` 하나로 잇기만 합니다. ③ 오른쪽이 `..`으로 시작하면 왼쪽 끝의 이름을 지워야 하므로 정규화를 한 번 더 거칩니다. 드문 경우라 중간 문자열을 하나 만듭니다.

그래서 `Combine`의 결과는 언제나 "두 경로를 `/`로 이은 뒤 정규화한 것"과 같고, **결합법칙**이 성립합니다. `(a / b) / c`와 `a / (b / c)`는 모두 `a/b/c`를 정규화한 것과 같습니다.

| 식 | 결과 |
| --- | --- |
| `"x/y" / ".." / "../z"` (어느 쪽부터 묶어도) | `"z"` |
| `"" / ".." / "a"` | `"../a"` |
| `"a" / "../../b"` | `"../b"` |

파생 경로를 만드는 메서드도 같은 방식으로 `_value`를 직접 채웁니다. 정규화된 경로의 일부를 잘라낸 결과는 여전히 정규화되어 있기 때문입니다.

| 메서드 | 줄 | 구현 | 예 (`"dir/name.tar.gz"`) |
| --- | --- | --- | --- |
| `GetFileName()` | [#L120](../../Runtime/IO/RuniPath.cs#L120) | 마지막 `/` 뒤 | `name.tar.gz` |
| `GetFileNameWithoutExtension()` | [#L130](../../Runtime/IO/RuniPath.cs#L130) | 마지막 확장자 제거 | `name.tar` |
| `GetPathWithoutExtension()` | [#L140](../../Runtime/IO/RuniPath.cs#L140) | 마지막 확장자 제거 | `dir/name.tar` |
| `GetParentPath()` | [#L157](../../Runtime/IO/RuniPath.cs#L157) | 한 칸 위 (아래 참고) | `dir` |
| `GetExtension()` | [#L103](../../Runtime/IO/RuniPath.cs#L103) | `FileExtension` | `.gz` |
| `AddExtension(ext)` | [#L268](../../Runtime/IO/RuniPath.cs#L268) | 뒤에 붙임 | — |
| `SetExtension(ext)` | [#L284](../../Runtime/IO/RuniPath.cs#L284) | `GetPathWithoutExtension().AddExtension(ext)` | — |
| `Deconstruct(out dir, out name)` | [#L555](../../Runtime/IO/RuniPath.cs#L555) | 부모 + 파일 이름 | — |

[`GetParentPath`](../../Runtime/IO/RuniPath.cs#L157)는 항상 `p / ".."`와 같은 결과를 냅니다. 이름으로 끝나는 경로는 마지막 세그먼트를 잘라내고, 빈 경로나 `..`으로 끝나는 경로는 `..`을 하나 더 붙입니다. `..`을 잘라내면 위가 아니라 아래로 내려가기 때문입니다.

| 경로 | `GetParentPath()` |
| --- | --- |
| `"a/b"` | `"a"` |
| `"a"` | `""` |
| `""` | `".."` |
| `".."` | `"../.."` |

루트의 부모가 루트가 아니라 `..`이므로, 부모를 따라 올라가는 반복문은 빈 경로(`IsEmpty()`)에서 멈춰야 합니다.

이름을 다루는 메서드(`GetFileName`, `GetExtension`, `GetFileNameWithoutExtension`, `GetPathWithoutExtension`)는 **이 경로만** 봅니다. 정규화된 경로에서 마지막 세그먼트가 `..`인 경우는 `..`, `../..`처럼 이름이 하나도 없는 경로뿐이므로, 이런 경로는 빈 경로처럼 이름이 없는 것으로 다룹니다. [`GetFileName`](../../Runtime/Utility/RuniPathUtility.cs#L205)이 `..`을 빈 이름으로 돌려주고, 나머지는 그 결과를 따릅니다.

| 경로 | `GetFileName` | `GetExtension` | `GetPathWithoutExtension` |
| --- | --- | --- | --- |
| `""` | `""` | `""` | `""` |
| `".."`, `"../.."` | `""` | `""` | 그대로 |
| `"../a.txt"` | `"a.txt"` | `".txt"` | `"../a"` |

결합한 위치의 이름이 필요하면 `(a / b).GetFileName()`처럼 먼저 결합합니다. `IONode`는 공급자와 경로를 함께 들고 다니므로 이런 실수를 줄여 줍니다([2.4절](02-providers-and-nodes.md#24-ionode-공급자--경로)).

## 1.3 상위·상대 경로 판정

상위 경로 판정은 [`RuniPathUtility.StartsWith`](../../Runtime/Utility/RuniPathUtility.cs#L373)에 있습니다.

```csharp
// Runtime/Utility/RuniPathUtility.cs
373 public static bool StartsWith(scoped ReadOnlySpan<char> path, scoped ReadOnlySpan<char> startPath)
    {
376     if (startPath.IsEmpty)                                            // ① 빈 경로(루트)는 루트 밖이 아닌 모든 경로의 상위
377         return !IsOutsideRoot(path);
379     if (path.SequenceEqual(startPath))
380         return true;
381     if (path.Length <= startPath.Length)
382         return false;
386     return path[startPath.Length] == RuniPath.directorySeparatorChar  // ② 접두사 바로 뒤가 '/'여야 함
            && path.StartsWith(startPath, StringComparison.Ordinal)
            && !IsOutsideRoot(path.Slice(startPath.Length + 1));      // ③ 남은 부분이 위로 올라가면 하위가 아님
    }
```

② 문자열 접두사만 보면 `"folder_A"`가 `"folder"`의 하위로 잘못 판정됩니다. 접두사 바로 뒤에 구분자가 있는지 확인해 **조각 경계**에서만 맞춥니다.

①③ 맨 앞에 `..`이 남은 경로는 기준보다 위를 가리키므로 하위가 아닙니다. `"../a"`는 루트(`""`) 아래가 아니고, `"../.."`는 `".."` 아래가 아닙니다. ③은 접두사가 `..`으로만 이루어진 경우에만 걸립니다.

[`IsOutsideRoot`](../../Runtime/Utility/RuniPathUtility.cs#L403)는 첫 세그먼트가 `..`인지 봅니다.

상대 경로는 [`TryGetRelativePath`](../../Runtime/Utility/RuniPathUtility.cs#L333)가 같은 규칙으로 계산합니다. 같은 경로면 빈 경로, 하위면 `기준 + '/'` 뒤를 잘라 돌려줍니다(기준이 루트면 경로 그대로). 하위가 아니면 `false`입니다. 이 함수는 [4장](04-physical-and-sandbox.md)의 열거와 [9장](09-virtual-fs.md)의 가상 트리에서 "루트 기준 경로"를 되돌릴 때 씁니다.

`GetRelativePath`(실패 시 결과를 돌려주는 버전)는 실패하면 빈 경로를 돌려줍니다([`RuniPathUtility.cs#L310`](../../Runtime/Utility/RuniPathUtility.cs#L310)). 빈 경로는 "루트"와 구분되지 않으므로, 하위인지 모르는 경로에는 `TryGetRelativePath`를 씁니다.

## 1.4 `FileExtension`과 확장자 규칙

[`FileExtension`](../../Runtime/IO/FileExtension.cs#L15)은 **점을 포함한** 확장자(`".json"`)입니다. setter가 입력 전체에서 확장자만 뽑아 저장합니다.

```csharp
// Runtime/IO/FileExtension.cs
61  public string value
    {
63      readonly get => _value ?? string.Empty;
64      set
        {
66          value ??= string.Empty;
67          _value = RuniPathUtility.GetExtension(value).ToString();   // ① 경로든 확장자든 마지막 확장자만 남김
        }
    }
```

① 그래서 `new FileExtension("dir/a.json")`과 `new FileExtension(".json")`은 같은 값입니다. 확장자를 찾는 규칙은 [`GetExtension`](../../Runtime/Utility/RuniPathUtility.cs#L177)입니다.

```csharp
// Runtime/Utility/RuniPathUtility.cs
179 ReadOnlySpan<char> fileName = GetFileName(path);                       // ① 마지막 세그먼트 (".."이면 빈 이름)
180 int extIndex = fileName.LastIndexOf(FileExtension.extensionSeparatorChar);
182 if (extIndex < 0)                                                      // ② 이름에 '.'이 없으면 확장자 없음
183     return ReadOnlySpan<char>.Empty;
185 return fileName.Slice(extIndex);                                       // ③ 마지막 '.'부터 끝까지
```

이 규칙에서 나오는 결과를 표로 보면 다음과 같습니다.

| 입력 | `GetExtension` | 비고 |
| --- | --- | --- |
| `"a.tar.gz"` | `".gz"` | 마지막 확장자만 |
| `"dir.v2/readme"` | `""` | 점이 디렉터리 이름에만 있음 |
| `".json"` | `".json"` | |
| `"json"` | `""` | 점이 없음 |
| `"dir/.config"` | `".config"` | 점 파일은 이름 전체가 확장자 |
| `".."` | `""` | 이름이 없는 경로 |

> **관찰된 동작:** 점 없이 `"json"`을 넘기면 빈 확장자가 됩니다([`FileExtension.cs#L47`](../../Runtime/IO/FileExtension.cs#L47)). 따라서 `AddExtension("json")`은 아무것도 붙이지 않고, `new ExtensionMatcher("json")`은 확장자가 없는 파일만 맞춥니다.

> **관찰된 동작:** 점 파일에서 [`GetPathWithoutExtension`](../../Runtime/Utility/RuniPathUtility.cs#L250)은 이름 전체를 지웁니다. `"dir/.config"` → `"dir"`(260~261행). 그 결과 `SetExtension(".txt")`는 `"dir.txt"`가 됩니다.

## 1.5 `PhysicalPath`: 디스크에 닿을 때

[`PhysicalPath`](../../Runtime/IO/PhysicalPath.cs#L19)는 항상 절대 경로입니다. 생성할 때 [`NormalizePath`](../../Runtime/IO/PhysicalPath.cs#L320)가 운영체제 규칙으로 정리합니다.

```csharp
// Runtime/IO/PhysicalPath.cs
320 public static string NormalizePath(string path)
    {
322     if (string.IsNullOrEmpty(path))
323         path = Directory.GetCurrentDirectory();           // ① 빈 경로 = 현재 작업 디렉터리
325     string fullPath = Path.GetFullPath(path);             // ② '..' 해석, Windows에서는 '\'도 구분자
326     int rootLength = Path.GetPathRoot(fullPath.AsSpan()).Length;
328     int trimmedLength = fullPath.Length;
329     while (trimmedLength > rootLength && (fullPath[trimmedLength - 1] == Path.DirectorySeparatorChar || fullPath[trimmedLength - 1] == Path.AltDirectorySeparatorChar))
330         trimmedLength--;                                  // ③ 끝 구분자 제거 (루트는 남김)
332 #if UNITY_EDITOR_WINDOWS || (!UNITY_EDITOR && UNITY_STANDALONE_WINDOWS)
333     bool needsCopy = true;
334 #else
335     bool needsCopy = trimmedLength != fullPath.Length || fullPath.Contains(Path.AltDirectorySeparatorChar);
336 #endif
337     if (!needsCopy)
338         return fullPath;                                  // ④ 바꿀 것이 없으면 할당 없이 반환
340     return string.Create(trimmedLength, fullPath, static (span, state) =>
        {
342         for (int i = 0; i < span.Length; i++)
            {
344             char c = state[i];
345 #if UNITY_EDITOR_WINDOWS || (!UNITY_EDITOR && UNITY_STANDALONE_WINDOWS)
346             c = char.ToLowerInvariant(c);                 // ⑤ Windows에서는 전부 소문자
347 #endif
348             if (c == Path.AltDirectorySeparatorChar)
349                 span[i] = Path.DirectorySeparatorChar;    // ⑥ '/'를 운영체제 구분자로
350             else
351                 span[i] = c;
            }
        });
    }
```

① `default(PhysicalPath)`의 `value`도 이 경로를 거쳐 현재 작업 디렉터리가 됩니다([`#L29`](../../Runtime/IO/PhysicalPath.cs#L29)). 매번 계산되므로 작업 디렉터리가 바뀌면 값도 바뀝니다. ② `Path.GetFullPath`가 `..`과 `.`을 해석합니다. `RuniPath`는 이미 정규화되어 맨 앞에만 `..`이 남으므로, 여기서 해석되는 것은 `PhysicalPath`를 위로 올리는 맨 앞의 `..`뿐입니다. 두 해석은 모두 링크를 따라가지 않고 문자열만 보므로 결과가 같습니다.

> **관찰된 동작:** ⑤ Windows 에디터와 Windows 스탠드얼론에서는 물리 경로 전체를 소문자로 바꿉니다. 그래서 [`PhysicalIOProvider.EnumerateEntries`](../../Runtime/IO/PhysicalIOProvider.cs#L127)가 돌려주는 `IOEntry.path`도 Windows에서만 소문자가 되고(파일 이름 `metaData.name`은 원래 대소문자), Linux·Android·가상 공급자는 원래 대소문자를 유지합니다. 경로를 대소문자 구분 규칙으로 다시 검사하는 코드(예: [리소스 `Identifier`](../../Runtime/Resource/Identifier.cs#L296)는 소문자만 허용)는 플랫폼에 따라 결과가 달라질 수 있습니다.

`RuniPath`를 붙일 때는 [`Combine(RuniPath)`](../../Runtime/IO/PhysicalPath.cs#L206)를 씁니다.

```csharp
// Runtime/IO/PhysicalPath.cs
206 public readonly PhysicalPath Combine(RuniPath path)
    {
208     if (path.length == 0)
209         return this;
212     if (!IsRepresentable(path))                      // ① 이 파일 시스템에 있을 수 없는 이름은 거부
213         throw new ArgumentException(…);
215     return (PhysicalPath)string.Create(length + 1 + path.length, (left: this, right: path), static (span, state) =>
        {
            … 왼쪽 복사, Path.DirectorySeparatorChar …
            char c = state.right.value[i];
            if (c == RuniPath.directorySeparatorChar)
                span[index] = Path.DirectorySeparatorChar;   // ② 논리 구분자 '/'를 운영체제 구분자로
            …
        });                                                  // ③ (PhysicalPath) 캐스트가 NormalizePath를 다시 부름
    }
```

③ 결과를 `(PhysicalPath)`로 캐스트하면 [`explicit operator`](../../Runtime/IO/PhysicalPath.cs#L433)가 `NormalizePath`를 다시 부릅니다. 이때 맨 앞의 `..`이 해석되어 경로가 위로 올라갈 수 있습니다. 이것을 루트 밖으로 나가지 못하게 막는 일이 [4장](04-physical-and-sandbox.md)의 샌드박스입니다.

① 운영체제가 실패하지 않고 **다른 위치로 해석하는** 이름은 결합하기 전에 거부합니다. [`IsRepresentable`](../../Runtime/IO/PhysicalPath.cs#L283)은 Windows 에디터와 Windows 스탠드얼론에서만 이런 세그먼트를 찾습니다. 맨 앞의 `..`은 이름이 아니므로 검사하지 않습니다.

| 이름 | Windows가 하는 일 |
| --- | --- |
| `\`가 들어간 이름 (`a\b`) | 구분자로 읽어 폴더 경로가 됨 |
| `:`가 들어간 이름 | 드라이브나 대체 데이터 스트림으로 읽음 |
| `.`이나 공백으로 끝나는 이름 (`runios.`) | 끝을 지워 다른 이름(`runios`)과 겹침 |
| `CON`, `NUL`, `COM1` 같은 예약 이름 | 장치를 가리킴 |

다른 플랫폼에서는 모든 이름을 받아들입니다. 리눅스에서 `a\b`는 그런 이름의 파일입니다. 그래서 같은 `RuniPath`가 플랫폼에 따라 "있을 수 있는 이름인지"는 달라도, **다른 위치를 가리키는 일**은 없습니다. 있을 수 없는 이름은 [`PhysicalIOProvider`](04-physical-and-sandbox.md)에서 존재 확인은 `false`, `GetEntry`는 `null`, 그 밖의 작업은 `ArgumentException`이 됩니다.

상위 판정 [`StartsWith`](../../Runtime/IO/PhysicalPath.cs#L149)는 `RuniPath`와 같은 조각 경계 규칙에, 루트(`C:\`, `/`)는 이미 구분자로 끝나므로 접두사만 보는 분기를 더합니다(156~157행).

두 경로 타입의 문자열 변환 규칙은 다릅니다. `PhysicalPath`는 `string`으로 **암시적** 변환되고([`#L423`](../../Runtime/IO/PhysicalPath.cs#L423)) `System.IO` API에 바로 넘길 수 있습니다. `RuniPath`는 **명시적** 변환만 있습니다([`RuniPath.cs#L596`](../../Runtime/IO/RuniPath.cs#L596)). 그래서 논리 경로는 운영체제 API에 저절로 넘어가지 않고, 넘기려면 명시적으로 변환해야 합니다.

## 1.6 직렬화

세 타입 모두 Unity 직렬화(`[SerializeField] _value`)와 Newtonsoft JSON을 지원합니다.

- Unity 직렬화 콜백은 `value = value`입니다([`RuniPath.cs#L742`](../../Runtime/IO/RuniPath.cs#L742)). 인스펙터에서 직접 고친 문자열도 저장·로드할 때 정규화됩니다.
- JSON은 문자열 하나입니다. [`RuniPathConverter`](../../Runtime/Json/Converters/IO/RuniPathConverter.cs#L13)와 `PhysicalPathConverter`는 문자열이 아닌 토큰에서 `JsonReaderException`을 던집니다.

> **관찰된 동작:** `FileExtension`의 특성은 `[JsonConverter(typeof(FileExtension))]`로, 컨버터가 아니라 타입 자신을 가리킵니다([`FileExtension.cs#L14`](../../Runtime/IO/FileExtension.cs#L14)). 같은 폴더의 [`FileExtensionConverter`](../../Runtime/Json/Converters/IO/FileExtensionConverter.cs#L13)는 어디서도 참조하지 않습니다.

## 1.7 정리: 경로가 디스크에 닿기까지

![경로가 디스크에 닿기까지](images/path-pipeline.svg)

| 단계 | 하는 일 | 바뀌지 않는 것 |
| --- | --- | --- |
| `RuniPath.NormalizePath` | 앞뒤 `/` 제거, 연속 `/` 합침, `.` 제거, `..` 해석 (남는 `..`은 맨 앞) | `\`, 대소문자 |
| `RuniPath` `/` 결합 | `/` 하나로 이어 붙임, 오른쪽이 `..`으로 시작하면 다시 정규화 | |
| `PhysicalPath.Combine` | Windows에서 있을 수 없는 이름 거부, `/` → 운영체제 구분자 | |
| `PhysicalPath.NormalizePath` | `GetFullPath`(맨 앞 `..` 해석), 끝 구분자 제거, Windows 소문자화 | |
| 샌드박스 ([4장](04-physical-and-sandbox.md)) | 루트 밖·링크 경유 거부 | |
