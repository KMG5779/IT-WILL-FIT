# IT WILL FIT — 핵심 기술 및 문제 해결

> 기준 버전: v0.1.3 Naming Refactor / Portfolio Alpha  
> [프로젝트 소개](../README.md) · [시스템 아키텍처](ARCHITECTURE.md) · [검증 기록](TEST_RESULTS.md)

이 문서는 현재 구현의 알고리즘, 설계 선택의 이유, 확인된 검증 결과와 한계를 설명한다. 코드 예시는 이해에 필요한 핵심 연산을 중심으로 정리했다.

## 1. Rigidbody 기반 1인칭 화물 운반

관련 코드: [`CargoGrabber`](../Assets/_Game/Scripts/Gameplay/CargoGrabber.cs), [`CargoObject`](../Assets/_Game/Scripts/Gameplay/CargoObject.cs), [`FirstPersonMover`](../Assets/_Game/Scripts/Gameplay/FirstPersonMover.cs).

### 문제와 설계

화물의 Transform을 매 프레임 목표 위치로 순간 이동시키면 물리적인 질량감과 장애물 상호작용을 제어하기 어렵다. 따라서 동적 Rigidbody를 유지하고, 카메라 입력으로 목표 위치와 자세를 계산한 뒤 힘과 토크를 적용하는 방식을 채택했다.

선택 시 `ScreenPointToRay`로 화물과 차폐 레이어를 함께 검사한다. `RaycastHit.rigidbody`에서 `CargoObject`를 찾으므로 복합 Collider도 같은 화물 루트로 처리된다. 처음 클릭한 표면점을 Rigidbody 회전 기준 오프셋으로 저장한다. 1인칭에서는 화면 중앙에서 선택하며, 목표 깊이와 높이, 회전을 조작한다.

### 위치 및 속도 제어

현재 질량중심과 목표 질량중심 사이의 오차를 이용한다.

```csharp
Vector3 centerOffset =
    Quaternion.Inverse(body.rotation) *
    (body.worldCenterOfMass - body.position);

Vector3 targetCenter =
    TargetPosition + appliedRotation * (centerOffset - grabOffset);

Vector3 positionError = targetCenter - body.worldCenterOfMass;
```

1인칭 운반에서 목표 속도는 위치 오차에 응답 계수를 곱하고 최대 속도로 제한한다.

```csharp
Vector3 desired = Vector3.ClampMagnitude(error * positionResponse, maxSpeed);
Vector3 delta = desired - velocity;
float gain = (1f - Mathf.Exp(-velocityResponse * step)) / step;
Vector3 acceleration = Vector3.ClampMagnitude(delta * gain, accelerationLimit);
```

위 코드는 실제 `FirstPersonAcceleration`의 핵심 수식을 축약한 것이다. 실제 구현은 부하별 응답 범위를 보간하고, `Vector3.Dot(delta, velocity) < 0`이면 제동 상한을 선택한다.

지수 응답은 `alpha = 1 - exp(-k × dt)`로, 한 물리 스텝에 속도 오차를 어느 정도 줄일지 결정한다. 상한과 충돌을 제외한 단순 모델에서는 `0 ≤ alpha ≤ 1`이므로 단순히 큰 비례 계수를 적용하는 경우보다 속도 오차의 과보정을 줄일 수 있다. 충돌 및 회전까지 포함한 모든 상황의 수치 안정성을 보장하는 것은 아니다.

```csharp
if (body.useGravity)
    acceleration -= Physics.gravity;

body.AddForce(acceleration * body.mass, ForceMode.Force);
```

중력 가속도를 상쇄하는 힘을 더하고 `F = ma`로 목표 가속도를 힘으로 바꾼다. 질량에 따른 무거움은 별도의 부하별 목표 속도·가속도·제동력 제한으로 표현한다. `body.mass`를 곱한다고 질량에 따른 조작감이 자동으로 생기는 것은 아니다.

### 질량과 회전 관성

1인칭 운반의 선형 부하는 질량 범위를 정규화한 뒤 제곱근을 취한다.

