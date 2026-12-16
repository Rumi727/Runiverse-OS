#nullable enable
using Cysharp.Threading.Tasks;
using R3;
using System.Diagnostics.CodeAnalysis;

namespace RuniOS.Resource
{
    /// <summary>
    /// 단일 에셋에 대한 참조와 로드/언로드 로직을 관리하는 추상 핸들러입니다.
    /// <br/>에셋의 실제 로드는 <see cref="GetScope"/>를 통해 참조될 때 수행됩니다.
    /// <br/>에셋의 출처에는 관여하지 않습니다. 파일 하나에서 로드하는 핸들은 <see cref="FileAssetHandle{TAsset}"/>를 상속합니다.
    /// </summary>
    public abstract partial class AssetHandle<TAsset> : IAssetHandle<TAsset> where TAsset : notnull
    {
        /// <summary>
        /// Gets the name that identifies this handle in log messages.<br/>
        /// 로그 메시지에서 이 핸들을 구분하는 이름을 가져옵니다.
        /// </summary>
        protected internal abstract string displayName { get; }

        /// <summary>
        /// 에셋 스코프 카운트가 0이 된 후 언로드까지 대기할 프레임 수를 가져옵니다.
        /// </summary>
        public int unloadDelayFrame { get; }

        /// <inheritdoc/>
        public TAsset? assetObject { get; private set; }

        /// <summary>
        /// 에셋이 현재 로드 중인지 여부를 가져오거나 설정합니다.
        /// </summary>
        public bool isLoading { get; private set; }

        // 마지막 로드가 실패했는지 여부. 그 로드를 기다리던 호출자가 로드를 다시 시도하지 않게 합니다.
        bool lastLoadFailed;

        /// <inheritdoc cref="IAssetHandle.isSealed"/>
        public bool isSealed { get; private set; }
        bool IAssetHandle.isSealed => isSealed;

        // 지연 언로드 감시를 위한 R3 Subject 및 Subscription
        readonly Subject<Unit> _unloadTrigger = new Subject<Unit>();
        IDisposable? _unloadSubscription;

        // 순서에는 의미가 없습니다. 각 스코프는 자신의 위치를 AssetScope.index에 들고 있습니다.
        internal readonly List<WeakReference<AssetScope<TAsset>>> assetScopes = [];

        /// <summary>
        /// <see cref="AssetHandle{TAsset}"/> 클래스의 새 인스턴스를 초기화합니다.
        /// </summary>
        /// <param name="unloadDelayFrame">에셋 스코프 카운트가 0이 된 후 언로드까지 대기할 프레임 수입니다. 기본값은 600입니다.</param>
        protected AssetHandle(int unloadDelayFrame = 600)
        {
            this.unloadDelayFrame = unloadDelayFrame;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            // 레지스트리 밖에서 만든 핸들도 진단 도구가 찾을 수 있게 등록합니다. 생성자에서 this를 넘기려고 primary constructor를 쓰지 않습니다.
            ResourceDiagnostics.RegisterHandle(this);
#endif
        }

        /// <summary>
        /// 에셋을 비동기적으로 로드하고, 로드된 에셋 객체에 대한 참조를 포함하는 새 <see cref="AssetScope{T}"/>를 생성합니다.
        /// </summary>
        /// <returns>
        /// 로드된 에셋에 대한 <see cref="AssetScope{T}"/> 또는 로드에 실패한 경우 <see langword="null"/>을 반환합니다.
        /// </returns>
        public async UniTask<IAssetScope<TAsset>?> GetScope()
        {
            if (isSealed)
            {
                Debug.RuntimeLogWarning($"Cannot create a new AssetScope from sealed AssetHandle '{displayName}'.", GetType().Name);
                return null;
            }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            // 첫 await 전에 잡아야 요청한 곳의 스택이 남습니다.
            System.Diagnostics.StackTrace? requestStackTrace = ResourceDiagnostics.recordStackTraces ? new System.Diagnostics.StackTrace(true) : null;
#endif

            // 중복 로딩 방지 (경합 조건 방지)
            bool waited = false;
            while (isLoading)
            {
                waited = true;
                await UniTask.Yield();
            }

            if (assetObject == null || IsDefaultAsset(assetObject))
            {
                // 기다린 로드가 실패했다면 그 결과를 같이 씁니다.
                // 대기자가 모두 다시 시도하면 로드가 한 번에 하나씩만 되므로, 대기자 수만큼 로드가 줄을 섭니다.
                if (waited && lastLoadFailed)
                    return null;

                // 위의 검사와 이 줄 사이에 await가 있으면 안 됩니다. 있으면 두 호출자가 모두 로드할 수 있습니다.
                isLoading = true;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                RecordEvent(AssetHandleEventKind.loadStarted, requestStackTrace);
#endif

                try
                {
                    assetObject = await Load();
                }
                catch (Exception e)
                {
                    Debug.RuntimeLogError($"Failed to load asset '{displayName}'! The exception is: {e}", GetType().Name);
                    assetObject = GetDefaultAsset();
                }
                finally
                {
                    lastLoadFailed = assetObject == null || IsDefaultAsset(assetObject);
                    isLoading = false;
                }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                RecordEvent(lastLoadFailed ? AssetHandleEventKind.loadFailed : AssetHandleEventKind.loadSucceeded);
#endif

#if UNITY_EDITOR
                // 외부에서 해제된 에셋은 ExecuteUnload 없이 다시 로드되므로, 먼저 구독을 풀어 항상 하나만 남깁니다.
                if (!lastLoadFailed)
                {
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ExecuteUnload;
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ExecuteUnload;
                }
#endif
            }

            if (assetObject != null && !IsDefaultAsset(assetObject))
            {
                AssetScope<TAsset> scope = new AssetScope<TAsset>(this, assetObject, assetScopes.Count);
                assetScopes.Add(new WeakReference<AssetScope<TAsset>>(scope));

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                scope.creationStackTrace = requestStackTrace;

                if (_unloadSubscription != null)
                    RecordEvent(AssetHandleEventKind.unloadCanceled);
#endif

                CancelUnloadWatch();
                return scope;
            }

            return null;
        }

