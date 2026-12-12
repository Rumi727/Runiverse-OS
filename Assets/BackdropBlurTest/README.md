# 월드 스페이스 UI Toolkit 배경 블러 실험

UI Toolkit 커스텀 셰이더(`-unity-material`)로 월드 스페이스 패널 뒤의 3D 월드를 흐리게 할 수 있는지 확인한 실험입니다.
기준 버전: Unity `7000.0.0a23`, URP 17.7.

## 구성

- `BackdropBlurFeature`: 투명 오브젝트를 그리기 직전의 카메라 화면으로 블러 피라미드(13탭 다운샘플 밉 체인)를 만들어 전역 텍스처 `_BackdropBlurTexture`로 내보내는 Renderer Feature입니다. 쓰려면 URP Renderer 에셋에 직접 추가해야 합니다.
- `Backdrop Blur.shadergraph`, `BackdropBlur.hlsl`: UI Shader Graph입니다. `Radius`(화면 픽셀)에 맞는 밉 레벨을 골라 3×3 텐트로 읽고, 요소의 `background-color`를 틴트로 섞습니다. 반경과 상관없이 샘플은 9개입니다.
- `Tools > Backdrop Blur Test > Create Test Scene`: 색 큐브 격자 앞에 월드 스페이스 패널을 두는 테스트 씬을 만듭니다.

## 결과

- 동작합니다. 반경을 크게 키워도 깨지지 않고 부드럽게 흐려집니다.
- 처음에는 `_CameraOpaqueTexture`를 7×7로 직접 샘플링했는데, 간격을 넓히면 그림이 겹쳐 찍혀서 피라미드 방식으로 바꿨습니다.
- 피라미드를 투명 오브젝트보다 먼저 찍으므로 파티클, 반투명 오브젝트, 같은 패널의 다른 UI는 블러에 들어가지 않습니다. 같은 패널에서 유리 뒤에 있는 UI는 비치지 않고 가려집니다.

## UI끼리의 백드롭 블러 (실현 가능성만 기록)

월드 스페이스에서는 USS `backdrop-filter`가 꺼집니다. `SyncBackdropFilterState`의 조건 때문입니다.

```csharp
bool flag = owner.hasBackdropFilter && !renderTreeManager.drawInCameras && !renderData.isNestedRenderTreeRoot;
```

그래도 아래 이유로, 필터가 걸린 컨테이너 안쪽에서는 이 조건만 풀면 UI끼리의 백드롭이 동작할 가능성이 높습니다.

- 월드 패널(`drawInCameras`)도 `filter`가 걸린 요소의 하위 트리는 `RenderNestedTrees()`에서 카메라 밖에서 렌더 텍스처에 먼저 그립니다. 그동안 `RenderTexture.active`는 그 텍스처입니다.
- `BackdropFilterHelper.GenerateBackdropFilterTexture`에는 중첩 트리 안의 백드롭을 캡처하는 분기가 이미 있고, 화면 스페이스에서 쓰이고 있습니다.

생각해 둔 구성은 다음과 같습니다.

1. UI 전체를 효과 없는 `filter`(예: `opacity(1)`)가 걸린 컨테이너로 감싸서 중첩 트리로 만듭니다.
2. Harmony로 위 조건을 "중첩 트리 안이면 허용"으로 바꿉니다. 판별은 `renderData.renderTree.rootRenderData.isNestedRenderTreeRoot`로 합니다. 중첩 트리 밖에 있는 백드롭 요소는 여전히 꺼져 있어야 합니다.
3. 컨테이너의 필터 결과가 월드에 그려질 때 이 실험의 셰이더로 그 아래에 월드 블러를 깝니다.

확인하지 못한 것:

- 필터 결과를 그리는 사각형에 컨테이너의 `-unity-material`이 적용되는지 모릅니다. 적용되지 않으면 3번이 막힙니다.
- 결과 텍스처에는 알파만 있어서 유리와 일반 반투명 UI를 구분할 수 없습니다. "반투명한 UI 아래에는 전부 월드 블러"를 규칙으로 정하면 마스크 없이 해결됩니다.
