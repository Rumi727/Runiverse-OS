#nullable enable
#if UNITY_EDITOR
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Linq;
using RuniOS.IO;
using System;
using System.IO;
using UnityEditor;
using Debug = UnityEngine.Debug;

/// <summary>
/// PhysicalIOProvider의 샌드박스가 링크를 다루는 방식을 임시 폴더에서 직접 돌려 봅니다.
/// 결과는 콘솔에 시나리오마다 한 줄씩 찍고, 끝나면 임시 폴더를 지웁니다.
/// </summary>
static class SandboxScenarioTest
{
    // 루트의 부모까지 임시 폴더 안에 두어, 루트 밖으로 새어 나간 쓰기도 이 폴더 안에서 확인합니다.
    static readonly string testFolder = Path.Combine(Path.GetTempPath(), "RuniOS Sandbox Scenario Test");
    static readonly string rootFolder = Path.Combine(testFolder, "root");

    static int passed;
    static int failed;

    [MenuItem("RuniOS/Tests/Sandbox Scenario Test")]
    static void Run() => RunAsync().Forget();

    static async UniTaskVoid RunAsync()
    {
        passed = 0;
        failed = 0;

        if (Directory.Exists(testFolder))
            Directory.Delete(testFolder, true);
        Directory.CreateDirectory(rootFolder);

        try
        {
            await Escape();
            await InternalLink();
            await BlockLinks();
            await Enumeration();
            MissingDirectory();
        }
        catch (Exception e)
        {
            Fail("예상하지 못한 예외로 중단", e.ToString());
        }
        finally
        {
            Directory.Delete(testFolder, true);
        }

        string summary = $"[Sandbox] 통과 {passed}, 실패 {failed}";
        if (failed == 0)
            Debug.Log(summary);
        else
            Debug.LogError(summary);
    }

    static IWritableIOProvider CreateProvider(SandboxPolicy policy) => new PhysicalIOProvider((PhysicalPath)rootFolder, policy);
    static IWritableIOProvider CreateProvider() => new PhysicalIOProvider((PhysicalPath)rootFolder);

    // 상대 링크는 디렉터리를 옮기면 가리키는 곳이 바뀝니다. 그걸 이용해 루트 밖에 쓰려는 시나리오입니다.
    static async UniTask Escape()
    {
        IWritableIOProvider provider = CreateProvider();

        await provider.CreateDirectory((RuniPath)"m/n");
        await provider.CreateSymbolicLink((RuniPath)"m/n/l", (RuniPath)"o", true);  // m/n/l -> ../../o
        await provider.MoveDirectory((RuniPath)"m/n", (RuniPath)"n");                // n/l -> ../../o, 이제 루트 밖
        await provider.CreateDirectory((RuniPath)"x/y");
        await provider.CreateSymbolicLink((RuniPath)"x/y/a", RuniPath.empty, true);    // x/y/a -> ../.. (루트)
        Directory.CreateDirectory(Path.Combine(testFolder, "o"));

        string outsideFile = Path.Combine(testFolder, "o", "escaped.txt");
        await ExpectThrows<UnauthorizedAccessException>("루트 밖으로 빠져나가는 쓰기가 막힘", () => provider.WriteAllText((RuniPath)"x/y/a/n/l/escaped.txt", "escaped"));
        Check("루트 밖에 파일이 생기지 않음", !File.Exists(outsideFile));

        // Unrestricted는 모든 검사를 생략하므로 같은 경로로 쓸 수 있어야 합니다.
        IWritableIOProvider unrestricted = CreateProvider(SandboxPolicy.Unrestricted);
        await unrestricted.WriteAllText((RuniPath)"x/y/a/n/l/escaped.txt", "escaped");
        Check("Unrestricted는 같은 경로로 쓸 수 있음", File.Exists(outsideFile));
    }

