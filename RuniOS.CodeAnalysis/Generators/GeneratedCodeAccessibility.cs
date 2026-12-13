using Microsoft.CodeAnalysis;

namespace RuniOS.CodeAnalysis.Generators;

public static class GeneratedCodeAccessibility
{
    /// <summary>
    /// Finds the first type in a type expression that generated code of the compilation cannot use.<br/>
    /// 타입 식에서 컴파일의 생성 코드가 쓸 수 없는 첫 번째 타입을 찾습니다.
    /// </summary>
    /// <returns>
    /// The unusable type, or <see langword="null"/> when the whole expression is usable.<br/>
    /// 쓸 수 없는 타입이며, 전체를 쓸 수 있으면 <see langword="null"/>입니다.
    /// </returns>
    public static ITypeSymbol? FindInaccessibleType(this Compilation compilation, ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol arrayType:
                return compilation.FindInaccessibleType(arrayType.ElementType);
            case IPointerTypeSymbol pointerType:
                return compilation.FindInaccessibleType(pointerType.PointedAtType);
            case INamedTypeSymbol namedType:
            {
                if (namedType.ContainingType != null && compilation.FindInaccessibleType(namedType.ContainingType) is { } inaccessibleContainingType)
                    return inaccessibleContainingType;

                if (!namedType.IsUnboundGenericType)
                {
                    foreach (ITypeSymbol typeArgument in namedType.TypeArguments)
                    {
                        if (compilation.FindInaccessibleType(typeArgument) is { } inaccessibleTypeArgument)
                            return inaccessibleTypeArgument;
                    }
                }

                // file 타입은 접근 한정자로는 internal이지만 생성된 다른 파일에서는 쓸 수 없습니다.
                return namedType.IsFileLocal || !compilation.IsSymbolAccessibleWithin(namedType, compilation.Assembly) ? namedType : null;
            }
            default:
                return null;
        }
    }
}
