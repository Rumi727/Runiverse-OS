#nullable enable
using Newtonsoft.Json;
using RuniOS.Json.Converters.IO;
using RuniOS.Spans;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;

namespace RuniOS.IO
{
    /// <summary>
    /// Represents a normalized logical path used by the framework.<br/>
    /// Normalization drops empty and <c>.</c> segments and resolves <c>..</c> segments, so the same location always has the same text.<br/>
    /// A <c>..</c> segment with no name left to remove stays at the start and means the path points outside its root.
    /// <br/><br/>
    /// 프레임워크에서 사용하는 정규화된 논리 경로를 나타냅니다.<br/>
    /// 정규화 과정에서 빈 세그먼트와 <c>.</c> 세그먼트를 제거하고 <c>..</c> 세그먼트를 해석하므로, 같은 위치는 항상 같은 문자열이 됩니다.<br/>
    /// 지울 이름이 남아 있지 않은 <c>..</c> 세그먼트는 맨 앞에 남으며, 그 경로가 루트 바깥을 가리킨다는 뜻입니다.
    /// </summary>
    [Serializable]
    [JsonConverter(typeof(RuniPathConverter))]
    public struct RuniPath : IEquatable<RuniPath>, ISerializationCallbackReceiver
    {
        /// <summary>
        /// The normalized directory separator character used by <see cref="RuniPath"/>.<br/>
        /// <see cref="RuniPath"/>가 정규화된 경로에 사용하는 디렉터리 구분 문자를 나타냅니다.
        /// </summary>
        public const char directorySeparatorChar = '/';

        /// <summary>
        /// The empty <see cref="RuniPath"/> value.<br/>
        /// 빈 <see cref="RuniPath"/> 값을 나타냅니다.
        /// </summary>
        public static readonly RuniPath empty = new RuniPath();



        /// <summary>
        /// Gets or sets the normalized string value of this path.<br/>
        /// Assigned values are normalized through <see cref="NormalizePath(string)"/>.
        /// <br/><br/>
        /// 이 경로의 정규화된 문자열 값을 가져오거나 설정합니다.<br/>
        /// 설정된 값은 <see cref="NormalizePath(string)"/>를 통해 정규화됩니다.
        /// </summary>
        [AllowNull]
        public string value
        {
            readonly get => _value ?? string.Empty;
            set => _value = NormalizePath(value ?? string.Empty);
        }
        [SerializeField, FieldName("runios-editor:gui.value"), NotNullField, Delayed, JsonIgnore] string? _value;

        /// <summary>
        /// Gets the length of the normalized path string.<br/>
        /// 정규화된 경로 문자열의 길이를 가져옵니다.
        /// </summary>
        public readonly int length => _value?.Length ?? 0;



        public RuniPath(string path) => _value = NormalizePath(path);
        public RuniPath(ReadOnlySpan<char> path) => _value = NormalizePath(path);



        /// <summary>
        /// Creates a new <see cref="RuniPath"/> from the specified path string.<br/>
        /// 지정된 경로 문자열에서 새 <see cref="RuniPath"/>를 생성합니다.
        /// </summary>
        /// <param name="path">
        /// The path string to normalize.<br/>
        /// 정규화할 경로 문자열입니다.
        /// </param>
        /// <returns>
        /// A normalized <see cref="RuniPath"/> value.<br/>
        /// 정규화된 <see cref="RuniPath"/> 값을 반환합니다.
        /// </returns>
        public static RuniPath From(string path) => new RuniPath(path);

        /// <summary>
        /// Creates a new <see cref="RuniPath"/> from the specified path string.<br/>
        /// 지정된 경로 문자열에서 새 <see cref="RuniPath"/>를 생성합니다.
        /// </summary>
        /// <param name="path">
        /// The path string to normalize.<br/>
        /// 정규화할 경로 문자열입니다.
        /// </param>
        /// <returns>
        /// A normalized <see cref="RuniPath"/> value.<br/>
        /// 정규화된 <see cref="RuniPath"/> 값을 반환합니다.
        /// </returns>
        public static RuniPath From(ReadOnlySpan<char> path) => new RuniPath(path);