    static async UniTask InternalLink()
    {
        IWritableIOProvider provider = CreateProvider();

        await provider.CreateDirectory((RuniPath)"real");
        await provider.WriteAllText((RuniPath)"real/a.txt", "hello");
        await provider.CreateSymbolicLink((RuniPath)"link", (RuniPath)"real", true);

        Check("루트 안 링크로 읽기", await provider.ReadAllText((RuniPath)"link/a.txt") == "hello");

        await provider.WriteAllText((RuniPath)"link/b.txt", "world");
        Check("루트 안 링크로 쓰기", File.Exists(Path.Combine(rootFolder, "real", "b.txt")));
    }

    static async UniTask BlockLinks()
    {
        IWritableIOProvider provider = CreateProvider(SandboxPolicy.BlockLinks);
        await ExpectThrows<UnauthorizedAccessException>("BlockLinks는 루트 안 링크도 막음", async () => await provider.ReadAllText((RuniPath)"link/a.txt"));

        provider = CreateProvider(SandboxPolicy.AllowNonLinkReparsePoints);
        await ExpectThrows<UnauthorizedAccessException>("AllowNonLinkReparsePoints만으로는 링크를 막음", async () => await provider.ReadAllText((RuniPath)"link/a.txt"));

        provider = CreateProvider(SandboxPolicy.BlockLinks);
        Check("BlockLinks도 링크 없는 경로는 읽음", await provider.ReadAllText((RuniPath)"real/a.txt") == "hello");
    }

    static async UniTask Enumeration()
    {
        // 루트를 가리키는 링크와 서로를 가리키는 링크를 두고, 재귀 열거가 끝나는지 봅니다.
        // 앞의 시나리오가 남긴 루트 밖 링크(n/l)는 열거를 예외로 끝내므로 먼저 지웁니다.
        File.Delete(Path.Combine(rootFolder, "n", "l"));
        Directory.CreateDirectory(Path.Combine(rootFolder, "cycle"));
        Directory.CreateSymbolicLink(Path.Combine(rootFolder, "cycle", "up"), "..");
        File.CreateSymbolicLink(Path.Combine(rootFolder, "loop1"), "loop2");
        File.CreateSymbolicLink(Path.Combine(rootFolder, "loop2"), "loop1");

        IWritableIOProvider provider = CreateProvider();
        var entries = await provider.EnumerateEntries(RuniPath.empty, true).ToListAsync();

        Check("순환 링크가 있어도 재귀 열거가 끝남", true);
        Check("링크 너머 파일이 링크 경로로 나옴", entries.Exists(x => x.path == "link/a.txt"));
        Check("해석할 수 없는 순환 링크는 결과에서 빠짐 (경고 2개가 찍혀야 함)", !entries.Exists(x => x.path == "loop1" || x.path == "loop2"));

        Directory.CreateSymbolicLink(Path.Combine(rootFolder, "out"), testFolder);
        await ExpectThrows<UnauthorizedAccessException>("루트 밖 링크가 있으면 열거가 예외로 끝남", async () => await provider.EnumerateEntries(RuniPath.empty, true).ToListAsync());
    }

    static void MissingDirectory()
    {
        IWritableIOProvider provider = CreateProvider();
        try
        {
            provider.EnumerateEntries((RuniPath)"nothing", true);
            Fail("없는 디렉터리 열거는 호출 시점에 예외", "예외가 나지 않음");
        }
        catch (DirectoryNotFoundException)
        {
            Pass("없는 디렉터리 열거는 호출 시점에 예외");
        }
    }

    static async UniTask ExpectThrows<TException>(string name, Func<UniTask> action) where TException : Exception
    {
        try
        {
            await action();
            Fail(name, "예외가 나지 않음");
        }
        catch (TException)
        {
            Pass(name);
        }
        catch (Exception e)
        {
            Fail(name, $"{typeof(TException).Name} 대신 {e.GetType().Name}: {e.Message}");
        }
    }

    static void Check(string name, bool condition)
    {
        if (condition)
            Pass(name);
        else
            Fail(name, "조건이 거짓");
    }

    static void Pass(string name)
    {
        passed++;
        Debug.Log($"[Sandbox] 통과: {name}");
    }

    static void Fail(string name, string reason)
    {
        failed++;
        Debug.LogError($"[Sandbox] 실패: {name} - {reason}");
    }
}
#endif
