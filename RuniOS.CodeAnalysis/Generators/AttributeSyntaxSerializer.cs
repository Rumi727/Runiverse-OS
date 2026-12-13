using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace RuniOS.CodeAnalysis.Generators;

public static class AttributeSyntaxSerializer
{
    /// <summary>
    /// Writes an attribute application as an object creation expression that creates an equal instance.<br/>
    /// 특성 적용을 같은 값의 인스턴스를 만드는 객체 생성 식으로 씁니다.
    /// </summary>
    public static bool TrySyntaxSerialize(this AttributeData attribute, Compilation compilation, out string result, out AttributeSerializeError error)
    {
        result = string.Empty;
        error = default;

        if (attribute.AttributeClass is not { } attributeType || attribute.AttributeConstructor is not { } constructor)
            return false;

        if (compilation.FindInaccessibleType(attributeType) is { } inaccessibleType)
        {
            error = new AttributeSerializeError(inaccessibleType);
            return false;
        }

        if (!compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly))
        {
            error = new AttributeSerializeError(constructor);
            return false;
        }

        if (!attributeType.TrySyntaxSerialize(out string attributeTypeSyntax).isSuccess)
        {
            error = new AttributeSerializeError(null, unwritableType: attributeType);
            return false;
        }

        StringBuilder builder = new StringBuilder();
        builder.Append("new ").Append(attributeTypeSyntax).Append('(');

        ImmutableArray<TypedConstant> constructorArguments = attribute.ConstructorArguments;
        for (int i = 0; i < constructorArguments.Length; i++)
        {
            if (i != 0)
                builder.Append(", ");

            IParameterSymbol parameter = constructor.Parameters[i];
            if (!TryRenderConstant(builder, constructorArguments[i], parameter.Type, parameter.Name, compilation, out error))
                return false;
        }

        builder.Append(')');

        ImmutableArray<KeyValuePair<string, TypedConstant>> namedArguments = attribute.NamedArguments;
        if (!namedArguments.IsEmpty)
        {
            builder.Append(" { ");

            for (int i = 0; i < namedArguments.Length; i++)
            {
                if (i != 0)
                    builder.Append(", ");

                string name = namedArguments[i].Key;
                builder.Append(GeneratorUtils.EscapeIdentifier(name)).Append(" = ");

                // 이름 있는 인수는 멤버가 하나로 정해져 있어 선언된 타입으로 캐스트하지 않아도 같은 값이 됩니다.
                if (!TryRenderConstant(builder, namedArguments[i].Value, null, name, compilation, out error))
                    return false;
            }

            builder.Append(" }");
        }

        result = builder.ToString();
        return true;
    }

    static bool TryRenderConstant(StringBuilder builder, TypedConstant constant, ITypeSymbol? targetType, string argumentName, Compilation compilation, out AttributeSerializeError error)
    {
        error = default;
        if (constant.Kind == TypedConstantKind.Error || constant.Type is not { } type)
            return false;

        if (!TryGetTypeSyntax(type, argumentName, compilation, out string typeSyntax, out error))
            return false;

        if (constant.IsNull)
        {
            // 오버로드가 여러 개여도 원본과 같은 생성자가 선택되도록 타입을 밝힙니다.
            builder.Append("default(").Append(typeSyntax).Append(")!");
            return true;
        }

        // object 매개 변수에 준 값은 원래 타입으로 쓰면 다른 오버로드가 선택될 수 있습니다.
        if (targetType?.SpecialType == SpecialType.System_Object && type.SpecialType != SpecialType.System_Object)
            builder.Append("(object)");

        switch (constant.Kind)
        {
            case TypedConstantKind.Type:
            {
                if (!TryGetTypeSyntax((ITypeSymbol)constant.Value!, argumentName, compilation, out string valueSyntax, out error))
                    return false;

                builder.Append("typeof(").Append(valueSyntax).Append(')');
                return true;
            }
            case TypedConstantKind.Enum:
            {
                builder.Append('(').Append(typeSyntax).Append(")(");
                RenderPrimitive(builder, constant.Value!);
                builder.Append(')');
                return true;
            }
            case TypedConstantKind.Array:
            {
                ITypeSymbol elementType = ((IArrayTypeSymbol)type).ElementType;
                builder.Append("new ").Append(typeSyntax).Append(" { ");

                ImmutableArray<TypedConstant> values = constant.Values;
                for (int i = 0; i < values.Length; i++)
                {
                    if (i != 0)
                        builder.Append(", ");
                    if (!TryRenderConstant(builder, values[i], elementType, argumentName, compilation, out error))
                        return false;
                }

                builder.Append(" }");
                return true;
            }
            default:
            {
                RenderPrimitive(builder, constant.Value!);
                return true;
            }
        }
    }

    static bool TryGetTypeSyntax(ITypeSymbol type, string argumentName, Compilation compilation, out string syntax, out AttributeSerializeError error)
    {
        syntax = string.Empty;

        if (compilation.FindInaccessibleType(type) is { } inaccessibleType)
        {
            error = new AttributeSerializeError(inaccessibleType, argumentName);
            return false;
        }

        if (!type.WithNullableAnnotation(NullableAnnotation.None).TrySyntaxSerialize(out syntax).isSuccess)
        {
            error = new AttributeSerializeError(null, argumentName, type);
            return false;
        }

        error = default;
        return true;
    }

    static void RenderPrimitive(StringBuilder builder, object value)
    {
        switch (value)
        {
            case bool boolValue:
                builder.Append(boolValue ? "true" : "false");
                break;
            case char charValue:
                builder.Append(SymbolDisplay.FormatLiteral(charValue, true));
                break;
            case string stringValue:
                builder.Append(SymbolDisplay.FormatLiteral(stringValue, true));
                break;
            case float.NaN:
                builder.Append("float.NaN");
                break;
            case float.PositiveInfinity:
                builder.Append("float.PositiveInfinity");
                break;
            case float.NegativeInfinity:
                builder.Append("float.NegativeInfinity");
                break;
            case float floatValue:
                builder.Append(floatValue.ToString("R", CultureInfo.InvariantCulture)).Append('F');
                break;
            case double.NaN:
                builder.Append("double.NaN");
                break;
            case double.PositiveInfinity:
                builder.Append("double.PositiveInfinity");
                break;
            case double.NegativeInfinity:
                builder.Append("double.NegativeInfinity");
                break;
            case double doubleValue:
                builder.Append(doubleValue.ToString("R", CultureInfo.InvariantCulture)).Append('D');
                break;
            case sbyte sbyteValue:
                builder.Append("(sbyte)(").Append(sbyteValue.ToString(CultureInfo.InvariantCulture)).Append(')');
                break;
            case byte byteValue:
                builder.Append("(byte)").Append(byteValue.ToString(CultureInfo.InvariantCulture));
                break;
            case short shortValue:
                builder.Append("(short)(").Append(shortValue.ToString(CultureInfo.InvariantCulture)).Append(')');
                break;
            case ushort ushortValue:
                builder.Append("(ushort)").Append(ushortValue.ToString(CultureInfo.InvariantCulture));
                break;
            case uint uintValue:
                builder.Append(uintValue.ToString(CultureInfo.InvariantCulture)).Append('U');
                break;
            case long longValue:
                builder.Append(longValue.ToString(CultureInfo.InvariantCulture)).Append('L');
                break;
            case ulong ulongValue:
                builder.Append(ulongValue.ToString(CultureInfo.InvariantCulture)).Append("UL");
                break;
            default:
                builder.Append(((int)value).ToString(CultureInfo.InvariantCulture));
                break;
        }
    }
}
