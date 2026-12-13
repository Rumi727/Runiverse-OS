namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Provides the names of the generated initialization classes.<br/>
/// 생성되는 초기화 클래스의 이름을 제공합니다.
/// </summary>
static class TypeRegistryInitialization
{
    public const string nameSpace = "RuniOS.Reflection.Generated";

    public static string GetTypeName(string registryName) => $"__Runi{registryName}Initialization";
}