```csharp
linearLoad = Mathf.Sqrt(
    Mathf.InverseLerp(carryMassRange.x, carryMassRange.y, body.mass));
```

각운동 부하는 질량만 보지 않고 관성 텐서 최대 성분에서 계산한 관성 반경도 사용한다.

```csharp
float inertiaRadius = Mathf.Sqrt(
    Mathf.Max(inertia.x, Mathf.Max(inertia.y, inertia.z)) / body.mass);
float shapeLoad = Mathf.InverseLerp(
    carryInertiaRadiusRange.x, carryInertiaRadiusRange.y, inertiaRadius);
angularLoad = Mathf.Lerp(linearLoad, shapeLoad, carryShapeInfluence);
```

실제 자세와 목표 자세의 Quaternion 차이를 축·각도로 바꾸고 목표 각속도와 현재 각속도 차이를 계산한다. 각속도와 각가속도는 제한하며 `AddTorque(..., ForceMode.Acceleration)`을 사용한다. 이 모드는 실제 관성 텐서에 그대로 토크를 적용하는 방식과 다르므로, 위 부하 계산은 조작감을 위한 제어 정책으로 이해해야 한다.

### 충돌과 해제

- 목표점이 벽 뒤로 넘어가지 않도록 Raycast로 제한한다. 최소 거리 확보가 불가능하면 운반을 해제한다.
- 현재 운반 화물의 Collider와 플레이어 캡슐 사이의 충돌만 무시하고, 변경한 쌍을 기록한다.
- 화물을 놓거나 완파되거나 컴포넌트가 비활성화되면 충돌 무시를 복원한다.
- 벽 Raycast는 운반 목표에 대한 검사이므로 화물 전체 형상의 연속 충돌 검사를 대체하지 않는다. 실제 Rigidbody 충돌 및 별도 테스트가 여전히 필요하다.

## 2. CharacterController 이동과 스태미나

관련 코드: [`FirstPersonMover`](../Assets/_Game/Scripts/Gameplay/FirstPersonMover.cs), [`PlayerStamina`](../Assets/_Game/Scripts/Gameplay/PlayerStamina.cs), [`PlayerDamageHandler`](../Assets/_Game/Scripts/Gameplay/PlayerDamageHandler.cs).

플레이어는 CharacterController로 이동하며 화물은 Rigidbody로 움직인다. 시점 및 이동은 `Update`에서 계산하고, `CharacterController.Move`에 중력을 포함한 이동량을 전달한다. 실제 수평 변위를 프레임 시간으로 나눠 실측 이동 속도를 구한다. 이동 입력만으로 달리기 비용을 발생시키지 않도록 실제 속도를 스태미나 갱신에 활용한다.

화물의 질량에 따라 운반 시 걷기·달리기 속도를 조절한다. 탈진 시 달리기를 제한하고 무거운 화물의 운반 속도를 추가로 줄이지만 걷기와 운반 자체를 막지는 않는다.

`PlayerStamina`는 한 번에 한 가지 행동 요율만 적용한다. 빈손 휴식·걷기는 회복, 달리기 및 화물 운반은 소비에 해당한다. 0에 도달하면 탈진하고, 최대치의 일정 비율 이상으로 회복된 후 탈진을 해제하는 히스테리시스를 사용한다. 소스 기본 해제 비율은 25%다.

현재 배포 설정의 HP·스태미나는 각각 40, 빈손 걷기·달리기는 2.8/4.5m/s로 보고되었다. 이는 Inspector에서 설정되는 배포 씬의 값이며, C# 필드의 기본 초기화 값(예: 100 HP 또는 3m/s)이 실제 씬 값과 항상 동일한 것은 아니다.

## 3. 양방향 충돌 피해 및 중복 처리

관련 코드: [`CargoDamageHandler`](../Assets/_Game/Scripts/Gameplay/CargoDamageHandler.cs), [`CargoDefinition`](../Assets/_Game/Scripts/Gameplay/CargoDefinition.cs), [`PlayerDamageHandler`](../Assets/_Game/Scripts/Gameplay/PlayerDamageHandler.cs).

### 유효 충격 판별과 피해 산식

