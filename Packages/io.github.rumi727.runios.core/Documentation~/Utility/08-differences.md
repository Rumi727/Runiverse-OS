# 8. 차이와 기존 문서

> 기준 커밋: `571e2110`. [← 목차](README.md) · 이전: [7. 함수 모음](07-function-collections.md)

유틸리티 영역에는 기존 README가 없습니다. 이 장은 주석·설정이 현재 코드와 다른 곳, 이 문서에 "관찰된 동작"으로 적은 항목, 사용처가 없는 공개 멤버를 모읍니다. 코드와 주석은 고치지 않았습니다.

- [8.1 주석·설정과 코드가 다른 곳](#81-주석설정과-코드가-다른-곳)
- [8.2 관찰된 동작 목록](#82-관찰된-동작-목록)
- [8.3 사용처가 없는 공개 멤버](#83-사용처가-없는-공개-멤버)

## 8.1 주석·설정과 코드가 다른 곳

| 위치 | 주석·설정 | 코드 |
| --- | --- | --- |
| [`RuniPlayerLoop`](../../Runtime/LowLevel/RuniPlayerLoop.cs#L9) 클래스 XML (9행) | 등록된 이벤트는 Play 모드가 끝나면 자동으로 해제 | 해제하는 코드가 없습니다. 구독자가 직접 뺍니다([4.2절](04-execution-helpers.md#42-runiplayerloop)) |
| [`AttributedTypeRegistry.DirectRegisterRange`](../../Runtime/Reflection/AttributedTypeRegistry.cs#L134) XML (134행) | 등록 잠금을 해제한 뒤 `onChanged` 발생 | 잠금이 없습니다. 등록 부분은 이름 없는 중괄호 블록으로만 감싸져 있습니다(142–153행) |
| [`OrderByTypes`](../../Runtime/Reflection/ReflectionUtility.cs#L116) 안의 주석 (116–119행) | 1차 정렬 키는 인터페이스가 아닌지 여부 | 실제 첫 키는 `void`·`object`·`ValueType`이 아닌지이고, 인터페이스 여부는 넷째입니다(144–148행). 메서드 XML(98행)은 코드와 맞습니다 |
| [`AssemblyInfo.cs`](../../Runtime/AssemblyInfo.cs#L5) | 어셈블리 `RuniOS.Patches`에 `InternalsVisibleTo` | 그 이름의 어셈블리가 없습니다. core.editor의 패치 어셈블리 이름은 `RuniOS.Editor.Patches`입니다 |

## 8.2 관찰된 동작 목록

| 항목 | 절 |
| --- | --- |
| `AttributedTypeRegistry.RegisterRange(ReadOnlySpan<Type>)`가 잘못된 타입에서 예외 없이 `return`하고 `onChanged`를 부르지 않음 | [1.4](01-type-registry.md#14-attributedtyperegistry의-저장-구조와-등록) |
| `AsyncTask.Dispose`가 정상 완료에도 `cancelEvent`를 부르고 토큰을 취소함 | [4.3](04-execution-helpers.md#43-asynctask와-progresstask) |
| `Debug`가 사용자 중첩 타입의 로그에 바깥 타입 이름을 붙임 | [5.1](05-diagnostics.md#51-debug) |
| `SerializableNullable<T>.Equals(object)`가 다른 `SerializableNullable<T>`에 `false` | [6.1](06-serializable-structs.md#61-serializablenullablet) |
| `SerializableNullableConverter.WriteJson`이 쓸 때마다 예외를 낼 것으로 읽힘(실행 확인 안 함) | [6.1](06-serializable-structs.md#61-serializablenullablet) |
| `VersionRange < Version`의 본문이 `>`와 같음 | [6.3](06-serializable-structs.md#63-version과-versionrange) |
| `MathUtility.Sign(0)`이 `1` | [7.1](07-function-collections.md#71-수학) |
| 32비트에서 `nuintMaxSize`가 2³¹ | [7.1](07-function-collections.md#71-수학) |
| `GuidUtility.ToByte` 등이 `MaxValue`로 나눈 나머지라 `MaxValue`가 나오지 않음 | [7.1](07-function-collections.md#71-수학) |

## 8.3 사용처가 없는 공개 멤버

저장소 전체를 텍스트로 검색한 결과입니다.

| 멤버 | 비고 |
| --- | --- |
| `AttributedTypeRegistry.Resolve`·`TryResolve`의 `predicate` 매개변수 | 넘기는 곳 없음 |
| `AttributedTypeRegistry.registeredEntries` | 클래스 밖에서 읽는 곳 없음 |
| `TypeRegistry.Register`·`RegisterRange`(직접 호출) | 등록은 모두 생성 코드가 함 |
| `RuniPlayerLoop.UnregisterAll` | |
| `AsyncTask.asyncTasks`, `asyncTaskAdd`, `asyncTaskRemove` | 구독·열거하는 곳 없음 |
| `VersionRange.Contains`, `Version`·`VersionRange` 비교 연산자 | |
| `Overridable<T>`, `ConditionalUniObjectTable<TKey, TValue>`, `TypeHandlerAttribute` | 타입 자체를 쓰는 곳 없음 |
