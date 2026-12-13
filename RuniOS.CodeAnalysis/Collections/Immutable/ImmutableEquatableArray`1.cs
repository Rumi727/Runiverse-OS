using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Collections.Immutable;

public readonly struct ImmutableEquatableArray<T>(ImmutableArray<T> array) : IReadOnlyList<T>, IEquatable<ImmutableEquatableArray<T>>
{
    readonly ImmutableArray<T> _array = array;
    public ImmutableArray<T> array => _array.IsDefault ? ImmutableArray<T>.Empty : _array;

    public T this[int index] => array[index];

    public int length => array.Length;
    int IReadOnlyCollection<T>.Count => array.Length;

    public bool isEmpty => array.IsEmpty;

    public ref readonly T ItemRef(int index) => ref array.ItemRef(index);

    public ImmutableArray<T>.Enumerator GetEnumerator() => array.GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)array).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)array).GetEnumerator();

    public bool Equals(ImmutableEquatableArray<T> other)
    {
        if (length != other.length)
            return false;

        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        for (int i = 0; i < length; i++)
        {
            if (!comparer.Equals(array[i], other.array[i]))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ImmutableEquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        // netstandard2.0에는 System.HashCode가 없고, 컴파일러는 분석기 DLL만 로드하므로 별도 패키지에 의존할 수 없습니다.
        int hashCode = 0;
        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        foreach (T item in array)
            hashCode = unchecked((hashCode * 31) + comparer.GetHashCode(item));

        return hashCode;
    }

    public static bool operator ==(ImmutableEquatableArray<T> left, ImmutableEquatableArray<T> right) => left.Equals(right);
    public static bool operator !=(ImmutableEquatableArray<T> left, ImmutableEquatableArray<T> right) => !left.Equals(right);

    public static implicit operator ImmutableEquatableArray<T>(ImmutableArray<T> array) => new(array);
    public static implicit operator ImmutableArray<T>(ImmutableEquatableArray<T> array) => array.array;
}