충돌 접촉점별로 `collision.relativeVelocity`를 법선에 투영하고 절댓값의 최댓값을 사용한다. 접선 미끄러짐만으로 높은 피해가 발생하는 문제를 줄이기 위한 속도 필터다.

```csharp
float speed = Mathf.Abs(Vector3.Dot(velocity, contact.normal));
```

화물 피해는 Unity 충돌 결과에서 제공하는 `collision.impulse.magnitude`를 이용한다. 최소 법선 속도(소스 기본값 1.6m/s) 미만은 피해가 없으며, 그 이상은 다음 식으로 계산한다.

```csharp
float score = Mathf.Max(0f, impact.Impulse - definition.MinimumImpulse)
    * definition.DamageMultiplier / definition.ImpactResistance;

return Mathf.RoundToInt(Mathf.Min(score, health.MaxHp));
```

충격량에 이미 질량·충돌 반응이 반영되므로 화물 질량을 다시 곱하지 않는다. 같은 충격 표본을 상대 `CargoDamageHandler`에도 전달하지만 각 수신자의 `CargoDefinition`으로 피해를 계산하기 때문에 피해량은 다를 수 있다.

개발 기록의 정면 충돌 검증에서는 같은 11.28N·s 표본에서 큰 박스 3 HP, 작은 박스 9 HP 손실이 기록됐다.

### 복합 Collider 중복 피해 방지

`OnCollisionEnter` 및 `OnCollisionStay`에서 피해를 즉시 확정하지 않고 상대 Rigidbody의 Instance ID(정적 Collider는 Collider ID)를 키로 후보를 수집한다.

```mermaid
flowchart TD
    A[충돌 콜백 수집] --> B[상대 ID별 후보 계산]
    B --> C[같은 스텝의 최대 HP 후보 선택]
    C --> D[FixedUpdate에서 직전 스텝 확인]
    D --> E{직전 유효 피해가 없었는가}
    E -->|예| F[피해 적용]
    E -->|아니오| G[연속 피해 억제]
    F --> H[Dictionary 교체 및 재사용]
    G --> H
```

같은 HP 피해 후보에서는 충격량이 더 큰 표본을 선택한다. 직전 물리 스텝에 유효 피해가 존재하면 연속 피해를 억제하고, 조용한 스텝이나 분리 이후에는 재충격이 가능하다. 두 Dictionary를 교체해 반복적인 새 컬렉션 생성을 줄인다.

이 정책은 한 물리 스텝의 복합 Collider 및 양쪽 콜백 중복을 줄이지만, 물리적으로 다른 충격이 바로 다음 스텝에 발생하는 경우도 억제될 수 있다. 모든 충돌 사건의 고유 ID를 부여하는 범용 충돌 추적 시스템은 아니다.

### 플레이어와 화물의 충돌

CharacterController에는 동적 Rigidbody와 같은 질량·충격량 정보가 없다. 따라서 `PlayerDamageHandler`가 `OnControllerColliderHit` 전달, 화물 충돌 보고, 캡슐 주변의 `OverlapCapsuleNonAlloc` 검사를 조합한다.

- 플레이어가 요청한 이동 방향과 최근 실제 이동 속도를 비교하여 강하게 접근했는지 확인한다.
- 움직이는 화물은 접촉점 속도(`GetPointVelocity`)와 법선 방향 접근 속도를 이용한다.
- 운반 중인 화물은 예외 처리하고, 동일 화물의 접촉이 끊긴 후 새 사고를 허용한다.
- 화물에 되돌려 줄 충격량은 환산 질량 `m1 × m2 / (m1 + m2)`와 접근 속도의 곱으로 추정한다. 이는 CharacterController용 게임플레이 모델이지 물리 엔진이 측정한 실제 충격량은 아니다.

## 4. 화물 가치와 완파 생명주기

관련 코드: [`CargoHealth`](../Assets/_Game/Scripts/Gameplay/CargoHealth.cs), [`CargoObject`](../Assets/_Game/Scripts/Gameplay/CargoObject.cs), [`CargoValueTests`](../Assets/_Game/Tests/EditMode/CargoValueTests.cs).