        /// <summary>
        /// Gets the extension portion of the last path segment.<br/>
        /// 마지막 경로 세그먼트의 확장자 부분을 가져옵니다.
        /// </summary>
        /// <returns>
        /// The extension represented by the last path segment.<br/>
        /// 마지막 경로 세그먼트에서 얻은 확장자를 반환합니다.
        /// </returns>
        public readonly FileExtension GetExtension() => new FileExtension(this);

        /// <summary>
        /// Gets the last segment of this path.<br/>
        /// 이 경로의 마지막 세그먼트를 가져옵니다.
        /// </summary>
        /// <returns>
        /// The text after the last <see cref="directorySeparatorChar"/>, or the whole path when it has no separator.<br/>
        /// 마지막 <see cref="directorySeparatorChar"/> 뒤의 문자열을 반환하며, 구분자가 없으면 전체 경로를 반환합니다.
        /// </returns>
        /// <remarks>
        /// A path made only of <c>..</c> segments has no name, just like <see cref="empty"/>, so this method and the other name methods treat it as the root.<br/>
        /// They look only at this path. To get the name of a combined location, combine first, as in <c>(a / b).GetFileName()</c>.
        /// <br/><br/>
        /// <c>..</c> 세그먼트로만 된 경로는 <see cref="empty"/>처럼 이름이 없으므로, 이 메서드와 다른 이름 메서드는 그 경로를 루트처럼 다룹니다.<br/>
        /// 이 메서드들은 이 경로만 봅니다. 결합한 위치의 이름을 얻으려면 <c>(a / b).GetFileName()</c>처럼 먼저 결합합니다.
        /// </remarks>
        public readonly string GetFileName() => RuniPathUtility.GetFileName(value).ToString();

        /// <summary>
        /// Gets the last path segment without its extension.<br/>
        /// 마지막 경로 세그먼트에서 확장자를 제외한 값을 가져옵니다.
        /// </summary>
        /// <returns>
        /// The last path segment without its extension, or the full segment when no extension exists.<br/>
        /// 확장자를 제외한 마지막 경로 세그먼트를 반환하며, 확장자가 없으면 세그먼트 전체를 반환합니다.
        /// </returns>
        public readonly string GetFileNameWithoutExtension() => RuniPathUtility.GetFileNameWithoutExtension(value).ToString();

        /// <summary>
        /// Gets a path with the extension removed from the last segment.<br/>
        /// 마지막 세그먼트의 확장자를 제거한 경로를 가져옵니다.
        /// </summary>
        /// <returns>
        /// A path without the last segment extension, or this path when no extension exists.<br/>
        /// 마지막 세그먼트의 확장자가 제거된 경로를 반환하며, 확장자가 없으면 현재 경로를 반환합니다.
        /// </returns>
        public readonly RuniPath GetPathWithoutExtension() => new RuniPath { _value = RuniPathUtility.GetPathWithoutExtension(value).ToString() };

        /// <summary>
        /// Gets the path one level above this path.<br/>
        /// 이 경로보다 한 단계 위의 경로를 가져옵니다.
        /// </summary>
        /// <returns>
        /// The parent path. The result is always the same as combining this path with <c>..</c>.<br/>
        /// 상위 경로를 반환합니다. 결과는 항상 이 경로에 <c>..</c>을 결합한 것과 같습니다.
        /// </returns>
        /// <remarks>
        /// When this path ends with a name, the last segment is removed, so <c>a/b</c> becomes <c>a</c> and <c>a</c> becomes <see cref="empty"/>.<br/>
        /// When this path is <see cref="empty"/> or ends with <c>..</c>, a <c>..</c> segment is appended, so <see cref="empty"/> becomes <c>..</c> and <c>..</c> becomes <c>../..</c>.
        /// <br/><br/>
        /// 이 경로가 이름으로 끝나면 마지막 세그먼트를 지우므로, <c>a/b</c>는 <c>a</c>가 되고 <c>a</c>는 <see cref="empty"/>가 됩니다.<br/>
        /// 이 경로가 <see cref="empty"/>이거나 <c>..</c>으로 끝나면 <c>..</c> 세그먼트를 덧붙이므로, <see cref="empty"/>는 <c>..</c>이 되고 <c>..</c>은 <c>../..</c>가 됩니다.
        /// </remarks>
        public readonly RuniPath GetParentPath()
        {
            // 이름은 잘라내면 한 칸 위가 되지만, 이름이 없는 경로(루트나 ".."만 있는 경로)는 잘라내면 오히려 아래로 내려가므로 ".."을 하나 더 붙입니다.
            if (IsEmpty())
                return new RuniPath { _value = ".." };
            if (RuniPathUtility.GetFileName(value).IsEmpty)
                return new RuniPath { _value = value + "/.." };

            return new RuniPath { _value = RuniPathUtility.GetParentPath(value).ToString() };
        }



