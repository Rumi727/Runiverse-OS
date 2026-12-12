# 7. 스레드와 잠금

> 기준 커밋: `440c549c`. [← 목차](README.md) · 이전: [6. 명령과 생명주기](06-commands-lifecycle.md) · 다음: [8. 에디터 프리뷰](08-editor-preview.md)

NBS 재생에는 최소 다섯 종류의 스레드가 관여합니다. 이 장은 **어떤 코드가 어느 스레드에서 도는지**, 그리고 교착 상태를 피하기 위해 지키는 **잠금 순서**를 한곳에 모읍니다.

## 7.1 스레드 지도

```mermaid
flowchart TB
    subgraph main["Unity 메인 스레드"]
        m1["NoteBlockSource 속성·명령<br/>Play / Pause / tempo= / time= …"]
        m2["OnEnable / OnDisable / Update(spatialState)"]
        m3["UI: NBSNoteGridView.Update (Every 0)<br/>인스펙터, 툴바"]
        m4["DisposeQueue (프레임당 ~10 ms)"]
    end
    subgraph pool["스레드풀"]
        p1["NoteBlockClip.LoadAsync<br/>(파일 읽기 + NBSMap 빌드)"]
    end
    subgraph nbs["Runiverse OS NBS Playback (0.1 s)"]
        w1["NBSPlaybackWorker.Run<br/>→ 스케줄러마다 IClient.Tick"]
    end
    subgraph fu["Runiverse OS FMOD Update (10 ms)"]
        u1["SoundSystem.Update<br/>(nativeLock 읽기 잠금 보유)"]
        u2["onUpdate → NoteBlockSource.SyncTimeToMixer"]
        u3["채널 END 콜백 → SoundChannel.onStop<br/>→ 스케줄러 RemoveVoice"]
    end
    subgraph mixer["FMOD 믹서 스레드"]
        x1["블록 믹스<br/>→ 믹스 스탬프 기록(seqlock)"]
        x2["SetDelay된 채널을 정확한 샘플에서 시작·정지"]
    end
    m1 -->|명령| w1
    w1 -->|PlaySound / SetDelay| x2
    x1 -->|스탬프| u2
    u1 --> u2
    u1 --> u3
```

| 스레드 | 주기 | 여기서 도는 NBS 관련 코드 |
| --- | --- | --- |
| 메인 | 프레임 | 모든 공개 속성·명령(보통), `Update`의 3D 상태, 리로드 교체, UI 갱신 |
| 스레드풀 | 로드 시 | `NoteBlockClip.LoadAsync`의 읽기·맵 빌드(2장) |
| NBS Playback | `workerInterval` 또는 `Signal` | `Tick` → `Query` → `CreateVoiceUnsafe` (4장) |
| FMOD Update | 10 ms | `SyncTimeToMixer`(3장), `onStop`(Voice 목록 정리), 보류 `timeSample` 재시도 |
| FMOD 믹서 | 블록 | 믹스 스탬프 쓰기, 예약된 채널 시작·정지 |

공개 API는 메인 스레드 전용이 아닙니다. 내부 상태는 모두 아래 잠금으로 보호합니다. 단, `MonoBehaviour` 생명주기와 `transform` 접근은 Unity 규칙대로 메인 스레드에서 합니다.

## 7.2 잠금 목록