`CargoHealth`는 HP를 0~MaxHp 범위로 관리한다. `CargoValue.AtHp`는 HP 비율로 가치를 계산하고 정수 달러 단위로 반올림한다.

```csharp
return (int)(((long)initialValue * Mathf.Clamp(hp, 0, maxHp)
    + maxHp / 2) / maxHp);
```

피해 직전과 직후의 반올림된 가치를 빼 사건별 손실을 계산한다. 손실을 개별 비율로 반올림해 더하는 방식보다 현재 가치와 누적 손실의 일관성을 유지하기 쉽다. `long`은 곱셈의 int 범위 초과 가능성을 줄인다.

HP가 0인 화물은 추가 피해를 받지 않는다. HP 감소 → `DamageApplied` → 최초 완파 시 `Destroyed` → 운반 해제 → 물리 및 렌더링 비활성화 순서로 처리한다. 기존 화물 인스턴스는 남으므로 정산에서 가치가 0인 화물을 계속 추적할 수 있다. 완파 파편은 짧은 ParticleSystem 효과로 표현하고 효과 종료 후 제거한다.

`DeliveryValidator.RequiredCount`는 최초 배송 목록의 길이를 유지한다. 요청 조건은 `loaded > 0 && loaded + destroyed == Required`다. 6개 중 1개가 완파되면 5개를 모두 적재해 부분 배송할 수 있지만, 완파로 필수 개수를 줄여 전량 성공을 얻을 수는 없다.

## 5. 완전 적재 판정과 좌표계 변환

관련 코드: [`DeliveryValidator`](../Assets/_Game/Scripts/Gameplay/DeliveryValidator.cs).

### 단순 Trigger와 다른 점

Trigger 겹침은 화물의 일부만 영역에 들어와도 참이 될 수 있다. 최종 배송에서는 활성화된 모든 유효 Collider의 범위가 적재 볼륨 안에 들어가는지 확인한다. 완파 화물은 적재 및 안정화 검사에서 제외하되 원래 대상 목록에 남긴다.

### BoxCollider 범위 투영

적재 볼륨의 로컬 공간을 기준으로 검사한다.

```csharp
Matrix4x4 localToVolume =
    loadVolume.transform.worldToLocalMatrix *
    box.transform.localToWorldMatrix;

Vector3 point = localToVolume.MultiplyPoint3x4(box.center);
Vector3 extent = ProjectExtent(localToVolume, box.size * .5f);
```

반폭 `h`의 변환된 축 벡터를 절댓값으로 더하면 적재 공간의 X/Y/Z 방향 투영 반폭을 구할 수 있다.

```csharp
Vector3 extent =
    Abs(matrix.MultiplyVector(Vector3.right * half.x)) +
    Abs(matrix.MultiplyVector(Vector3.up * half.y)) +
    Abs(matrix.MultiplyVector(Vector3.forward * half.z));
```

각 축에서 `abs(point - volumeCenter) + extent`가 적재 반폭 및 허용오차 이내인지를 검사한다. 기본 허용오차는 적재 볼륨 로컬 공간에서 0.025다.

비박스 Collider는 월드 AABB를 적재 공간에 투영한다. 이는 보수적 포함 판정이므로 일부 실제로 들어맞는 형상도 거절할 수 있으며, 임의 메시의 정확한 형상 교차 검사는 아니다.

### 객실 외부 및 안정화 판정

플레이어 캡슐의 중심뿐 아니라 출입구 법선에 투영한 캡슐의 범위를 고려하여 몸 전체가 객실 밖인지 확인한다.

문이 실제로 닫힌 이후 생존 화물 각각의 선속도와 각속도를 검사한다. 선속도 0.05m/s 이하, 각속도 0.1rad/s 이하가 연속 1초 유지되어야 완료되며, 3초 안에 안정화되지 않으면 재시도를 요청한다.

## 6. 엘리베이터 자동·수동 개폐와 안전 처리