        /// <summary>
        /// Removes the specified prefix path when this path is under it.<br/>
        /// 이 경로가 지정된 접두사 경로 아래에 있으면 해당 접두사를 제거합니다.
        /// </summary>
        /// <param name="relativeTo">
        /// The prefix path to remove.<br/>
        /// 제거할 접두사 경로입니다.
        /// </param>
        /// <returns>
        /// The path with the prefix removed when the prefix matches; otherwise, this path.<br/>
        /// 접두사가 일치하면 제거된 경로를 반환하고, 그렇지 않으면 현재 경로를 반환합니다.
        /// </returns>
        public readonly RuniPath GetRelativePath(RuniPath relativeTo) => new RuniPath { _value = RuniPathUtility.GetRelativePath(value, relativeTo.value).ToString() };

        /// <summary>
        /// Attempts to remove the specified prefix path from this path.<br/>
        /// 이 경로에서 지정된 접두사 경로 제거를 시도합니다.
        /// </summary>
        /// <param name="relativeTo">
        /// The prefix path to remove.<br/>
        /// 제거할 접두사 경로입니다.
        /// </param>
        /// <param name="result">
        /// When this method returns <see langword="true"/>, contains the path with the prefix removed.<br/>
        /// 이 메서드가 <see langword="true"/>를 반환하면 접두사가 제거된 경로를 포함합니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the prefix matches; otherwise, <see langword="false"/>.<br/>
        /// 접두사가 일치하면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public readonly bool TryGetRelativePath(RuniPath relativeTo, out RuniPath result)
        {
            bool success = RuniPathUtility.TryGetRelativePath(value, relativeTo.value, out ReadOnlySpan<char> span);
            result = new RuniPath { _value = span.ToString() };
            return success;
        }



        /// <summary>
        /// Determines whether this path starts with the specified prefix path on a segment boundary.<br/>
        /// 이 경로가 지정된 접두사 경로로 시작하며 세그먼트 경계가 일치하는지 확인합니다.
        /// </summary>
        /// <param name="startPath">
        /// The prefix path to compare.<br/>
        /// 비교할 접두사 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if this path equals <paramref name="startPath"/> or is under it; otherwise, <see langword="false"/>.<br/>
        /// 이 경로가 <paramref name="startPath"/>와 같거나 그 아래에 있으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public readonly bool StartsWith(RuniPath startPath) => RuniPathUtility.StartsWith(value, startPath.value);



