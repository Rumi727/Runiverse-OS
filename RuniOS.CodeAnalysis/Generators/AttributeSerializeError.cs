using Microsoft.CodeAnalysis;

namespace RuniOS.CodeAnalysis.Generators;

/// <summary>
/// Describes why an attribute application could not be written as a C# expression.<br/>
/// 특성 적용을 C# 식으로 쓸 수 없는 이유를 설명합니다.
/// </summary>
/// <param name="inaccessibleSymbol">
/// The symbol that generated code cannot access, or <see langword="null"/> when accessibility is not the cause.<br/>
/// 생성 코드에서 접근할 수 없는 심볼이며, 접근성이 원인이 아니면 <see langword="null"/>입니다.
/// </param>
/// <param name="argumentName">
/// The name of the argument that caused the error.<br/>
/// 오류를 일으킨 인수의 이름입니다.
/// </param>
/// <param name="unwritableType">
/// The type in the argument that has no usable C# syntax.<br/>
/// 인수에 있는 타입 중 쓸 수 있는 C# 구문이 없는 타입입니다.
/// </param>
public readonly record struct AttributeSerializeError(ISymbol? inaccessibleSymbol, string? argumentName = null, ITypeSymbol? unwritableType = null)
{
    /// <summary>
    /// Gets whether the source attribute itself is invalid, in which case the compiler already reports the cause.<br/>
    /// 원본 특성 자체가 잘못되어 컴파일러가 이미 원인을 보고하는지 여부를 가져옵니다.
    /// </summary>
    public bool isSourceError => inaccessibleSymbol == null && unwritableType == null;
}
