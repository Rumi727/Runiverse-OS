#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Runtime.CompilerServices;
using System.Threading;

namespace RuniOS.Resource
{
    /// <summary>
    /// Controls the diagnostic information recorded by the resource system and provides the asset handles it tracks.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 리소스 시스템이 기록하는 진단 정보를 제어하고, 추적하는 에셋 핸들을 제공합니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    public static class ResourceDiagnostics
    {
        /// <summary>
        /// Gets or sets whether asset scopes and asset handles record stack traces and handle history.<br/>
        /// The default is <see langword="false"/> in the editor and <see langword="true"/> in other builds.
        /// <br/><br/>
        /// 에셋 스코프와 에셋 핸들이 스택 트레이스와 핸들 이력을 기록할지 여부를 가져오거나 설정합니다.<br/>
        /// 기본값은 에디터에서 <see langword="false"/>, 그 외 빌드에서 <see langword="true"/>입니다.
        /// </summary>
        /// <remarks>
        /// Only scopes created and events raised while this is <see langword="true"/> carry the recorded information.<br/>
        /// Recording captures a <see cref="System.Diagnostics.StackTrace"/> with file information on each scope request, so it has a noticeable cost.
        /// <br/><br/>
        /// 이 값이 <see langword="true"/>인 동안 만들어진 스코프와 발생한 이벤트만 기록된 정보를 가집니다.<br/>
        /// 기록 중에는 스코프를 요청할 때마다 파일 정보가 포함된 <see cref="System.Diagnostics.StackTrace"/>를 만들므로 비용이 큽니다.
        /// </remarks>
#if UNITY_EDITOR
        public static bool recordStackTraces { get; set; }
#else
        public static bool recordStackTraces { get; set; } = true;
#endif

        /// <summary>
        /// Gets the number of handles registered with <see cref="RegisterHandle"/> so far, whether or not they belong to a registry.<br/>
        /// Compare it with an earlier value to tell whether new handles were registered.
        /// <br/><br/>
        /// 레지스트리에 속하는지와 관계없이 지금까지 <see cref="RegisterHandle"/>로 등록된 핸들 수를 가져옵니다.<br/>
        /// 이전 값과 비교해 새 핸들이 등록되었는지 알 수 있습니다.
        /// </summary>
        public static long registeredHandleCount => Interlocked.Read(ref _registeredHandleCount);
        static long _registeredHandleCount;

        // 키를 약하게 붙잡아 GC된 핸들은 저절로 빠지고, 스스로 스레드 안전합니다. 값은 쓰지 않습니다.
        static readonly ConditionalWeakTable<IAssetHandle, object?> handles = new();



        /// <summary>
        /// Gets the registered handles that have not been garbage collected, including handles that do not belong to any registry.<br/>
        /// 레지스트리에 속하지 않는 핸들을 포함해, 등록된 핸들 중 가비지 컬렉트되지 않은 것들을 가져옵니다.
        /// </summary>
        /// <returns>
        /// A new list that holds the handles at the time of the call. The order has no meaning.<br/>
        /// 호출한 시점의 핸들을 담은 새 목록을 반환합니다. 순서에는 의미가 없습니다.
        /// </returns>
        /// <remarks>
        /// The handles are tracked weakly, so tracking does not keep them alive. The returned list holds them strongly until it is released.<br/>
        /// 핸들은 약한 참조로 추적하므로 추적 때문에 살아남지 않습니다. 반환된 목록은 놓아 줄 때까지 핸들을 강하게 붙잡습니다.
        /// </remarks>
        public static IReadOnlyList<IAssetHandle> GetHandles()
        {
            List<IAssetHandle> result = [];
            foreach (KeyValuePair<IAssetHandle, object?> pair in handles)
                result.Add(pair.Key);

            return result;
        }

        /// <summary>
        /// Registers a handle so that diagnostic tools can find it even when it does not belong to any registry.<br/>
        /// 레지스트리에 속하지 않아도 진단 도구가 찾을 수 있도록 핸들을 등록합니다.
        /// </summary>
        /// <param name="handle">
        /// The handle to register. It is tracked weakly, so registering it does not keep it alive.<br/>
        /// 등록할 핸들입니다. 약한 참조로 추적하므로 등록해도 살아남지 않습니다.
        /// </param>
        /// <remarks>
        /// <see cref="AssetHandle{TAsset}"/> registers itself in its constructor. A handle that implements <see cref="IAssetHandle"/> directly calls this once when it is created, usually together with <see cref="IAssetHandleDiagnostics"/>.<br/>
        /// This method can be called from any thread. Registering a handle that is already registered does nothing.
        /// <br/><br/>
        /// <see cref="AssetHandle{TAsset}"/>는 생성자에서 스스로 등록합니다. <see cref="IAssetHandle"/>을 직접 구현한 핸들은 만들어질 때 이 메서드를 한 번 부르며, 보통 <see cref="IAssetHandleDiagnostics"/>도 함께 구현합니다.<br/>
        /// 이 메서드는 어느 스레드에서든 부를 수 있습니다. 같은 핸들을 다시 등록하면 아무 일도 하지 않습니다.
        /// </remarks>
        public static void RegisterHandle(IAssetHandle handle)
        {
            // 이미 있으면 세지 않아야, 바뀐 값이 새 핸들이 있다는 뜻으로 남습니다.
            // 테이블에 넣은 뒤 올려야, 바뀐 값을 본 쪽이 GetHandles에서 이 핸들을 찾을 수 있습니다.
            if (handles.TryAdd(handle, null))
                Interlocked.Increment(ref _registeredHandleCount);
        }
    }
}
#endif