        /// <summary>
        /// 사용이 완료된 <paramref name="assetScope"/>를 반환하고 내부 참조 목록에서 제거합니다.
        /// <br/>스코프 목록이 비어 있고 지연 언로드 프레임이 설정된 경우, 언로드 감시 타이머가 시작됩니다.
        /// </summary>
        /// <param name="assetScope">반환할 에셋 스코프입니다.</param>
        internal void ReturnScope(AssetScope<TAsset> assetScope)
        {
            int index = assetScope.index;
            if (index < 0)
            {
                Debug.RuntimeLogWarning
                (
                    $"Already-returned AssetScope detected! Scope for asset '{displayName}' was returned twice.",
                    GetType().Name
                );

                return;
            }

            // 마지막 항목을 빈 자리로 옮겨서, 스코프 수와 관계없이 바로 제거합니다.
            int lastIndex = assetScopes.Count - 1;
            WeakReference<AssetScope<TAsset>> last = assetScopes[lastIndex];

            assetScopes[index] = last;
            if (last.TryGetTarget(out AssetScope<TAsset>? movedScope))
                movedScope.index = index;

            assetScopes.RemoveAt(lastIndex);
            assetScope.index = -1;

            // 반환되지 않고 GC된 스코프를 정리합니다. 살아 있는 스코프가 없으면 목록이 모두 비워집니다.
            while (assetScopes.Count > 0 && !assetScopes[^1].TryGetTarget(out _))
                assetScopes.RemoveAt(assetScopes.Count - 1);

            if (assetScopes.Count <= 0)
            {
                StartUnloadWatch();

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                unloadRequestedFrame = ResourceFrameCounter.frameCount;
                RecordEvent(AssetHandleEventKind.unloadScheduled);
#endif

                _unloadTrigger.OnNext(Unit.Default);
            }
        }

        /// <summary>
        /// 언로드 감시 구독을 시작합니다. <see cref="unloadDelayFrame"/> 동안 추가 참조가 없으면 언로드를 수행합니다.
        /// </summary>
        void StartUnloadWatch()
        {
            // 이미 구독 중이면 무시
            if (_unloadSubscription != null)
                return;

            _unloadSubscription = _unloadTrigger
                .DebounceFrame(unloadDelayFrame)
                .Subscribe(_ => ExecuteUnload());
        }

        /// <summary>
        /// 언로드 감시 구독을 취소하고 정리합니다.
        /// </summary>
        void CancelUnloadWatch()
        {
            _unloadSubscription?.Dispose();
            _unloadSubscription = null;
        }

        /// <summary>
        /// 에셋을 비동기적으로 로드합니다.
        /// </summary>
        /// <returns>로드된 에셋 객체 또는 실패 시 <see langword="null"/>을 반환하는 <see cref="TAsset"/>입니다.</returns>
        /// <exception cref="Exception">
        /// 로드 중 발생할 수 있는 모든 예외입니다.
        /// </exception>
        protected abstract UniTask<TAsset?> Load();

        /// <summary>
        /// 로드된 에셋을 언로드하고 관련된 시스템 리소스를 해제합니다.
        /// </summary>
        /// <param name="unloadedAsset">
        /// 언로드 될 에셋입니다.
        /// </param>
        /// <exception cref="Exception">
        /// 언로드 중 발생할 수 있는 모든 예외입니다.
        /// </exception>
        protected abstract void Unload(TAsset unloadedAsset);

        internal void ExecuteUnload()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ExecuteUnload;
#endif

            TAsset? assetObject = this.assetObject;
            if (assetObject != null && !IsDefaultAsset(assetObject))
            {
                DisposeQueue.Enqueue(() =>
                {
                    try
                    {
                        Unload(assetObject);
                    }
                    catch (Exception e)
                    {
                        Debug.RuntimeLogError($"Failed to unload asset '{displayName}'! The exception is: {e}", GetType().Name);
                    }

                    //Debug.Log($"Unloaded asset '{displayName}'", GetType().Name);
                });

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                RecordEvent(AssetHandleEventKind.unloaded);
#endif
            }

            this.assetObject = default;
            CancelUnloadWatch();
        }

        protected virtual bool IsDefaultAsset([NotNullWhen(false)] TAsset? asset) => asset == null;

        protected virtual TAsset? GetDefaultAsset() => default;

        /// <inheritdoc/>
        public abstract bool IsSameTarget(IAssetHandle other);

        /// <inheritdoc/>
        public void Seal() => isSealed = true;
    }
}