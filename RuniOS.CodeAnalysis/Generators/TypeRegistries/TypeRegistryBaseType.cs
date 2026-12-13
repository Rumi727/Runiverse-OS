using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Diagnostics;
using System;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

static class TypeRegistryBaseType
{
    /// <summary>
    /// Gets the syntax of a base type used inside the generated property implementation.<br/>
    /// 생성되는 속성 구현 안에서 쓸 기본 타입의 구문을 가져옵니다.
    /// </summary>
    public static bool TryGetSyntax(IPropertySymbol property, ITypeSymbol baseType, Compilation compilation, Action<Diagnostic>? report, out string syntax)
    {
        // 참조 어셈블리의 속성은 이미 구현되어 있어 구문을 쓰지 않으므로 접근할 수 없어도 됩니다.
        bool isSource = !property.DeclaringSyntaxReferences.IsEmpty;

        // 구현은 소유 타입 안에 생성되므로 마커가 쓸 수 있었던 타입은 모두 접근할 수 있습니다. file 타입만 다른 파일에서 쓸 수 없습니다.
        if (isSource && FindFileLocalType(baseType) is { } fileLocalType)
        {
            syntax = string.Empty;
            report?.Invoke(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.inaccessibleSymbol, property.GetSourceLocation(), compilation, fileLocalType, property.Name));
            return false;
        }

        SerializeErrorResults errors = baseType.TrySyntaxSerialize(out syntax);
        if (errors.isSuccess || !isSource)
            return true;

        if (report != null)
        {
            for (int i = 0; i < errors.count; i++)
                report.Invoke(SerializerDiagnostics.Create(errors[i], property.GetSourceLocation()));
        }

        return false;
    }

    static ITypeSymbol? FindFileLocalType(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol arrayType)
            return FindFileLocalType(arrayType.ElementType);

        for (INamedTypeSymbol? current = type as INamedTypeSymbol; current != null; current = current.ContainingType)
        {
            if (current.IsFileLocal)
                return current;
            if (current.IsUnboundGenericType)
                continue;

            foreach (ITypeSymbol typeArgument in current.TypeArguments)
            {
                if (FindFileLocalType(typeArgument) is { } fileLocalType)
                    return fileLocalType;
            }
        }

        return null;
    }
}
