#nullable enable
using FMOD;
using System.Threading;

namespace RuniOS.Sounds
{
    /// <summary>
    /// A handle to an FMOD playback channel started by <see cref="SoundSystem"/>.<br/>
    /// <see cref="SoundSystem"/>이 시작한 FMOD 재생 채널의 핸들입니다.
    /// </summary>
    /// <remarks>
    /// Copies of a handle refer to the same playback. When the playback stops, every handle of it becomes disposed: <see cref="isDisposed"/> returns <see langword="true"/>, and calls that reach FMOD throw <see cref="ObjectDisposedException"/>.<br/>
    /// The sound system reuses the state behind a handle for later playbacks, so starting a playback does not allocate once enough states exist. A handle of an ended playback never refers to a later one.<br/>
    /// Compound operations use dedicated locks. Direct access through <see cref="native"/> bypasses them. The <see langword="default"/> handle refers to no playback and behaves like a disposed one.
    /// <br/><br/>
    /// 핸들의 복사본은 같은 재생을 가리킵니다. 재생이 멈추면 그 재생의 모든 핸들이 해제됩니다. <see cref="isDisposed"/>는 <see langword="true"/>를 반환하고, FMOD를 호출하는 멤버는 <see cref="ObjectDisposedException"/>을 발생시킵니다.<br/>
    /// 사운드 시스템은 핸들 뒤의 상태를 이후 재생에 다시 쓰므로, 상태가 충분히 생긴 뒤에는 재생을 시작해도 할당하지 않습니다. 끝난 재생의 핸들은 이후 재생을 가리키지 않습니다.<br/>
    /// 복합 연산은 전용 잠금으로 동기화됩니다. <see cref="native"/>에 직접 접근하면 이 동기화를 우회합니다. <see langword="default"/> 핸들은 어떤 재생도 가리키지 않으며 해제된 핸들처럼 동작합니다.
    /// </remarks>
    public readonly partial struct SoundChannel : IEquatable<SoundChannel>, IPausable, IStoppable, ISeekable, ILoopControl, IPitchControl, IAudioEmitter
    {
        internal SoundChannel(Slot slot, Channel native, WaveAudioClip? clip, int generation)
        {
            this.slot = slot;
            this.native = native;
            this.clip = clip;
            this.generation = generation;
        }

        readonly Slot? slot;
        readonly int generation;

        /// <summary>
        /// Gets the sound system that started this channel.<br/>
        /// 이 채널을 시작한 사운드 시스템을 가져옵니다.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when this is the <see langword="default"/> handle.<br/>
        /// 이 핸들이 <see langword="default"/> 핸들인 경우 발생합니다.
        /// </exception>
        public SoundSystem system => GetSlot().system;

        /// <summary>
        /// Gets the clip played by this channel.<br/>
        /// 이 채널이 재생하는 클립을 가져옵니다.
        /// </summary>
        public WaveAudioClip? clip { get; }

        /// <summary>
        /// Gets the wrapped FMOD channel handle.<br/>
        /// 래핑된 FMOD 채널 핸들을 가져옵니다.
        /// </summary>
        /// <remarks>
        /// FMOD returns <c>RESULT.ERR_INVALID_HANDLE</c> or <c>RESULT.ERR_CHANNEL_STOLEN</c> for this handle after the playback stops.<br/><br/>
        /// 재생이 멈춘 뒤 FMOD는 이 핸들에 <c>RESULT.ERR_INVALID_HANDLE</c> 또는 <c>RESULT.ERR_CHANNEL_STOLEN</c>을 반환합니다.
        /// </remarks>
        public Channel native { get; }

        /// <summary>
        /// Gets a value indicating whether the playback of this handle has stopped.<br/>
        /// 이 핸들의 재생이 멈췄는지 여부를 가져옵니다.
        /// </summary>
        /// <remarks>FMOD는 외부 스레드에서 실행되기 때문에 이 프로퍼티로 오브젝트가 안전하다고 신뢰하면 안됩니다! 예외만 신뢰가능합니다.</remarks>
        public bool isDisposed => slot == null || Volatile.Read(ref slot.generation) != generation;

        /// <summary>
        /// Occurs once when the playback of this handle stops.<br/>
        /// 이 핸들의 재생이 멈출 때 한 번 발생합니다.
        /// </summary>
        /// <remarks>
        /// Handlers run inside the FMOD channel callback, after the handle has become disposed. The handle passed to them only identifies the playback that stopped.<br/>
        /// FMOD does not allow a handler to stop a channel or to start one that steals another, because that would issue a callback inside a callback.<br/>
        /// A handler added after the playback stopped is ignored.
        /// <br/><br/>
        /// 처리기는 핸들이 해제된 뒤 FMOD 채널 콜백 안에서 실행됩니다. 처리기에 넘기는 핸들은 어느 재생이 멈췄는지 식별하는 데만 쓸 수 있습니다.<br/>
        /// FMOD는 콜백 안에서 콜백을 일으키는 것을 허용하지 않으므로, 처리기에서 채널을 멈추거나 다른 채널을 뺏을 수 있는 재생을 시작하면 안 됩니다.<br/>
        /// 재생이 멈춘 뒤 추가한 처리기는 무시됩니다.
        /// </remarks>
        public event Action<SoundChannel>? onStop
        {
            add
            {
                if (slot != null && value != null)
                    slot.AddStopHandler(generation, value);
            }
            remove
            {
                if (slot != null && value != null)
                    slot.RemoveStopHandler(generation, value);
            }
        }

        Slot GetSlot() => slot ?? throw new ObjectDisposedException(nameof(SoundChannel));



        /// <inheritdoc/>
        public bool Equals(SoundChannel other) => ReferenceEquals(slot, other.slot) && generation == other.generation;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is SoundChannel other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(slot, generation);



        /// <summary>
        /// Determines whether two handles refer to the same playback.<br/>
        /// 두 핸들이 같은 재생을 가리키는지 확인합니다.
        /// </summary>
        public static bool operator ==(SoundChannel left, SoundChannel right) => left.Equals(right);
        /// <summary>
        /// Determines whether two handles refer to different playbacks.<br/>
        /// 두 핸들이 서로 다른 재생을 가리키는지 확인합니다.
        /// </summary>
        public static bool operator !=(SoundChannel left, SoundChannel right) => !left.Equals(right);
    }
}