관련 코드: [`DeliveryJobSettings`](../Assets/_Game/Scripts/Gameplay/DeliveryJobSettings.cs), [`ElevatorController`](../Assets/_Game/Scripts/Gameplay/ElevatorController.cs), [`ElevatorDoor`](../Assets/_Game/Scripts/Gameplay/ElevatorDoor.cs), [`ElevatorCondition`](../Assets/_Game/Scripts/Gameplay/ElevatorCondition.cs).

자동 닫힘은 업무 설정의 `ScheduledOpening`에서 목표 개방률을 결정한다.

```csharp
1f - Mathf.InverseLerp(TimeLimit * ClosingStart, TimeLimit, elapsed)
```

| 업무 경과 시간 | 목표 개방률 |
| ---: | ---: |
| 0~72초 | 100% |
| 96초 | 50% |
| 120초 | 0% |

문은 목표 개방률로 순간 이동하지 않는다. 패널 이동 경로에서 OverlapBox 및 BoxCast 계열 검사를 수행하며 `Rigidbody.MovePosition`으로 한 스텝의 최대 이동량만 적용한다. 실제 개방률은 레일 벡터에 현재 위치를 투영한 값이며 컨트롤러는 양쪽 패널 개방률의 평균을 사용한다.

플레이어 캡슐과 이동하는 패널의 충돌을 별도로 보수적으로 검사한다. 가벼운 화물은 거리·속도·가속 상한 내에서만 밀 수 있다. 닫힘 장애가 일정 시간 지속되면 Blocked 상태를 거쳐 안전 재개방하고, 이 기간 외부 목표 갱신을 거부한다.

`ElevatorCondition`은 끼인 화물을 기록하고 출입구에 계속 남아 있는 동안 같은 화물의 사고를 반복 청구하지 않는다. 화물이 출입구를 벗어나면 새 사고가 가능하다. 시설 수리비는 손실 HP와 HP당 수리비의 곱이다.

### v0.1.2 배송 요청 실패 Hotfix

**재현:** 출입구 가장자리에서 모든 화물을 적재한 후 F를 눌러도 요청이 거절되어 자동 닫힘만 지속됐다.

**원인 및 수정:**

| 원인 | 해결 |
| --- | --- |
| 중앙점 거리만 검사 | 출입구 폭과 앞뒤 거리로 배송 요청 범위를 확장 |
| 화물 해제와 F가 같은 프레임에 들어옴 | `ReadGrabAndDelivery`에서 해제 이벤트를 F 이벤트보다 먼저 처리 |
| 수동 배송 중 자동 목표가 개입할 여지 | 업무의 `Closing`, `Settling`에서 자동 목표 갱신을 제외 |
| 자동·수동 안내 혼재 | 업무 상태를 고려하여 HUD 안내 구분 |

승인된 수동 닫힘 요청은 목표를 0%로 즉시 지정하고 기존 문 모터에 맡긴다. 1.5m/s 속도는 수동 요청에만 적용하는 별도 물리 모델이 아니라 문 이동의 공통 속도 제한이다. 자동 닫힘은 목표 자체가 점진적으로 변경되므로 느리게 보인다.

개발 보고의 측정값: 완전 개방에서 1.60초, 50% 개방에서 0.82초. 실제 사용자에게 발생했던 문제의 정확한 입력 시점과 위치는 기록되지 않았으므로, 재현한 문제와 원인이 완전히 같다고 단정하지 않는다.

## 7. 업무 상태와 정산

관련 코드: [`DeliveryJobController`](../Assets/_Game/Scripts/Gameplay/DeliveryJobController.cs), [`DeliveryHud`](../Assets/_Game/Scripts/UI/DeliveryHud.cs).

한 업무의 진행은 Enum 상태를 이용한다. 하위 물리 및 검사 컴포넌트의 결과를 조회하여 배송 요청 승인·닫힘·안정화·완료 여부를 결정한다. `DeliverySettlement`는 종료 시 결과를 보존하는 읽기 전용 구조체다.

```csharp
int pay = delivered ? settings.BasePay * Loaded / Required : 0;
```

`delivered`는 전량 성공 또는 부분 배송을 의미한다. 정산 순수익은 `Pay - CargoLoss - RepairCost`이다. 실패 시 기본 보수는 0이지만 손실 비용은 남는다.