        public string[] GetSegments() => value.Split(directorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        public ReadOnlySpanSingleSplitter<char> GetSegmentsSpan() => value.AsSpan().SplitSpans(directorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);



        /// <summary>
        /// Determines whether this path has an empty value.<br/>
        /// 이 경로가 빈 값을 가지는지 확인합니다.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the path is empty; otherwise, <see langword="false"/>.<br/>
        /// 경로가 비어 있으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public readonly bool IsEmpty() => string.IsNullOrEmpty(_value);

        /// <summary>
        /// Determines whether this path points outside the root it is resolved against.<br/>
        /// 이 경로가 기준 루트의 바깥을 가리키는지 확인합니다.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the first segment is <c>..</c>; otherwise, <see langword="false"/>.<br/>
        /// 첫 세그먼트가 <c>..</c>이면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        /// <remarks>
        /// After normalization, <c>..</c> can only remain at the start of a path, so checking the first segment is enough.<br/>
        /// 정규화한 뒤에는 <c>..</c>이 경로의 맨 앞에만 남을 수 있으므로, 첫 세그먼트만 확인하면 됩니다.
        /// </remarks>
        public readonly bool IsOutsideRoot() => RuniPathUtility.IsOutsideRoot(value);



        /// <summary>
        /// Appends the specified extension to this path.<br/>
        /// 이 경로에 지정된 확장자를 덧붙입니다.
        /// </summary>
        /// <param name="ext">
        /// The extension to append.<br/>
        /// 덧붙일 확장자입니다.
        /// </param>
        /// <returns>
        /// A new <see cref="RuniPath"/> with the extension appended.<br/>
        /// 확장자가 덧붙여진 새 <see cref="RuniPath"/>를 반환합니다.
        /// </returns>
        public readonly RuniPath AddExtension(FileExtension ext) => new RuniPath { _value = value + ext };

        /// <summary>
        /// Appends the specified extension to this path.<br/>
        /// 이 경로에 지정된 확장자를 덧붙입니다.
        /// </summary>
        /// <param name="ext">
        /// The extension to append.<br/>
        /// 덧붙일 확장자입니다.
        /// </param>
        /// <returns>
        /// A new <see cref="RuniPath"/> with the extension appended.<br/>
        /// 확장자가 덧붙여진 새 <see cref="RuniPath"/>를 반환합니다.
        /// </returns>
        public readonly RuniPath AddExtension(string ext) => new RuniPath { _value = value + (FileExtension)ext };

        public readonly RuniPath SetExtension(FileExtension ext) => GetPathWithoutExtension().AddExtension(ext);
        public readonly RuniPath SetExtension(string ext) => GetPathWithoutExtension().AddExtension(ext);



        /// <summary>
        /// Combines this path with another logical path.<br/>
        /// 이 경로에 다른 논리 경로를 결합합니다.
        /// </summary>
        /// <param name="path">
        /// The logical path to append.<br/>
        /// 덧붙일 논리 경로입니다.
        /// </param>
        /// <returns>
        /// The combined path, or the non-empty path when either side is empty.<br/>
        /// 결합된 경로를 반환하며, 한쪽 경로가 비어 있으면 비어 있지 않은 경로를 반환합니다.
        /// </returns>
        /// <remarks>
        /// Each leading <c>..</c> segment of <paramref name="path"/> removes the last name of this path, so the result always equals normalizing the two paths joined by <see cref="directorySeparatorChar"/>.<br/>
        /// For this reason, <c>(a / b) / c</c> and <c>a / (b / c)</c> are always the same path.
        /// <br/><br/>
        /// <paramref name="path"/>의 맨 앞에 있는 각 <c>..</c> 세그먼트는 이 경로의 마지막 이름을 지우므로, 결과는 항상 두 경로를 <see cref="directorySeparatorChar"/>로 이어 정규화한 것과 같습니다.<br/>
        /// 그래서 <c>(a / b) / c</c>와 <c>a / (b / c)</c>는 항상 같은 경로입니다.
        /// </remarks>
        public readonly RuniPath Combine(RuniPath path)
        {
            if (length == 0 && path.length == 0)
                return empty;
            else if (length == 0)
                return path;
            else if (path.length == 0)
                return this;

            // 오른쪽이 ".."으로 시작하면 왼쪽의 이름을 지워야 합니다. 드문 경우라 이어 붙인 문자열을 한 번 더 만들어 정규화합니다.
            if (path.IsOutsideRoot())
                return new RuniPath { _value = NormalizePath(string.Concat(value, "/", path.value)) };

            return new RuniPath
            {
                _value = string.Create(length + 1 + path.length, (left: this, right: path), static (span, state) =>
                {
                    int index = 0;
                    for (int i = 0; i < state.left.length; i++)
                    {
                        span[index] = state.left.value[i];
                        index++;
                    }

                    span[index] = directorySeparatorChar;
                    index++;

                    for (int i = 0; i < state.right.length; i++)
                    {
                        span[index] = state.right.value[i];
                        index++;
                    }
                })
            };
        }

        /// <summary>
        /// Combines this path with another path string treated as a logical relative path.<br/>
        /// 이 경로에 논리 상대 경로로 취급되는 다른 경로 문자열을 결합합니다.
        /// </summary>
        /// <param name="path">
        /// The path string to normalize and append.<br/>
        /// 정규화한 뒤 덧붙일 경로 문자열입니다.
        /// </param>
        /// <returns>
        /// The combined <see cref="RuniPath"/>.<br/>
        /// 결합된 <see cref="RuniPath"/>를 반환합니다.
        /// </returns>
        public readonly RuniPath Combine(string path) => Combine(new RuniPath(path));



        /// <summary>
        /// Normalizes a path string into the <see cref="RuniPath"/> text format.<br/>
        /// The result drops empty and <c>.</c> segments, and each <c>..</c> segment removes the name before it.<br/>
        /// A <c>..</c> segment with no name left to remove stays at the start of the result.
        /// <br/><br/>
        /// 경로 문자열을 <see cref="RuniPath"/> 텍스트 형식으로 정규화합니다.<br/>
        /// 결과에서 빈 세그먼트와 <c>.</c> 세그먼트는 빠지고, 각 <c>..</c> 세그먼트는 바로 앞의 이름을 지웁니다.<br/>
        /// 지울 이름이 남아 있지 않은 <c>..</c> 세그먼트는 결과의 맨 앞에 남습니다.
        /// </summary>
        /// <param name="path">
        /// The path string to normalize.<br/>
        /// 정규화할 경로 문자열입니다.
        /// </param>
        /// <returns>
        /// The normalized path string, or <see cref="string.Empty"/> when <paramref name="path"/> has no usable segment.<br/>
        /// 정규화된 경로 문자열을 반환하며, <paramref name="path"/>에 사용할 수 있는 세그먼트가 없으면 <see cref="string.Empty"/>를 반환합니다.
        /// </returns>
        /// <remarks>
        /// For example, <c>/a/./b/../c/</c> becomes <c>a/c</c>, and <c>a/../../b</c> becomes <c>../b</c>.<br/>
        /// <c>\</c> and letter case are kept as part of the name.
        /// <br/><br/>
        /// 예를 들어 <c>/a/./b/../c/</c>는 <c>a/c</c>가 되고, <c>a/../../b</c>는 <c>../b</c>가 됩니다.<br/>
        /// <c>\</c>와 대소문자는 이름의 일부로 유지됩니다.
        /// </remarks>
        public static string NormalizePath(ReadOnlySpan<char> path)
        {
            if (path.IsEmpty)
                return string.Empty;

            int length = CalculateNormalizeLength(path);
            if (length == 0)
                return string.Empty;

            // 뒤에서부터 채웁니다. 길이 계산과 같은 순서로 세그먼트를 읽어야 지울 이름이 똑같이 정해집니다.
            return string.Create(length, path, static (span, path) =>
            {
                int dst = span.Length;
                int end = path.Length;
                int skip = 0;
                while (TryGetPreviousSegment(path, ref end, out ReadOnlySpan<char> segment))
                {
                    if (segment.IsEmpty || segment is ".")
                        continue;

                    if (segment is "..")
                    {
                        skip++;
                        continue;
                    }

                    if (skip > 0)
                    {
                        skip--;
                        continue;
                    }

                    if (dst < span.Length)
                        span[--dst] = directorySeparatorChar;

                    dst -= segment.Length;
                    segment.CopyTo(span.Slice(dst));
                }

                // 지울 이름이 바닥나고 남은 ".."은 맨 앞에 모입니다.
                for (; skip > 0; skip--)
                {
                    if (dst < span.Length)
                        span[--dst] = directorySeparatorChar;

                    dst -= 2;
                    span[dst] = '.';
                    span[dst + 1] = '.';
                }
            });
        }

        static int CalculateNormalizeLength(ReadOnlySpan<char> path)
        {
            int length = 0;
            int count = 0;
            int end = path.Length;
            int skip = 0;
            while (TryGetPreviousSegment(path, ref end, out ReadOnlySpan<char> segment))
            {
                if (segment.IsEmpty || segment is ".")
                    continue;

                if (segment is "..")
                {
                    skip++;
                    continue;
                }

                if (skip > 0)
                {
                    skip--;
                    continue;
                }

                length += segment.Length;
                count++;
            }

            length += skip * 2;
            count += skip;

            // 세그먼트 사이마다 구분자가 하나씩 들어갑니다.
            return count == 0 ? 0 : (length + count) - 1;
        }

        // end에서 끝나는 세그먼트를 읽고 end를 그 앞의 구분자 위치로 옮깁니다. 빈 세그먼트도 그대로 돌려주며, 맨 앞까지 읽으면 end가 -1이 됩니다.
        static bool TryGetPreviousSegment(ReadOnlySpan<char> path, ref int end, out ReadOnlySpan<char> segment)
        {
            if (end < 0)
            {
                segment = ReadOnlySpan<char>.Empty;
                return false;
            }

            int separator = path.Slice(0, end).LastIndexOf(directorySeparatorChar);
            segment = path.Slice(separator + 1, end - separator - 1);
            end = separator;
            return true;
        }



        /// <summary>
        /// Returns the normalized string value of this path.<br/>
        /// 이 경로의 정규화된 문자열 값을 반환합니다.
        /// </summary>
        /// <returns>
        /// The value of <see cref="value"/>.<br/>
        /// <see cref="value"/> 값을 반환합니다.
        /// </returns>
        public override readonly string ToString() => value;



        #region Equals
        /// <summary>
        /// Determines whether the specified object is equal to this path.<br/>
        /// 지정된 객체가 이 경로와 같은지 확인합니다.
        /// </summary>
        /// <param name="obj">
        /// The object to compare with this path.<br/>
        /// 이 경로와 비교할 객체입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="obj"/> is an equal <see cref="RuniPath"/>; otherwise, <see langword="false"/>.<br/>
        /// <paramref name="obj"/>가 같은 <see cref="RuniPath"/>이면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public override readonly bool Equals(object? obj) => obj is RuniPath path && Equals(path);

        /// <summary>
        /// Determines whether the specified path is equal to this path.<br/>
        /// 지정된 경로가 이 경로와 같은지 확인합니다.
        /// </summary>
        /// <param name="other">
        /// The path to compare with this path.<br/>
        /// 이 경로와 비교할 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if both paths have the same <see cref="value"/>; otherwise, <see langword="false"/>.<br/>
        /// 두 경로의 <see cref="value"/>가 같으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public readonly bool Equals(RuniPath other) => value == other.value;
        #endregion



        /// <summary>
        /// Returns the hash code for this path.<br/>
        /// 이 경로의 해시 코드를 반환합니다.
        /// </summary>
        /// <returns>
        /// The hash code of <see cref="value"/>.<br/>
        /// <see cref="value"/>의 해시 코드를 반환합니다.
        /// </returns>
        public override readonly int GetHashCode() => value.GetHashCode();



        /// <summary>
        /// Deconstructs this path into its parent path and last segment.<br/>
        /// 이 경로를 상위 경로와 마지막 세그먼트로 분해합니다.
        /// </summary>
        /// <param name="directory">
        /// The parent path.<br/>
        /// 상위 경로입니다.
        /// </param>
        /// <param name="name">
        /// The last path segment.<br/>
        /// 마지막 경로 세그먼트입니다.
        /// </param>
        public void Deconstruct(out RuniPath directory, out string name)
        {
            directory = GetParentPath();
            name = GetFileName();
        }
        
        /// <summary>
        /// Deconstructs this path into its parent path, last segment without extension, and extension.<br/>
        /// 이 경로를 상위 경로, 확장자를 제외한 마지막 세그먼트, 확장자로 분해합니다.
        /// </summary>
        /// <param name="directory">
        /// The parent path.<br/>
        /// 상위 경로입니다.
        /// </param>
        /// <param name="name">
        /// The last path segment without its extension.<br/>
        /// 확장자를 제외한 마지막 경로 세그먼트입니다.
        /// </param>
        /// <param name="extension">
        /// The extension of the last path segment.<br/>
        /// 마지막 경로 세그먼트의 확장자입니다.
        /// </param>
        public void Deconstruct(out RuniPath directory, out string name, out FileExtension extension)
        {
            directory = GetParentPath();
            name = GetFileNameWithoutExtension();
            extension = GetExtension();
        }




        #region operators
        /// <summary>
        /// Converts a <see cref="RuniPath"/> to its normalized string value.<br/>
        /// <see cref="RuniPath"/>를 정규화된 문자열 값으로 변환합니다.
        /// </summary>
        /// <param name="path">
        /// The path to convert.<br/>
        /// 변환할 경로입니다.
        /// </param>
        public static explicit operator string(RuniPath path) => path.value;

        /// <summary>
        /// Converts a string to a normalized <see cref="RuniPath"/>.<br/>
        /// 문자열을 정규화된 <see cref="RuniPath"/>로 변환합니다.
        /// </summary>
        /// <param name="path">
        /// The path string to convert.<br/>
        /// 변환할 경로 문자열입니다.
        /// </param>
        public static explicit operator RuniPath(string path) => new RuniPath(path);

        /// <summary>
        /// Converts a string to a normalized <see cref="RuniPath"/>.<br/>
        /// 문자열을 정규화된 <see cref="RuniPath"/>로 변환합니다.
        /// </summary>
        /// <param name="path">
        /// The path span to convert.<br/>
        /// 변환할 경로 span입니다.
        /// </param>
        public static explicit operator RuniPath(ReadOnlySpan<char> path) => new RuniPath(path);



        #region ==
        /// <summary>
        /// Determines whether two paths are equal.<br/>
        /// 두 경로가 같은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator ==(RuniPath left, RuniPath right) => left.Equals(right);

        /// <summary>
        /// Determines whether two paths are equal.<br/>
        /// 두 경로가 같은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator ==(RuniPath left, string right) => left.value.Equals(right);

        /// <summary>
        /// Determines whether two paths are equal.<br/>
        /// 두 경로가 같은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator ==(string left, RuniPath right) => left.Equals(right.value);
        #endregion

        #region !=
        /// <summary>
        /// Determines whether two paths are not equal.<br/>
        /// 두 경로가 같지 않은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are not equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같지 않으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator !=(RuniPath left, RuniPath right) => !(left == right);

        /// <summary>
        /// Determines whether two paths are not equal.<br/>
        /// 두 경로가 같지 않은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are not equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같지 않으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator !=(RuniPath left, string right) => !(left == right);

        /// <summary>
        /// Determines whether two paths are not equal.<br/>
        /// 두 경로가 같지 않은지 확인합니다.
        /// </summary>
        /// <param name="left">
        /// The first path to compare.<br/>
        /// 비교할 첫 번째 경로입니다.
        /// </param>
        /// <param name="right">
        /// The second path to compare.<br/>
        /// 비교할 두 번째 경로입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the paths are not equal; otherwise, <see langword="false"/>.<br/>
        /// 두 경로가 같지 않으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public static bool operator !=(string left, RuniPath right) => !(left == right);
        #endregion



        #region /
        public static RuniPath operator /(RuniPath left, RuniPath right) => left.Combine(right);
        public static RuniPath operator /(RuniPath left, string right) => left.Combine(right);
        #endregion
        #endregion



        void ISerializationCallbackReceiver.OnBeforeSerialize() => value = value;
        void ISerializationCallbackReceiver.OnAfterDeserialize() => value = value;
    }
}