| 잠금 | 소유자 | 종류 | 보호 대상 |
| --- | --- | --- | --- |
| `playingLock` | `RuniAudioSource` (public) | `ReaderWriterLockSlim`, 재귀 허용 | 재생 상태, 보간 기준점, `_clockAnchor`, `anchorAdvances`, `scheduler`/`bank`/`scope` 필드 |
| `gate` | `NBSVoiceScheduler` | `Lock` | Voice와 커서를 함께 바꾸는 명령과 `Tick`: 커서, committedRate, timeline 교체, Voice 재계산, `isDisposed` |
| `mixLock` | `NBSVoiceScheduler` | `Lock` | 믹스 값 변경 ↔ 새 Voice의 믹스 적용·등록 |
| `voiceLock` | `NBSVoiceScheduler` | `Lock` | `voices` 목록만 |
| (`Interlocked`) | `NBSVoiceScheduler` | 잠금 없음 | `generation`, `resyncRequest` |
| worker `gate` | `NBSPlaybackWorker` (static) | `Lock` | 클라이언트 목록, 스레드 참조 |
| `gate` | `NBSPreviewTransport` | `Lock` | 앵커, 그리고 앵커와 함께 읽는 재생 플래그 |
| `nativeLock` | `SoundSystem` | `ReaderWriterLockSlim`, 재귀 허용 | FMOD 호출(읽기) ↔ Reset/Dispose(쓰기) |
| `channelLock` | `SoundSystem` | `Lock` | 채널 핸들 표와 쉬는 슬롯. `END` 콜백이 잡으므로 든 채 FMOD를 부르지 않음 |
| `stopLock`, `positionLock` 등 | `SoundChannel` 슬롯 | `Lock` | 슬롯을 차지한 재생, 보류 위치 등 여러 FMOD 호출로 된 읽기-수정-쓰기. `onStop` 처리기는 이 잠금들 밖에서 불림 |
| (seqlock) | 믹스 스탬프 | 잠금 없음 | 스탬프 3필드 |

## 7.3 잠금 순서

```mermaid
flowchart LR
    A["playingLock<br/>(트랜스포트)"] --> B["scheduler gate"] --> M["mixLock"] --> C["voiceLock"]
    B --> D["SoundSystem.nativeLock<br/>(Execute, 채널 호출)"]
    M --> D
    A --> M
    A --> D
    style C fill:#dcfce7
```

**규칙: 왼쪽 잠금을 쥔 채 오른쪽을 잡을 수 있지만, 반대 방향은 안 됩니다.**

