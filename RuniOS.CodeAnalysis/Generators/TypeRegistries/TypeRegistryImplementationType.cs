using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Diagnostics;
using System;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

static class TypeRegistryImplementationType
{
    /// <summary>
    /// Gets the syntax of an implementation type, or reports why generated code cannot use the type.<br/>
    /// 구현 타입의 구문을 가져오거나, 생성 코드가 타입을 쓸 수 없는 이유를 보고합니다.
    /// </summary>
    public static bool TryGetSyntax(INamedTypeSymbol type, Compilation compilation, Action<Diagnostic>? report, out string syntax)
    {
        if (compilation.FindInaccessibleType(type) is { } inaccessibleType)
        {
            syntax = string.Empty;
            report?.Invoke(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.inaccessibleSymbol, type.GetSourceLocation(), compilation, inaccessibleType, type));
            return false;
        }

        SerializeErrorResults errors = type.GetImplementationTypeSyntax(out syntax);
        if (errors.isSuccess)
            return true;

        if (report != null)
        {
            for (int i = 0; i < errors.count; i++)
                report.Invoke(SerializerDiagnostics.Create(errors[i], type.GetSourceLocation()));
        }

        return false;
    }
}
