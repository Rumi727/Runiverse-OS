# 5. `SoundChannel`과 그룹

> 기준 커밋: `3a2b24b9`. [← 목차](README.md) · 이전: [4. 클립 생성과 데이터](04-clip-creation.md) · 다음: [6. DSP 클록과 믹스 스탬프](06-dsp-clock-and-mix-stamp.md)

[`SoundChannel`](../Runtime/Sounds/SoundChannel.cs#L20)은 클립을 **한 번** 재생하는 세션을 가리키는 핸들(`readonly struct`)입니다. Unity의 `AudioSource`처럼 다시 쓰는 객체가 아닙니다. 재생이 끝나거나 멈추면 그 핸들은 해제되고, 다시 재생하려면 `PlaySound`로 새 채널을 만듭니다. 핸들 뒤의 상태는 시스템이 재사용하므로 채널을 시작해도 할당하지 않습니다.
이 장은 채널이 만들어지는 순서, 끝날 때의 콜백, 위치와 루프, 그리고 채널을 묶는 [`SoundChannelGroup`](../Runtime/Sounds/SoundChannelGroup.cs#L15)을 다룹니다. DSP 클록으로 시작·정지를 예약하는 `SetDelay`는 [6장](06-dsp-clock-and-mix-stamp.md#62-setdelay-클록으로-시작정지-예약)에 있습니다.

- [5.1 `PlaySound`](#51-playsound)
- [5.2 슬롯과 핸들 표](#52-슬롯과-핸들-표)
- [5.3 종료 콜백과 `onStop`](#53-종료-콜백과-onstop)
- [5.4 잠금](#54-잠금)
- [5.5 위치: `timeSample`과 `time`](#55-위치-timesample과-time)
- [5.6 위치 정규화와 루프](#56-위치-정규화와-루프)
- [5.7 클록과 페이드 포인트](#57-클록과-페이드-포인트)
- [5.8 믹싱과 3D 속성](#58-믹싱과-3d-속성)
- [5.9 채널의 DSP 체인](#59-채널의-dsp-체인)
- [5.10 `SoundChannelGroup`](#510-soundchannelgroup)

---

## 5.1 `PlaySound`

```csharp
// Runtime/Sounds/SoundSystem.Play.cs
36  public SoundChannel PlaySound(WaveAudioClip clip, bool paused = false)
    {
38      ValidatePlayableClip(clip);                                              // ①
39      return PlaySoundUnsafe(clip, default, paused);
    }

74  public SoundChannel PlaySound(WaveAudioClip clip, SoundChannelGroup group, bool paused = false)
    {
76      ValidatePlayableClip(clip);
78      ArgumentNullException.ThrowIfNull(group);
80      return group.UseNative(static (channelGroup, state) => state.system.PlaySoundUnsafe(state.clip, channelGroup, state.paused), (system: this, clip, paused));   // ②
    }

91  SoundChannel PlaySoundUnsafe(WaveAudioClip clip, ChannelGroup channelGroup, bool paused)
    {
93      nativeLock.EnterReadLock();
95      try
        {
97          ThrowIfUnavailableUnsafe();
100         return clip.UseNative                                                // ③
            (
102             static (sound, state) => state.system.PlaySoundNativeUnsafe(sound, state.clip, state.channelGroup, state.paused),
103             (system: this, clip, channelGroup, paused)
            );
        }
106     finally
        {
108         nativeLock.ExitReadLock();
        }
    }

112 SoundChannel PlaySoundNativeUnsafe(Sound sound, WaveAudioClip clip, ChannelGroup channelGroup, bool paused)
    {
114     native.playSound(sound, channelGroup, true, out Channel channel).ThrowIfNotOk();   // ④
116     SoundChannel soundChannel;
117     try
        {
119         soundChannel = StartChannel(channel, clip);                           // ⑤
        }
121     catch
        {
124         channel.stop();
125         throw;
        }
128     try
        {
130         soundChannel.spatialBlend = 0;                                        // ⑥
131         if (!paused)
132             channel.setPaused(false).ThrowIfNotOkOfChannel();                 // ⑦
134         return soundChannel;
        }
136     catch
        {
138         soundChannel.Stop();                                                  // ⑧
139         throw;
        }
    }
```

1. ① 클립이 `null`이거나 다른 시스템의 것이면 바로 예외입니다. 한 시스템의 Sound는 다른 시스템에서 재생할 수 없습니다.
2. ② 그룹을 줬으면 그룹의 읽기 잠금 아래에서 진행합니다. 재생 중에 그룹이 해제되지 않습니다. `default`(그룹 없음)는 FMOD가 마스터 그룹으로 보냅니다.
3. ③ 클립의 읽기 잠금을 잡아 재생하는 동안 클립이 해제되지 않게 합니다. ②와 ③의 람다는 `static`이고 필요한 값을 튜플로 받으므로, 채널 하나를 시작할 때 클로저를 할당하지 않습니다.
4. ④ `paused` 인자와 관계없이 **항상 일시 정지 상태로** 채널을 만듭니다. 핸들을 등록하고 속성을 정하는 동안 소리가 새어 나가지 않습니다.
5. ⑤ 채널을 시스템의 핸들 표에 등록하고 종료 콜백을 겁니다([§5.2](#52-슬롯과-핸들-표)). 콜백을 걸기 전에 채널을 빼앗겼으면 `StartChannel`이 등록을 스스로 풀고 `ObjectDisposedException`을 던집니다. 여기서는 네이티브 채널만 멈추고 다시 던집니다.
6. ⑥ `spatialBlend`를 0(2D)으로 둡니다. 클립은 `_3D` 모드로 만들어지므로([4장](04-clip-creation.md#41-생성-경로-한눈에)), 3D로 들리게 하려면 호출자가 값을 올립니다.
7. ⑦ 일시 정지로 요청하지 않았을 때만 재개합니다. `paused: true`로 받아 위치·속도·`SetDelay`를 정한 뒤 `UnPause()`하는 것이 샘플 정확 재생의 기본 순서입니다([6장](06-dsp-clock-and-mix-stamp.md#62-setdelay-클록으로-시작정지-예약)).
8. ⑧ 등록 뒤에 실패하면 핸들로 정지해 종료 콜백이 정상 경로로 등록을 풀게 합니다.

## 5.2 슬롯과 핸들 표

`SoundChannel`은 `readonly struct` **핸들**입니다. 재생 하나의 상태는 시스템이 재사용하는 [`SoundChannel.Slot`](../Runtime/Sounds/SoundChannel.Slot.cs#L15)에 있고, 핸들은 슬롯 참조와 **세대(generation)** 번호만 들고 있습니다. 재생이 끝날 때마다 슬롯의 세대가 하나 올라가므로, 끝난 재생의 핸들은 같은 슬롯이 다음 재생에 쓰여도 그 재생을 가리키지 않습니다. 그래서 이미 데워진 시스템은 채널을 시작할 때 할당하지 않습니다.

```csharp
// Runtime/Sounds/SoundChannel.cs
22  internal SoundChannel(Slot slot, Channel native, WaveAudioClip? clip, int generation)
30  readonly Slot? slot;
31  readonly int generation;
64  public bool isDisposed => slot == null || Volatile.Read(ref slot.generation) != generation;   // ①

// Runtime/Sounds/SoundSystem.Channels.cs
12  static readonly SoundSystem?[] callbackOwners = new SoundSystem?[CONSTANTS.MAX_SYSTEMS];     // ②
13  static readonly CHANNELCONTROL_CALLBACK[] channelCallbacks = [ OnChannelCallback0, …, OnChannelCallback7 ];
29  readonly Lock channelLock = new();
30  ChannelTable channelTable = new(0);                                                         // ③
31  readonly Stack<SoundChannel.Slot> freeSlots = new();

69  SoundChannel StartChannel(Channel native, WaveAudioClip clip)
    {
71      SoundChannel.Slot slot;
72      lock (channelLock)
        {
75          slot = freeSlots.TryPop(out SoundChannel.Slot? freeSlot) ? freeSlot : new SoundChannel.Slot(this);   // ④
76          channelTable.Add(native.handle, slot);
        }
79      SoundChannel channel = slot.Start(native, clip);
83      RESULT result = native.setCallback(channelCallbacks[callbackIndex]);                    // ⑤
84      if (result != RESULT.OK)
        {
86          EndChannel(native.handle);
87          result.ThrowIfNotOkOfChannel();
        }
90      return channel;
    }
```

1. ① `default` 핸들(슬롯 없음)과 끝난 재생의 핸들은 해제된 것으로 봅니다. `default` 핸들의 `system`은 `ObjectDisposedException`입니다.
2. ② FMOD 콜백은 채널 핸들만 넘기고, **다른 FMOD 시스템의 채널 핸들은 값이 같을 수 있습니다.** FMOD는 시스템을 최대 `MAX_SYSTEMS`(8)개까지 허용하므로, 정적 콜백 8개를 두고 시스템마다 하나씩 차지합니다. 어느 콜백이 불렸는지로 어느 시스템의 채널인지 압니다. 시스템은 생성자에서 콜백을 차지하고([`AcquireChannelCallbackUnsafe`](../Runtime/Sounds/SoundSystem.Channels.cs#L36)) 네이티브 해제에 성공한 뒤 돌려줍니다. 9번째 시스템을 만들면 `InvalidOperationException`입니다.
3. ③ 네이티브 핸들 → 슬롯 표입니다. [`ChannelTable`](../Runtime/Sounds/SoundSystem.ChannelTable.cs#L14)은 선형 탐사 개방 주소법 표로, 용량을 `max(16, 2 × maxChannels)` 이상의 2의 거듭제곱으로 잡아 등록·제거가 할당하지 않습니다. 핸들 값은 해석하지 않고 불투명한 키로만 씁니다.
4. ④ 쉬는 슬롯이 없을 때만 새 슬롯을 만듭니다.
5. ⑤ 핸들을 **먼저** 등록한 뒤 콜백을 겁니다. 콜백 설정 뒤에 오는 `END`는 반드시 표에서 핸들을 찾습니다. 콜백을 걸기 전에 채널을 빼앗겼으면 FMOD가 `setCallback`을 거절하므로, 그때는 직접 등록을 풀고 예외를 던집니다. 어느 경우든 `END`를 놓치는 틈이 없습니다.

FMOD의 `setUserData`는 쓰지 않습니다. 이 패키지는 최상단 프레임워크라, `native`로 FMOD를 직접 다루는 사용자가 사용자 데이터를 써야 할 수 있기 때문입니다.

`native`는 공개 속성입니다. 래핑되지 않은 `FMOD.Channel` 기능은 이 핸들로 직접 부릅니다. 채널은 `UseNative`를 두지 않습니다([§5.4](#54-잠금)).

## 5.3 종료 콜백과 `onStop`

```csharp
// Runtime/Sounds/SoundSystem.Channels.cs
179 static RESULT OnChannelCallback(int owner, IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType)
    {
181     if (controlType != CHANNELCONTROL_TYPE.CHANNEL || callbackType != CHANNELCONTROL_CALLBACK_TYPE.END)   // ①
182         return RESULT.OK;
184     Volatile.Read(ref callbackOwners[owner])?.EndChannel(channelControl);
185     return RESULT.OK;
    }

96  void EndChannel(IntPtr handle)
    {
98      SoundChannel.Slot? slot;
99      lock (channelLock)
100         slot = channelTable.Remove(handle);                                    // ②
102     if (slot == null)
103         return;
105     slot.End();                                                                // ③
107     lock (channelLock)
108         freeSlots.Push(slot);                                                  // ④
    }

// Runtime/Sounds/SoundChannel.Slot.cs
91  public void End()
    {
96      lock (stopLock)
        {
98          ended = new SoundChannel(this, native, clip, generation);
99          handlers = onStop;
101         native = default;
102         clip = null;
103         onStop = null;
104         Volatile.Write(ref generation, generation + 1);                        // ⑤
        }
107     handlers.SafeInvoke(ended);                                                // ⑥
    }

// Runtime/Sounds/SoundChannel.Playback.cs
440 public void Stop()
    {
442     RESULT result = native.stop();                                             // ⑦
443     if (result == RESULT.ERR_INVALID_HANDLE || result == RESULT.ERR_CHANNEL_STOLEN)
444         return;
446     result.LogErrorIfNotOk();
    }
```

1. ① 재생이 끝났다는(`END`) 채널 콜백만 처리합니다. 가상 채널 전환 등 다른 콜백은 무시합니다.
2. ② 표에서 핸들을 지웁니다. 지운 호출 하나만 계속하므로, 같은 채널의 `END`가 두 번 오더라도 `onStop`은 한 번입니다.
3. ③ 슬롯의 현재 재생을 끝냅니다.
4. ④ 슬롯을 쉬는 목록에 돌려보내 다음 `PlaySound`가 다시 씁니다.
5. ⑤ 세대를 올립니다. 이 순간부터 이 재생의 모든 핸들은 `isDisposed`이고, 늦게 오는 `onStop` 구독·해지는 무시됩니다.
6. ⑥ `onStop` 처리기를 `stopLock` 밖에서 부릅니다. 처리기마다 예외를 잡아 기록합니다. 처리기에 넘기는 핸들은 **이미 해제된** 핸들이라, 어느 재생이 끝났는지 식별(`==` 비교)하는 데만 쓸 수 있습니다.
7. ⑦ `Stop()`은 네이티브 정지만 합니다. FMOD는 정지한 채널의 `END` 콜백을 `stop()` 안에서 부르므로 **①~⑥이 `Stop()`을 부른 스레드에서 즉시 실행됩니다.** 이미 끝났거나 빼앗긴 채널이면 아무것도 하지 않습니다.

`onStop`이 어느 스레드에서 오는지는 끝난 방식에 따라 다릅니다. FMOD는 채널 콜백을 그 원인이 된 호출(`stop()`, 채널을 빼앗은 `playSound()`, 자연 종료를 처리하는 `update()`)의 스레드에서 부릅니다.

```mermaid
sequenceDiagram
    participant U as 업데이트 스레드
    participant F as FMOD
    participant SS as SoundSystem
    participant SL as Slot
    participant C as 호출자 스레드
    Note over U,SL: 자연 종료 (클립 끝, SetDelay 끝 클록)
    U->>F: native.update() (main은 읽기 잠금 보유)
    F->>SS: OnChannelCallback(END)
    SS->>SL: End() → 세대 증가
    SL->>SL: onStop → 처리기 (업데이트 스레드)
    Note over C,SL: 직접 정지
    C->>F: native.stop()
    F->>SS: OnChannelCallback(END) — stop() 안에서
    SS->>SL: End() → 세대 증가
    SL->>SL: onStop → 처리기 (호출자 스레드)
```

그래서 `onStop` 처리기는 호출 스레드를 가정하지 않아야 합니다. 직접 `Stop()`하는 쪽이 자기 처리기를 원하지 않으면 정지 **전에** 구독을 끊습니다. [`WaveAudioSource.StopChannel`](08-wave-audio-source.md#86-채널-정지와-상실)이 그렇게 합니다.

처리기는 FMOD 콜백 안에서 실행되므로 FMOD 규칙을 따릅니다. 콜백 안에서 채널을 멈추거나, 다른 채널을 빼앗을 수 있는 재생을 시작하면 콜백 안에서 콜백이 일어나며 FMOD는 이를 허용하지 않습니다.

`SoundChannel`에는 `Dispose()`가 없고 시스템 소유 리소스(`ISoundSystemResource`)도 아닙니다. 채널을 끝내는 공개 방법은 `Stop()`입니다. 시스템이 `Reset`/`Dispose`될 때는 [`StopAllChannels`](../Runtime/Sounds/SoundSystem.Channels.cs#L118)가 등록된 채널을 모두 멈추고, `END`가 오지 않은 재생도 끝냅니다. 다시 초기화한 시스템은 같은 핸들 값을 다시 내주므로 표가 비어 있어야 합니다([2장](02-resource-ownership.md)).

## 5.4 잠금

채널의 잠금은 **여러 FMOD 호출을 묶어야 하는 읽기-수정-쓰기**만 보호합니다. FMOD 호출 하나로 끝나는 속성은 잠그지 않고 FMOD에 맡깁니다. 시스템 `nativeLock`도 잡지 않습니다. 채널 핸들이 무효가 되면(재생 끝, 빼앗김, 시스템 해제) FMOD가 `ERR_INVALID_HANDLE`/`ERR_CHANNEL_STOLEN`을 돌려주고, [`ThrowIfNotOkOfChannel`](../Runtime/Sounds/SoundUtility.cs#L15)이 이를 `ObjectDisposedException`으로 바꿉니다. FMOD는 무효 핸들 호출을 안전하게 거절하므로, 끝난 재생의 핸들로 부르는 것도 안전합니다.

잠금은 모두 슬롯에 있는 `System.Threading.Lock`이고, 잠금마다 하나의 불변식만 지킵니다.

| 잠금 | 보호하는 것 |
| --- | --- |
| [`stopLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L27) | 슬롯을 차지한 재생: 세대, `native`, `clip`, `onStop`이 시작·종료 때 함께 바뀜. 처리기 구독·해지는 그 재생이 슬롯을 차지한 동안에만 |
| [`positionLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L37) | 보류 위치와 그 `onUpdate` 구독, 그리고 이를 정하거나 지우는 `setPosition` 호출 |
| [`modeLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L45) | `MODE` 플래그의 읽기-수정-쓰기 (`loop`, `rolloffMode`)와 `loop`가 함께 쓰는 `loopCount` |
| [`loopPointsLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L48) | 루프 지점의 읽기-수정-쓰기 |
| [`distanceLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L51) | 최소·최대 거리의 읽기-수정-쓰기 |
| [`fadePointsLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L54) | 개수를 읽고 점을 읽는 `GetFadePoints`와 점을 바꾸는 호출 |
| [`mixMatrixLock`](../Runtime/Sounds/SoundChannel.Slot.cs#L57) | 크기를 읽고 행렬을 읽는 `GetMixMatrix`와 `SetMixMatrix` |
| 시스템 [`channelLock`](../Runtime/Sounds/SoundSystem.Channels.cs#L29) | 핸들 표와 쉬는 슬롯 목록 |
| 없음 | `frequency`, 위치 읽기, `loopCount`, 루프 지점 읽기, `volume`, `pitch`, `mute`, `isPaused`, `priority`, `spatialState`, `spatialBlend`, `GetDSPClock`, `SetDelay`, DSP 체인 등 단일 호출 |

`END` 콜백은 `channelLock`과 `stopLock`을 잡습니다. FMOD는 콜백을 내부 잠금을 든 채 부를 수 있으므로, **이 두 잠금을 든 채 FMOD를 부르지 않습니다.** 그렇지 않으면 콜백 스레드와 교착할 수 있습니다. 나머지 잠금은 콜백이 잡지 않으므로 FMOD 호출을 감쌉니다. 잠금끼리 겹쳐 잡는 곳은 없습니다.

슬롯이 다음 재생에 쓰여도 잠금은 그대로라서, 끝난 재생의 핸들과 새 재생의 핸들이 같은 잠금을 잠깐 함께 쓸 수 있습니다. 끝난 핸들의 FMOD 호출은 무효 핸들로 바로 실패하므로 정확성에는 영향이 없습니다.

## 5.5 위치: `timeSample`과 `time`

```csharp
// Runtime/Sounds/SoundChannel.Playback.cs
129 public double time
    {
        get
        {
133         native.getPosition(out uint sample, TIMEUNIT.PCM).ThrowIfNotOkOfChannel();
134         return sample / GetTimeFrequency().Abs();                                 // ①
        }
136     set => SetTimeSample(value * GetTimeFrequency().Abs());
    }

139 float GetTimeFrequency()
    {
141     if (clip != null)
142         return clip.frequency;                                                    // ②
144     native.getFrequency(out float frequency).ThrowIfNotOkOfChannel();
145     return frequency;
    }
```

1. ① 위치의 단위는 **클립의 PCM 샘플**입니다. 초로 바꿀 때도 클립 기준입니다.
2. ② 채널의 현재 재생 주파수(`frequency`, 속도를 바꾸면 달라짐)가 아니라 클립의 원래 주파수로 나눕니다. 그래서 2배속으로 재생해도 `time`은 "클립 안에서의 초"입니다.

위치 쓰기는 FMOD가 거절할 수 있습니다.

```csharp
// Runtime/Sounds/SoundChannel.Playback.cs
148 void SetTimeSample(double value)
    {
150     if (!TryNormalizeTimeSample(ref value))                                    // ①
151         return;
153     Slot owner = GetSlot();
154     uint sample = value.RoundToUInt();
156     lock (owner.positionLock)
        {
158         RESULT result = native.setPosition(sample, TIMEUNIT.PCM);
159         if (result == RESULT.ERR_NOTREADY)                                     // ②
            {
161             owner.SetPendingTimeSampleUnsafe(native, generation, sample);      // ③
162             return;
            }
165         owner.ClearPendingTimeSampleUnsafe(generation);                        // ④
166         result.ThrowIfNotOkOfChannel();
        }
    }

// Runtime/Sounds/SoundChannel.Slot.cs
113 public void SetPendingTimeSampleUnsafe(Channel native, int generation, uint sample)
    {
116     if (Volatile.Read(ref this.generation) != generation)                     // ⑤
117         return;
119     if (!hasPendingTimeSample)
120         system.onUpdate += retryPendingTimeSample;
122     pendingTimeSample = sample;
123     pendingNative = native;
124     pendingGeneration = generation;
125     hasPendingTimeSample = true;
    }

140 void RetryPendingTimeSample()
    {
142     lock (positionLock)
        {
144         if (!hasPendingTimeSample)
145             return;
147         RESULT result = pendingNative.setPosition(pendingTimeSample, TIMEUNIT.PCM);
148         if (result == RESULT.ERR_NOTREADY)
149             return;                                                            // ⑥
151         hasPendingTimeSample = false;
152         system.onUpdate -= retryPendingTimeSample;
155         if (result == RESULT.ERR_INVALID_HANDLE || result == RESULT.ERR_CHANNEL_STOLEN)
156             return;                                                            // ⑦
158         result.ThrowIfNotOk();
        }
    }
```

1. ① 루프 여부에 따라 값을 범위 안으로 옮깁니다([§5.6](#56-위치-정규화와-루프)). 길이가 0이면 아무것도 하지 않습니다.
2. ② NONBLOCKING 스트림([4장 §4.3](04-clip-creation.md#43-createstream-nonblocking으로-열고-기다리기))은 앞선 위치 변경을 처리하는 동안(`SETPOSITION` 상태) Sound 명령에 `ERR_NOTREADY`를 돌려줍니다. 빠르게 탐색을 반복하면 자주 나옵니다.
3. ③ 오류를 던지는 대신 **마지막 요청 값**을 기억하고, 보류가 처음 생길 때만 시스템의 [`onUpdate`](03-threads-and-locks.md#33-update와-onupdate)에 재시도를 구독합니다. 이미 보류 중에 다시 탐색하면 구독은 그대로 두고 값만 덮어씁니다. 그래서 "보류 값이 있음"과 "구독 하나"가 `positionLock` 아래에서 함께 움직입니다. 재시도 델리게이트는 슬롯이 처음 만들어질 때 한 번만 만듭니다.
4. ④ 성공(또는 다른 오류)이면 이 재생의 이전 보류를 버리고 구독을 해지합니다. 새 위치가 이겼기 때문입니다.
5. ⑤ 이미 끝난 재생은 보류를 남기지 않습니다. 남기면 같은 슬롯을 쓰는 다음 재생에 위치가 적용될 수 있습니다.
6. ⑥ 재시도는 `Update`가 `onUpdate`를 부를 때마다 실행됩니다. 아직 준비되지 않았으면 다음 업데이트에서 다시 시도하고, 그 밖의 결과면 스스로 구독을 해지합니다. 재시도 중 예외는 `SafeInvoke`가 기록합니다.
7. ⑦ 준비되기 전에 재생이 끝났으면 적용할 곳이 없으므로 조용히 버립니다. 보류는 기억해 둔 네이티브 핸들로 재시도하므로, 그 사이 슬롯이 다음 재생에 쓰여도 새 재생의 위치를 바꾸지 않습니다. 종료 콜백은 `positionLock`을 잡지 않고, 보류는 이렇게 재시도가 스스로 정리합니다.

`onUpdate`는 시스템마다 따로 있으므로 재시도는 자기 시스템의 업데이트에서만 돕니다. `onUpdate`가 필드형 이벤트라 `positionLock`을 든 채 구독·해지해도 업데이트 스레드와 교착하지 않습니다([3장 §3.3](03-threads-and-locks.md#33-update와-onupdate) ③).

## 5.6 위치 정규화와 루프

```csharp
// Runtime/Sounds/SoundChannel.Playback.cs
170 bool TryNormalizeTimeSample(ref double value)
    {
172     uint samples = this.samples;
173     if (samples == 0)
174         return false;
176     native.getMode(out MODE mode).ThrowIfNotOkOfChannel();
177     bool loop = mode.HasFlag(MODE.LOOP_NORMAL) || mode.HasFlag(MODE.LOOP_BIDI);
179     if (loop)
        {
181         native.getLoopPoints(out uint start, TIMEUNIT.PCM, out uint end, TIMEUNIT.PCM).ThrowIfNotOkOfChannel();
182         if (value >= end)
183             value = value.Repeat(start, end);                                // ①
184         else if (value < 0)
185             value = value.Repeat(0, end);                                    // ②
        }
187     else
188         value = value.Clamp(0, samples - 1);                                 // ③
190     return true;
    }
```

1. ① 루프 끝을 넘은 값은 루프 구간 `[start, end)` 안으로 감습니다. 루프가 한 바퀴 이상 돈 위치로 해석합니다.
2. ② 음수는 `[0, end)`로 감습니다.
3. ③ 루프가 아니면 마지막 샘플까지로 자릅니다.

정규화는 모드와 루프 지점을 잠금 없이 읽습니다. 그 사이 다른 스레드가 루프 설정을 바꾸면 바뀌기 전이나 후의 값 중 하나로 정규화됩니다.

> **관찰된 동작:** 루프 채널에서 `end` 이상은 `[loopStart, loopEnd)`로, 음수는 `[0, loopEnd)`로 감깁니다([`#L182-L185`](../Runtime/Sounds/SoundChannel.Playback.cs#L182-L185)). 두 경우의 구간 시작이 다릅니다.

루프 속성은 다음과 같습니다.

| 멤버 | 동작 |
| --- | --- |
| [`loop`](../Runtime/Sounds/SoundChannel.Playback.cs#L216) | `MODE`의 루프 플래그를 `LOOP_NORMAL`/`LOOP_OFF`로 바꾸고 `loopCount`를 `-1`(무한)/`0`으로 함께 설정 |
| [`loopSampleRange`](../Runtime/Sounds/SoundChannel.Playback.cs#L259) | `start ∈ [0, samples−2]`, `end ∈ [start+1, samples−1]`로 맞춰 설정. 샘플이 1개 이하면 무시 |
| `loopStartSample` / `loopEndSample` | 한쪽만 바꾸고 다른 쪽과 겹치지 않게 자름 |
| `loopRange` / `loopStart` / `loopEnd` | 초 단위. 클립 주파수로 샘플로 바꿔 위와 같은 규칙 |

## 5.7 클록과 페이드 포인트

| 멤버 | FMOD 함수 | 비고 |
| --- | --- | --- |
| [`GetDSPClock()`](../Runtime/Sounds/SoundChannel.Playback.cs#L457) | `getDSPClock` | `(채널 클록, 부모 클록)`. 예약에는 부모(마스터) 클록을 씀 |
| [`SetDelay` / `GetDelay`](../Runtime/Sounds/SoundChannel.Playback.cs#L479) | `setDelay` / `getDelay` | [6장 §6.2](06-dsp-clock-and-mix-stamp.md#62-setdelay-클록으로-시작정지-예약) |
| [`AddFadePoint`](../Runtime/Sounds/SoundChannel.Playback.cs#L508) | `addFadePoint` | 부모 DSP 클록 위치의 볼륨 점. 점 사이는 선형 보간 |
| [`SetFadePointRamp`](../Runtime/Sounds/SoundChannel.Playback.cs#L528) | `setFadePointRamp` | 현재 볼륨에서 지정 클록까지 램프 |
| [`RemoveFadePoints`](../Runtime/Sounds/SoundChannel.Playback.cs#L548) | `removeFadePoints` | 구간의 점 제거 |
| [`GetFadePoints`](../Runtime/Sounds/SoundChannel.Playback.cs#L564) | `getFadePoints` | 개수를 먼저 읽고 배열을 할당해 다시 읽음 |

## 5.8 믹싱과 3D 속성

대부분 FMOD 함수 하나의 얇은 래퍼입니다. 값을 바꾸는 곳만 적습니다.

| 멤버 | 범위 처리 |
| --- | --- |
| `priority` | `[0, 256]`으로 자름 |
| `volume`, `pitch`, `mute`, `volumeRamp`, `lowPassGain`, `audibility`(읽기) | 그대로 |
| `panStereo` | 쓰기 전용 (`setPan`) |
| `reverbWetLevel[instance]` | 리버브 인스턴스별 wet 레벨. 접근할 때마다 작은 접근자 객체를 새로 만듦(구조체를 돌려주는 속성의 인덱서에는 대입할 수 없어 클래스로 둠) |
| `SetInputMixLevels`, `SetOutputMixLevels`, `SetMixMatrix`/`GetMixMatrix` | 그대로 |
| [`spatialState`](../Runtime/Sounds/SoundChannel.Spatial.cs#L17) | 위치·속도. 성분이 0 또는 정규 `float`가 아니면(NaN, 무한대, 비정규 수) `ArgumentException` |
| `minMaxDistance`, `minDistance`, `maxDistance` | 최대 ≥ 최소가 되게 자름 |
| `rolloffMode` | `MODE`의 감쇠 플래그를 바꿈. `SoundRolloffMode` 4종 |
| `spatialBlend` | `[0, 1]` |
| `dopplerLevel` | `[0, 5]` |
| `spread` | `[0, 360]` |
| `SetOcclusion` | 두 값 모두 `[0, 1]` |
| `SetConeSettings`, `coneOrientation` | 그대로 |

시스템의 리스너는 [`SoundSystem.listeners`](../Runtime/Sounds/SoundSystem.Listeners.cs#L9)로 설정합니다. 인덱스마다 `AudioSpatialState`를 읽고 쓰며, 같은 벡터 검사를 합니다. 에디터에서 리스너를 맞추는 코드는 [9장](09-resources-and-editor.md#93-에디터-리스너-동기화)에 있습니다.

## 5.9 채널의 DSP 체인

[`dsps`](../Runtime/Sounds/SoundChannel.DSP.cs#L9)는 채널에 붙은 DSP 목록입니다.

- `Add(dsp, index)` / `Remove(dsp)` / `IndexOf(dsp)`: 다른 시스템의 DSP면 `ArgumentException`. `index`는 [`DSPIndex`](../Runtime/Sounds/Processing/DSPIndex.cs#L5)의 `head`/`fader`/`tail`입니다.
- `dsps`는 채널 핸들을 감싼 구조체를 돌려주므로 접근해도 할당하지 않습니다. 잠금 없이 FMOD 호출 하나씩으로 동작합니다.
- `this[index]`: FMOD에서 그 위치의 DSP를 읽어 관리 래퍼를 찾습니다. 범위 밖 `index`면 `ArgumentOutOfRangeException`, FMOD 내장 페이더처럼 **래퍼가 없는 DSP**면 `InvalidOperationException`입니다.
- DSP를 채널에서 떼어도 DSP는 해제되지 않습니다. DSP의 수명은 [7장](07-dsp-wrappers.md)대로 따로 관리합니다.

## 5.10 `SoundChannelGroup`

`SoundChannelGroup`은 FMOD `ChannelGroup`의 수명만 보호하는 얇은 래퍼입니다.

| 멤버 | 동작 |
| --- | --- |
| [`SoundSystem.CreateChannelGroup(name)`](../Runtime/Sounds/SoundSystem.CreateChannelGroup.cs#L24) | 그룹을 만들어 등록. 래퍼 생성이 실패하면 네이티브 그룹을 해제 |
| [`PlaySound(clip, group, paused)`](../Runtime/Sounds/SoundSystem.Play.cs#L74) | 그 그룹으로 출력되는 채널 생성 |
| [`SoundChannel.SetChannelGroup(group)`](../Runtime/Sounds/SoundChannel.Group.cs#L26) | 재생 중인 채널을 다른 그룹으로 옮김 |
| [`AddGroup(child, propagateDSPClock)`](../Runtime/Sounds/SoundChannelGroup.Hierarchy.cs#L30) | 자식 그룹 연결. 두 그룹을 핸들 순서로 잠금([2장 §2.7](02-resource-ownership.md#27-리소스-쪽-잠금-usenative와-execute)) |
| [`AddDSP` / `RemoveDSP`](../Runtime/Sounds/SoundChannelGroup.DSP.cs#L24) | 그룹 DSP 체인 |
| `UseNative`, `Execute` | [2장 §2.7](02-resource-ownership.md#27-리소스-쪽-잠금-usenative와-execute) |
| `Dispose()` | 그룹만 해제. FMOD는 그 그룹에 들어오던 채널과 그룹을 마스터 그룹으로 옮기며, 그 래퍼들은 해제하지 않음 |

래퍼는 부모·자식 관계, 순환, 재부모화를 관리 코드에서 추적하지 않습니다. 잘못된 계층 요청의 결과는 FMOD가 돌려주는 오류를 따릅니다. 볼륨 같은 그룹 속성은 아직 래핑되어 있지 않으므로 `UseNative`로 부릅니다.