1. **트랜스포트 → 스케줄러**: `NoteBlockSource`는 `playingLock` 쓰기 잠금을 쥔 채 `scheduler.OnRateChanged()` 등을 부르고, 명령은 그 안에서 `gate`를 잡습니다. 그래서 `Tick`은 **`gate` 밖에서 트랜스포트를 읽습니다**([4.5](04-worker-scheduling.md#45-tick-워커-한-번의-순회-줄-단위)). `Resync()`는 잠금을 잡지 않으므로 이 순서와 관계없습니다.
2. **스케줄러 → 사운드 시스템**: `gate` 안에서 `PlaySound`, `SetDelay` 같은 FMOD 호출(`nativeLock` 읽기)을 합니다.
3. **`mixLock`은 `gate` 안쪽**입니다. 워커는 `gate` 안에서 Voice 하나를 만들 때만 잠깐 잡고, 믹스 속성은 `gate` 없이 `mixLock`만 잡습니다. 그래서 매 프레임 들어오는 `spatialState`가 워커의 다시 맞추기 전체를 기다리지 않습니다([6.9](06-commands-lifecycle.md#69-믹스-속성)).
4. **`voiceLock`은 막다른 잠금**입니다. 그 안에서는 다른 잠금을 잡지 않고 목록만 조작합니다. 그래서 `nativeLock` 읽기를 쥔 업데이트 스레드의 `onStop`에서도 안전하게 잡을 수 있습니다. `onStop`이 `gate`를 잡으면 `gate → nativeLock`과 순서가 반대가 됩니다.

### 낙관적 검사: `generation`

규칙 1 때문에 `Tick`이 트랜스포트를 읽는 순간과 `gate`를 잡는 순간 사이에 틈이 생깁니다. 그 틈에 명령이 끼어들면 `Tick`이 읽은 값은 낡은 값입니다.

```mermaid
sequenceDiagram
    participant W as 워커 (Tick)
    participant M as 메인 (tempo=)
    participant S as scheduler gate
    W->>W: g = generation (=7)
    W->>W: tempo, anchor 읽기 (옛 값)
    M->>M: playingLock 쓰기, MoveAnchor
    M->>S: lock(gate): generation = 8, 재계산
    M->>W: Signal()
    W->>S: lock(gate): g(7) != generation(8) → 이번 순회 폐기
    W->>W: 대기 → 즉시 깸 → 새 값으로 다시 순회
```

잠금을 하나 더 두는 대신 **세대 번호 하나로 틈을 감지하고 버리는** 방식입니다. 명령은 끝에서 `Signal()`을 부르므로 버린 순회는 곧 다시 실행됩니다.

`Resync`는 `gate`를 잡지 않고 `resyncRequest`와 `generation`을 `Interlocked`로 올리기만 합니다. 두 값은 각각 단조 증가하는 수라 함께 바뀌어야 할 상태가 없기 때문입니다. 그래서 `gate`를 잡는 명령도 `generation`을 `Interlocked`로 올립니다. 그렇지 않으면 잠금 밖의 증가와 겹쳐 한쪽이 사라질 수 있습니다. 다시 맞추기는 워커가 `gate` 안에서 합니다([4.5 ⑥](04-worker-scheduling.md#45-tick-워커-한-번의-순회-줄-단위)).

### 교착 상태 회피: `SyncTimeToMixer`의 `TryEnterWriteLock(0)`

FMOD 업데이트 스레드는 `nativeLock` **읽기 잠금을 쥔 채** `onUpdate`를 부릅니다. `ReaderWriterLockSlim`은 쓰기 대기자가 있으면 새 읽기 요청을 막습니다. 그래서 다음 세 스레드가 만나면 교착 상태가 됩니다.

| 스레드 | 쥔 것 | 기다리는 것 |
| --- | --- | --- |
| FMOD Update | `nativeLock` 읽기 | `playingLock` 쓰기 (`SyncTimeToMixer`) |
| 메인 (`tempo=`) | `playingLock` 쓰기 | `nativeLock` 읽기 (`TryGetNextMixClock`) — 대기 중인 writer 뒤에 줄 섬 |
| 리셋 호출자 | `lifecycleLock` | `nativeLock` 쓰기 (Update가 끝나길) |

그래서 `SyncTimeToMixer`는 `playingLock`을 **기다리지 않고 시도만** 합니다. 실패하면 그 블록은 건너뛰고 다음 블록에서 따라잡습니다([3.5](03-clock-anchor.md#35-믹서를-따라가기-synctimetomixer)). FMOD 패키지의 `WaveAudioSource`도 같은 스레드에서 업그레이드 가능 읽기 잠금을 씁니다.

## 7.4 해제와 경쟁

- **스케줄러 해제 중의 `Tick`:** 워커는 클라이언트 목록을 복사해서 돌기 때문에, `Dispose`가 `Unregister`한 직후에도 한 번 더 `Tick`이 올 수 있습니다. `Dispose`는 `gate` 안에서 `isDisposed = true`로 두고 `generation`을 올려 막습니다. `gate`를 잡는 명령과 `Tick`은 `isDisposed`를 먼저 확인합니다. 잠금이 없는 `Resync`는 확인하지 않고 요청 수만 올리며, 해제된 스케줄러의 `Tick`이 그 요청을 무시합니다.
- **`ObjectDisposedException`:** 채널은 언제든 끝나거나(리셋, FMOD가 회수) 해제될 수 있습니다. Voice를 다루는 모든 루프가 이 예외를 잡아 `RemoveVoice`로 정리합니다.
- **리로드 교체:** `ReloadCore`는 새 스케줄러를 `playingLock` 안에서 넣고, 옛 스케줄러는 잠금 밖에서 해제합니다([6.10](06-commands-lifecycle.md#610-리로드와-생명주기-noteblocksource)). 해제는 모든 채널을 멈추는 작업이라, 잠금 밖으로 빼서 `playingLock`을 쥐는 시간을 짧게 합니다.
- **맵 교체:** `NoteBlockClip.map`은 `Volatile` 읽기/쓰기로 통째 교체되는 불변 객체입니다. 워커는 잠금 없이 읽고, 참조가 바뀐 것을 보면 새 타임라인을 만듭니다(2장, 4장).
