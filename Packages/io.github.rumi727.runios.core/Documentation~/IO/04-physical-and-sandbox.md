# 4. `PhysicalIOProvider`와 샌드박스

> 기준: 샌드박스 개편 작업 트리(커밋 전). [← 목차](README.md) · 이전: [3. 열거와 매처](03-enumeration-and-matchers.md) · 다음: [5. 쓰기·복사·이동](05-write-operations.md)
>
> 선행: [1.5 `PhysicalPath`: 디스크에 닿을 때](01-paths.md#15-physicalpath-디스크에-닿을-때)

[`PhysicalIOProvider`](../../Runtime/IO/PhysicalIOProvider.cs#L19)는 실제 디스크 폴더 하나를 루트로 삼는 공급자입니다. 읽기·쓰기·심볼릭 링크를 모두 지원하고, `IPhysicalBackedIOProvider`라서 실제 경로도 알려 줍니다.

이 공급자의 핵심은 **샌드박스**입니다. `RuniPath`는 정규화되어 들어오지만 맨 앞에 `..`이 남을 수 있고([1.1절](01-paths.md#11-runipath의-정규화)), 디스크에 닿는 순간 운영체제가 그 `..`과 링크를 해석합니다. 그대로 두면 `"../../etc/passwd"`나 루트 안에 놓인 링크 하나로 루트 밖 파일에 닿습니다. 리소스 팩이나 모드처럼 남이 만든 폴더를 여는 공급자에게는 이것을 막는 장치가 필요합니다.

샌드박스가 지키는 계약은 `IIOProvider`/`IWritableIOProvider` **인터페이스**입니다. 모드와 스크립트도 이 인터페이스로만 접근하므로, 인터페이스만 써서는 루트를 벗어날 수 없어야 합니다. 그 아래 계층(`targetPath`, `GetPhysicalPath`)은 C#에서만 다룰 수 있고 쓰는 쪽이 책임집니다([4.6절](#46-샌드박스를-거치지-않는-길)).

- [4.1 생성과 정책](#41-생성과-정책)
- [4.2 모든 경로가 지나는 `ResolveFullPath`](#42-모든-경로가-지나는-resolvefullpath)
- [4.3 `ValidateSandboxPolicy`](#43-validatesandboxpolicy)
- [4.4 열거와 샌드박스](#44-열거와-샌드박스)
- [4.5 읽기·쓰기는 동기로 끝난다](#45-읽기쓰기는-동기로-끝난다)
- [4.6 샌드박스를 거치지 않는 길](#46-샌드박스를-거치지-않는-길)
- [4.7 일부러 막지 않는 것](#47-일부러-막지-않는-것)

## 4.1 생성과 정책

```csharp
// Runtime/IO/PhysicalIOProvider.cs
37  public PhysicalIOProvider(PhysicalPath targetPath, SandboxPolicy sandboxPolicy = SandboxPolicy.AllowInternalLinks | SandboxPolicy.AllowNonLinkReparsePoints)
        : this(targetPath, sandboxPolicy, ServiceRegistry.Get<IFinalPathResolverService>()) { }   // ① 서비스는 생성할 때 한 번만 조회
…
63  public bool isIndependent => false;            // ② 운영체제·다른 프로그램이 바꿀 수 있음
66  public bool isThreadSafe => true;              // ③ System.IO는 스레드 안전
69  public bool supportsSymbolicLink => true;
…
108 public bool IsSameTarget(IIOProvider other) => other is PhysicalIOProvider otherPhysical
        && targetPath == otherPhysical.targetPath && sandboxPolicy == otherPhysical.sandboxPolicy;   // ④ 정책까지 같아야 같은 대상
```

- ① [`IFinalPathResolverService`](../../Runtime/IO/IFinalPathResolverService.cs)는 생성 시점에 등록된 것을 공급자가 살아 있는 동안 씁니다. `Recreate`로 만든 공급자는 부모의 서비스를 물려받습니다. 서비스가 무엇을 하는지는 [4.3절](#43-validatesandboxpolicy)에 있습니다.
- ④ 같은 폴더라도 정책이 다르면 접근할 수 있는 파일 집합이 다르므로 다른 대상으로 봅니다.

정책 [`SandboxPolicy`](../../Runtime/IO/SandboxPolicy.cs)는 **플래그**입니다. 허용할 것만 골라 조합합니다.

| 플래그 | 값 | 허용하는 것 |
| --- | --- | --- |
| `BlockLinks` | `0` | 없음. 링크와 모든 재분석 지점을 거부합니다 |
| `AllowNonLinkReparsePoints` | `1` | 경로를 바꾸지 않는 재분석 지점(클라우드 파일 자리 표시자, WOF 압축 파일, 중복 제거 파일) |
| `AllowInternalLinks` | `2` | 최종 위치가 루트 안인 심볼릭 링크·정션 |
| `Unrestricted` | `4` | 모든 검사를 생략합니다. 다른 플래그는 무시합니다 |

기본값은 `AllowInternalLinks | AllowNonLinkReparsePoints`입니다. 루트 안에서 해결되는 링크는 그 폴더를 만든 사람의 책임으로 보고 허용하며, 리소스 팩·저장소·장치 위치가 모두 이 기본값을 씁니다. `Unrestricted`가 없으면 `..`으로 루트를 벗어나는 경로는 어떤 조합에서도 거부됩니다.

`Unrestricted`는 루트 자체가 신뢰할 수 있는 위치일 때 씁니다. 예를 들어 플레이어의 `Application.streamingAssetsPath`([7장](07-streaming-assets.md))와 에디터의 패키지 폴더가 그렇습니다.

## 4.2 모든 경로가 지나는 `ResolveFullPath`

`GetPhysicalPath`를 뺀 모든 멤버는 경로를 받자마자 [`ResolveFullPath`](../../Runtime/IO/PhysicalIOProvider.Sandbox.cs#L38)를 부릅니다. 존재 확인, 엔트리, 열거 시작점, 읽기, 쓰기, 삭제, 복사, 이동, 링크 생성 모두 같습니다.

```csharp
// Runtime/IO/PhysicalIOProvider.Sandbox.cs
38  string ResolveFullPath(RuniPath path)
    {
40      PhysicalPath fullPath = targetPath / path;     // ① PhysicalPath.Combine + NormalizePath: '..' 해석
41      ValidateSandboxPolicy(fullPath);               // ② 정책 검사, 위반이면 UnauthorizedAccessException
42      return fullPath.value;                         // ③ System.IO에 넘길 문자열
    }
```

① 여기서 맨 앞의 `..`이 해석되므로 ②는 **문자열로 해석이 끝난 경로**를 받습니다. `a/../b`처럼 루트 안에 머무는 `..`은 이미 `RuniPath`가 `b`로 정규화했습니다.

검사는 **경로를 사용하기 직전**에 합니다. 링크를 만들 때(`CreateSymbolicLink`)만 검사하면 안 됩니다. 상대 링크는 자기 위치 기준으로 해석되므로, 링크가 든 디렉터리를 옮기면 가리키는 곳이 바뀌기 때문입니다. 또 검사를 열기보다 먼저 하므로, 루트 밖 파일을 잘라 내거나 새로 만드는 부작용이 생기기 전에 막습니다.

같은 검사를 [`Recreate`](../../Runtime/IO/PhysicalIOProvider.cs#L89)도 거칩니다. 새 루트가 정책을 위반하면 `UnauthorizedAccessException`을 던지고, 통과하면 같은 정책과 서비스를 쓰는 새 공급자를 만듭니다. 새 루트 폴더가 없어도 됩니다.

Windows에서 다른 위치로 해석되는 이름([1.5절](01-paths.md#15-physicalpath-디스크에-닿을-때))은 `PhysicalPath.Combine`이 `ArgumentException`으로 거부합니다. 단, `DirectoryExists`·`FileExists`는 `false`, `GetEntry`는 `null`을 돌려줍니다. 그런 이름의 파일은 있을 수 없으므로 "없음"과 같기 때문입니다.

## 4.3 `ValidateSandboxPolicy`

판정은 **운영체제가 해석하는 것과 같은 최종 경로**로 합니다. 링크 대상 문자열을 링크 경로에 이어 붙이는 방식은 쓰지 않습니다. 앞쪽 링크가 경로 깊이를 속이면, 문자열로는 루트 안인데 실제로는 밖인 경로가 나오기 때문입니다.

```text
root/x/y/a -> ../..      (= root)
root/n/l   -> ../../o    (= root/../o, 루트 밖)

"x/y/a/n/l"을 문자열로 이으면 root/x/y/a/n + ../../o = root/x/y/o   → 안쪽처럼 보임
운영체제는 a를 root로 해석한 뒤 l을 따라감                         → root/../o
```

```csharp
// Runtime/IO/PhysicalIOProvider.Sandbox.cs
64  void ValidateSandboxPolicy(PhysicalPath fullPath)
    {
66      if ((sandboxPolicy & SandboxPolicy.Unrestricted) != 0)
            return;
69      if (!fullPath.TryGetRelativePath(targetPath, out RuniPath relativePath))
70          throw CreateSandboxException(fullPath, targetPath);            // ① 문자열로 루트 밖
72      string finalRootPath = GetFinalRootPath();                          // ② 루트의 최종 경로 (한 번만 계산)
…
78      if ((sandboxPolicy & SandboxPolicy.AllowNonLinkReparsePoints) != 0 && TryResolveWithService(fullPath.value, out string? serviceFinalPath))
        {
            finalPath = serviceFinalPath;                                   // ③ 서비스: 시스템 콜 고정 횟수
81          hasLink = !IsSamePath(finalPath, finalRootPath, relativePath.value);
            hasNonLinkReparsePoint = false;
        }
        else
85          finalPath = ResolveFinalPath(finalRootPath, relativePath.value, out hasLink, out hasNonLinkReparsePoint);   // ④ 직접 해석
87      if (hasNonLinkReparsePoint && (sandboxPolicy & SandboxPolicy.AllowNonLinkReparsePoints) == 0)
            throw CreateReparsePointException(fullPath);
89      if (hasLink && (sandboxPolicy & SandboxPolicy.AllowInternalLinks) == 0)
            throw CreateReparsePointException(fullPath);
91      if (!IsSameOrUnder(finalPath, finalRootPath))
            throw CreateSandboxException((PhysicalPath)finalPath, targetPath);   // ⑤ 실제로 루트 밖
    }
```

```mermaid
flowchart TD
    start["ResolveFullPath(path)<br/>fullPath = targetPath / path"] --> unr{"Unrestricted?"}
    unr -- 예 --> ok["통과"]
    unr -- 아니오 --> inside{"문자열로<br/>targetPath 아래?"}
    inside -- 아니오 --> deny1["UnauthorizedAccessException<br/>(루트 밖)"]
    inside -- 예 --> svc{"AllowNonLinkReparsePoints<br/>이고 서비스가 해석?"}
    svc -- 예 --> cmp["최종 경로 ≠ 루트 + 상대 경로<br/>이면 링크 있음"]
    svc -- 아니오 --> walk["직접 해석<br/>(이름 하나씩)"]
    cmp --> judge{"허용 안 된 링크·<br/>재분석 지점?"}
    walk --> judge
    judge -- 예 --> deny2["UnauthorizedAccessException<br/>(링크 차단)"]
    judge -- 아니오 --> under{"최종 경로가<br/>최종 루트 아래?"}
    under -- 아니오 --> deny1
    under -- 예 --> ok
```

- ① `TryGetRelativePath`는 [조각 경계 규칙](01-paths.md#13-상위상대-경로-판정)이라 `C:\Game2`가 `C:\Game`의 하위로 잘못 판정되지 않습니다.
- ② 루트나 그 조상이 링크여도(예: 저장소 폴더가 다른 디스크로 연결된 경우) 비교가 맞도록, 루트도 최종 경로로 바꿔 둡니다. 처음 검사할 때 한 번 계산하고, 여러 스레드가 같은 값을 넣을 뿐이라 잠그지 않습니다.
- ③ [`IFinalPathResolverService`](../../Runtime/IO/IFinalPathResolverService.cs)는 존재하는 경로의 최종 경로를 운영체제에 묻습니다. Linux는 `open(O_PATH)` + `/proc/self/fd` 읽기, Windows는 핸들을 열고 `GetFinalPathNameByHandle`로, 경로 깊이와 상관없이 시스템 콜 몇 번이면 끝납니다. 마지막 이름만 없으면 부모를 해석해 이름을 붙입니다. 없는 파일을 찾는 존재 확인이 흔하기 때문입니다.
- ③ 서비스는 최종 경로만 알려 주므로 "링크가 아닌 재분석 지점을 지났는지"는 알 수 없습니다. 그래서 `AllowNonLinkReparsePoints`가 없으면 ④를 씁니다.
- ④ [`ResolveFinalPath`](../../Runtime/IO/PhysicalIOProvider.Sandbox.cs#L190)는 링크가 없는 경로에서 시작해 이름을 하나씩 붙이며 `FileInfo.Attributes`로 확인합니다. 링크면 대상의 이름들을 남은 이름 앞에 넣고 계속하고(최대 40번), 없는 이름 아래는 링크일 수 없으므로 그대로 붙입니다. 서비스가 없는 플랫폼(Android, macOS 등)이나 서비스가 실패한 경우(부모까지 없는 경로, 대상이 없는 링크)도 이 해석을 씁니다.
- Windows는 링크 대상의 `..`을 문자열로 먼저 정리하고, POSIX는 이름 단위로 해석합니다. ④는 플랫폼마다 그 방식을 따릅니다.

> **알려진 한계:** Windows에서 입력에 8.3 짧은 이름(`PROGRA~1`)을 쓰면 서비스가 긴 이름으로 돌려주므로, `AllowInternalLinks`가 없는 정책에서는 링크로 오인해 거부합니다. 볼륨 GUID 경로로 연결된 마운트 지점은 루트 밖으로 판정됩니다.

## 4.4 열거와 샌드박스

[3장](03-enumeration-and-matchers.md)에서 본 열거는 시작 디렉터리를 검사한 뒤, 엔트리는 **자신이 재분석 지점일 때만** 다시 검사합니다. 루트 안을 가리키는 링크 디렉터리는 따라 들어가되, 한 번 열거하는 동안 **같은 최종 경로에는 한 번만** 들어갑니다.

```csharp
// Runtime/IO/PhysicalIOProvider.cs
165 public IUniTaskAsyncEnumerable<IOEntry> EnumerateEntries(RuniPath path, bool recursive, CancellationToken cancellationToken = default)
    {
        PhysicalPath fullPath = targetPath / path;
169     ValidateSandboxPolicy(fullPath);                                // ① 시작점은 호출 시점에 검사
174     if (!Directory.Exists(fullPath.value))
            throw new DirectoryNotFoundException(…);                    // ①' 없는 디렉터리도 호출 시점에
178     return EnumerateEntries(fullPath, recursive).EnumerateOnThreadPool();
    }
182 IEnumerable<IOEntry> EnumerateEntries(PhysicalPath fullPath, bool recursive)   // ② 반복기: 열거할 때마다 상태를 새로 시작
    {
185     HashSet<string>? visitedFinalPaths = null;
        var enumerable = new FileSystemEnumerable<IOEntry>(fullPath.value, (ref FileSystemEntry entry) =>
        {
            …
            return new IOEntry { path = entryPath, … };                 // ③ 루트 기준 경로로 되돌림
        },
        new EnumerationOptions
        {
213         RecurseSubdirectories = recursive,
214         IgnoreInaccessible = true,                                  // ④ 권한 없는 항목은 건너뜀
219         AttributesToSkip = 0                                        // ⑤ 숨김·시스템 항목도 반환
        })
        {
224         ShouldIncludePredicate = (ref FileSystemEntry entry) =>
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                    return true;
                try
                {
231                 ValidateSandboxPolicy((PhysicalPath)entry.ToFullPath());   // ⑥ 링크·재분석 지점만 검사
                    return true;
                }
234             catch (IOException e)
                {
238                 Debug.LogWarning(…);                                // ⑦ 해석할 수 없는 항목은 경고 후 건너뜀
                    return false;
                }
            },
242         ShouldRecursePredicate = (ref FileSystemEntry entry) =>
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                    return true;                                        // ⑧ 일반 폴더
    #if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
248             if (new FileInfo(entry.ToFullPath()).LinkTarget == null)
                    return true;                                        // ⑨ 링크가 아닌 재분석 지점 폴더
    #endif
                try
                {
257                 visitedFinalPaths ??= new HashSet<string>(pathComparer) { GetFinalPath(fullPath) };
258                 return visitedFinalPaths.Add(GetFinalPath((PhysicalPath)entry.ToFullPath()));   // ⑩ 처음 보는 최종 경로만
                }
260             catch (IOException) { return false; }
            }
        };
        …
    }
```

- ① 시작점 검사는 열거를 시작하기 전에 해서, 위반이면 `EnumerateEntries`를 부른 시점에 바로 예외가 납니다.
- ①' 반복기 본문은 스레드 풀에서 열거를 시작할 때 실행되므로, 없는 디렉터리라도 예외가 나기까지 메인 스레드로 돌아오는 프레임을 기다리게 됩니다. 리소스 팩처럼 없는 폴더를 많이 열거하는 쪽이 이 대기로 크게 느려지므로, 시작 디렉터리가 있는지는 호출 시점에 확인합니다.
- ② `EnumerateOnThreadPool`은 열거할 때마다 `GetEnumerator`를 부르므로, 반복기로 만들어 방문 집합이 열거마다 새로 시작되게 했습니다.
- ③ 열거가 돌려주는 물리 경로를 루트 기준 `RuniPath`로 바꿉니다. 열거가 돌려준 대소문자가 그대로 남습니다([1.5절](01-paths.md#15-physicalpath-디스크에-닿을-때)). 링크 너머의 항목은 `link/file` 같은 경로로 나오며, 그 경로로 실제로 열 수 있습니다.
- ⑤ 숨길지는 사용하는 쪽이 정합니다(예: 에디터의 팩 브라우저는 `.meta`를 직접 거릅니다).
- ⑥ 시작점은 ①에서 검사했고, 따라 들어간 링크도 그 링크 항목을 ⑥에서 검사했으므로 일반 항목은 시스템 콜 없이 통과합니다.
- ⑦ 순환 링크처럼 해석할 수 없는 항목(`IOException`)은 열거 전체를 끝내지 않고, 경고를 남긴 뒤 없는 것으로 칩니다. 링크를 해결하는 단일 경로 연산과 달리, 열거는 항목 하나의 문제로 나머지 결과까지 잃을 이유가 없기 때문입니다.
- ⑧⑨ 일반 폴더와, 경로를 바꾸지 않는 재분석 지점 폴더(클라우드 자리 표시자 등)는 그냥 들어갑니다. Windows 밖에는 링크가 아닌 재분석 지점이 없으므로 ⑨는 Windows에서만 컴파일됩니다.
- ⑩ .NET의 재귀 열거는 링크 디렉터리 안으로도 들어갑니다. 그대로 두면 `a -> ..` 같은 순환에서 끝없이 들어가고, 순환 링크가 둘이면 가지가 기하급수로 늘어납니다. 그래서 시작 디렉터리와 이미 따라 들어간 링크 대상의 최종 경로([4.3절](#43-validatesandboxpolicy)의 해석)를 기억하고, 처음 보는 대상일 때만 들어갑니다. 실제로 있는 폴더의 최종 경로는 유한하므로 열거는 반드시 끝납니다. .NET은 재귀 여부를 포함 여부보다 먼저 정하지만, 정책을 위반한 링크는 ⑥이 예외로 열거를 끝내므로 대기열에 들어간 그 안은 열거되지 않습니다.

최종 경로는 서비스가 있으면 운영체제가 정한 경로라 같은 폴더가 늘 같은 문자열로 나옵니다. 직접 해석(Android, macOS)에서는 대소문자만 다른 표기가 다른 경로로 셀 수 있지만, 그때도 같은 폴더를 몇 번 더 열거할 뿐 끝나는 것은 같습니다. 링크가 일반 열거로 이미 지나간 폴더를 가리키면 같은 내용이 링크 경로로 한 번 더 나옵니다. 그것은 링크를 만든 쪽의 구조입니다.

**허용되지 않는 링크를 만나면 숨기지 않고 예외로 알리는 것이 이 공급자의 계약입니다.** 정책 위반(`UnauthorizedAccessException`)을 조용히 건너뛰면 호출자는 파일이 빠졌다는 사실을 모릅니다. ⑦에서 건너뛰는 것은 정책 위반이 아니라 해석할 수 없는 항목뿐입니다.

> **관찰된 동작:** ⑥의 정책 위반 예외는 열거 전체를 끝냅니다. 허용되지 않는 링크가 하나라도 있으면 그 앞까지만 결과가 나오고 열거가 예외로 중단됩니다. 반면 ④ 권한 없는 항목과 ⑦ 해석할 수 없는 항목은 건너뜁니다(⑦만 경고를 남깁니다). 이 공급자는 `supportsSymbolicLink`가 정책과 무관하게 `true`라서([#L69](../../Runtime/IO/PhysicalIOProvider.cs#L69)), `AllowInternalLinks`가 없는 공급자로 링크를 만들면 그 링크가 있는 폴더를 열거할 수 없게 됩니다.

## 4.5 읽기·쓰기는 동기로 끝난다

```csharp
// Runtime/IO/PhysicalIOProvider.cs
274 // 비동기 파일 API는 스레드 풀을 거쳐, 메인 스레드에서 기다리면 호출마다 다음 업데이트까지 미뤄집니다.
275 // 로컬 파일 하나를 읽고 쓰는 일은 그보다 훨씬 빠르므로 바로 처리합니다.
278 public FileStream OpenRead(RuniPath path) => File.OpenRead(ResolveFullPath(path));
279 UniTask<Stream> IIOProvider.OpenRead(RuniPath path, CancellationToken cancellationToken) => UniTask.FromResult<Stream>(OpenRead(path));
…
286 public UniTask<string> ReadAllText(RuniPath path, CancellationToken cancellationToken = default) =>
        UniTask.FromResult(File.ReadAllText(ResolveFullPath(path)));
```

시그니처는 `UniTask`지만 실제 작업은 호출 스레드에서 바로 끝나고 완료된 태스크를 돌려줍니다. 주석이 설명하듯, UniTask에서 진짜 비동기 파일 API를 메인 스레드에서 기다리면 결과를 받기까지 최소 한 프레임이 걸립니다. 작은 파일 수백 개를 읽는 리소스 로딩에서는 디스크 시간보다 그 대기가 훨씬 깁니다.

- 이 때문에 이 공급자의 읽기·쓰기는 **취소 토큰을 보지 않습니다.**
- 공개 동기 오버로드(`OpenRead`, `OpenWrite`, `CreateFile`이 `FileStream`을 돌려줌)는 공급자 타입을 알고 있는 호출자가 바로 쓸 수 있게 둔 것입니다.
- 열거만은 스레드 풀로 보냅니다([3.3절](03-enumeration-and-matchers.md#33-enumerateonthreadpool-스레드-풀에서-열거하기)). 171~172행 주석에 따르면 OneDrive처럼 실제 장치에 마운트되지 않은 폴더에서 메인 스레드 열거가 끊김을 만들었기 때문입니다.

존재 확인과 엔트리도 동기입니다. `DirectoryExists`/`FileExists`는 `Directory.Exists`/`File.Exists`이고([#L111](../../Runtime/IO/PhysicalIOProvider.cs#L111)), [`GetEntry`](../../Runtime/IO/PhysicalIOProvider.cs#L118)는 `FileInfo`를 먼저 보고 없으면 `DirectoryInfo`를 봅니다. 쓰기·삭제·복사·이동은 `File.*`/`Directory.*`를 그대로 부릅니다. 그 차이는 [5장](05-write-operations.md)에 있습니다.

## 4.6 샌드박스를 거치지 않는 길

[`GetPhysicalPath`](../../Runtime/IO/PhysicalIOProvider.cs#L105)는 `targetPath.Combine(path)`만 하고 정책을 적용하지 않습니다. XML 주석에 명시된 계약입니다.

```csharp
// Runtime/IO/PhysicalIOProvider.cs
105 public PhysicalPath GetPhysicalPath(RuniPath path) => targetPath.Combine(path);
```

`targetPath`가 공개되어 있으므로, 공급자를 직접 쥔 C# 코드는 어차피 `System.IO`로 루트 밖을 읽을 수 있습니다. 여기에 검사를 넣어도 막아지는 것이 없으므로, 경로를 받은 쪽이 책임을 집니다. 이 경로를 외부 API에 넘기는 코드는 `..`이나 링크가 루트 밖으로 나갈 수 있다는 점을 알고 써야 합니다. 예를 들어 FMOD 사운드는 성능을 위해 이 경로로 직접 파일을 열며, 그 위험을 받아들인 것입니다. 현재 이 경로를 쓰는 곳은 [11장](11-consumers.md)에 있습니다.

## 4.7 일부러 막지 않는 것

- **하드 링크.** 하드 링크는 일반 파일과 구별할 수 없고, 다른 이름이 어디 있는지도 알 수 없습니다. 쓰기는 덮어쓰기라서([5장](05-write-operations.md)) 하드 링크로 연결된 다른 이름에도 반영되며, 이것은 하드 링크를 쓰려는 개발자를 위한 계약입니다. 배포물로 루트 밖과 이어진 하드 링크가 생기는 길은 압축 해제기뿐이므로, 그 방어는 해제기의 몫입니다.
- **검사와 사용 사이의 경쟁(TOCTOU).** 검사를 통과한 뒤 실제로 열기 전에 다른 스레드나 프로세스가 링크를 바꾸는 경우는 막지 않습니다.
- **`GetPhysicalPath`와 `targetPath`.** [4.6절](#46-샌드박스를-거치지-않는-길)처럼 사용 책임입니다.