| 시나리오 | 보수 | 화물 손실 | 시설 수리비 | 순수익 |
| --- | ---: | ---: | ---: | ---: |
| 전량 배송 예시 | $300 | $2 | $0 | $298 |
| 5/6 부분 배송 예시 | $250 | $100 | $0 | $150 |
| 시간 초과 예시 | $0 | $100 | $15 | -$115 |

첫 행은 촬영된 실제 성공 사례이고, 나머지 두 행은 계산 방식을 보여주기 위한 가상의 예시다.

`DeliveryHud`는 `LateUpdate`에서 초 단위 시간, 적재·완파 수, 개방률, 시설 HP 등을 조회한다. 직전 값과 다를 때 텍스트를 갱신하며 업무 종료는 `Finished` 이벤트로 전달받는다. 모든 UI가 이벤트 기반이라고 표현하기보다는 연속 상태 조회와 이산 이벤트를 혼합했다고 설명하는 편이 정확하다.

## 8. 검증과 기술 면접 준비

[검증 기록](TEST_RESULTS.md)에서 테스트 실행 기록 및 사용자 검수 범위를 확인할 수 있다. 아래 질문은 구현을 이해하기 위한 점검용이며, 설계 선택이 모든 프로젝트에 최적인 것은 아니다.

| 질문 | 핵심 설명 |
| --- | --- |
| 왜 Transform 대신 Rigidbody인가? | 관성과 충돌 참여를 유지하면서 목표를 추종하도록 힘·토크를 사용한다. |
| `ForceMode.Force`에 왜 질량을 곱하는가? | 목표 가속도를 실제 힘으로 바꾸기 위해서다. 질량감은 별도 부하별 제한으로 표현한다. |
| 왜 Update와 FixedUpdate를 구분했는가? | 프레임 입력·시점과 물리 스텝의 힘 적용을 분리한다. CharacterController 이동은 Update에서 처리한다. |
| 왜 충돌 피해에 질량을 또 곱하지 않는가? | 엔진이 제공한 충격량에 질량 효과가 반영되어 있다. |
| 왜 Dictionary 두 개를 사용하는가? | 상대 ID별 최대 표본 집계와 직전 스텝 비교에 사용하며 컬렉션을 재사용한다. |
| 왜 완파 객체를 바로 삭제하지 않는가? | 배송 목록과 가치 손실의 일관성을 유지해야 한다. |
| 왜 Trigger만으로 배송하지 않는가? | 전체 Collider가 적재 공간에 들어와야 하기 때문이다. |
| 왜 목표 개방률과 실제 개방률을 구분하는가? | 시간 정책과 실제 모터·장애물·안전 재개방을 독립적으로 처리하기 위해서다. |
| 왜 별도 State 클래스가 없는가? | 단일 업무의 상태 수와 전이가 제한적이므로 Enum 기반 구조로 충분하다. |
| AI가 어느 부분을 담당했는가? | 코드·테스트·빌드·문서 작업에 Codex를 활용했다. 개발자가 결정한 요구사항과 실제 플레이 피드백, 검증 범위를 구분해 설명한다. |

## 9. 현재 기술적 한계

- 물리 조작 계수와 피해 산식은 시뮬레이션 정확성 자체보다 조작감·게임 밸런스를 위한 모델이다.
- 복합 Collider의 연속 피해 필터와 비박스 Collider의 보수적 적재 검사에는 각각 미검출 및 과도한 거절 가능성이 있다.
- NonAlloc 쿼리와 컬렉션 재사용을 사용하지만 버퍼 확장, 일부 초기화·표시·파괴 처리에서 할당이 발생한다. 전체 GC 0이나 성능 수치를 실측하지 않았으므로 보장하지 않는다.
- 테스트가 모든 상황을 포괄하는 것은 아니며, 하드웨어·해상도별 사용자 검증은 별도 범위다.

구현 설명은 v0.1.2 소스 및 v0.1.3 이름 변경 보고를 기반으로 한다. 최신 전체 소스와 테스트 원본은 실제 저장소 및 로컬 검증 로그에서 대조할 수 있다.
