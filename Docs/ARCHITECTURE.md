# IT WILL FIT — 시스템 아키텍처

> 기준 버전: v0.1.3 Naming Refactor / Portfolio Alpha  
> [프로젝트 소개](../README.md) · [핵심 기술 상세](TECHNICAL_DETAILS.md) · [검증 기록](TEST_RESULTS.md) · [개발 기록](DEVELOPMENT_LOG.md)

## 1. 설계 범위와 원칙

IT WILL FIT은 제한시간 안에 화물을 엘리베이터에 적재하고, 문을 닫아 배송을 완료하는 1인칭 물리 기반 게임이다. 현재 구현 단위는 하나의 배송 업무이며, 장기 성장·상점·저장·다중 스테이지는 후속 범위다.

- Unity 컴포넌트의 책임을 입력, 이동, 화물 물리, 피해, 시설, 업무 판정, UI로 나눈다.
- 업무 컨트롤러는 하위 시스템의 결과를 조합해 진행 상태를 결정한다. 물리 연산과 적재 기하 판정은 각각의 담당 컴포넌트에 둔다.
- 화물 속성과 업무 설정은 ScriptableObject로 관리하고, 실행 중 HP·속도·업무 상태는 런타임 컴포넌트가 소유한다.
- 필요한 참조는 Inspector 직렬화 및 컴포넌트 조회로 연결한다. 현재 규모에서 별도의 DI 컨테이너나 상태 클래스 계층을 도입하지 않는다.
- 이벤트와 읽기 전용 프로퍼티를 함께 사용한다. 매 프레임 필요한 연속 상태는 조회하고, 완파·문 상태 변경·업무 완료처럼 이산적인 변화는 이벤트로 알린다.

## 2. 코드 구성

```text
Assets/_Game/
├─ Scripts/
│  ├─ Input/
│  │  └─ GameplayInput.cs
│  ├─ Gameplay/
│  │  ├─ FirstPersonMover.cs
│  │  ├─ PlayerHealth.cs / PlayerStamina.cs
│  │  ├─ PlayerDamageHandler.cs
│  │  ├─ CargoGrabber.cs / CargoObject.cs
│  │  ├─ CargoDefinition.cs / CargoHealth.cs
│  │  ├─ CargoDamageHandler.cs
│  │  ├─ CargoHighlight.cs / CargoPlacementIndicator.cs
│  │  ├─ ElevatorController.cs / ElevatorDoor.cs
│  │  ├─ ElevatorDoorState.cs / ElevatorCondition.cs
│  │  ├─ ElevatorCargoZone.cs
│  │  ├─ DeliveryValidator.cs
│  │  └─ DeliveryJobController.cs / DeliveryJobSettings.cs
│  └─ UI/
│     ├─ DeliveryHud.cs
│     ├─ CargoDamageHud.cs / PlayerVitalsHud.cs
│     └─ CargoPrototypeControls.cs
└─ Tests/
   ├─ EditMode/
   ├─ PlayMode/
   └─ Editor/
```

주 업무 씬: [`PortfolioAlpha.unity`](../Assets/_Game/Scenes/PortfolioAlpha.unity). 특정 프로토타입 지원 컴포넌트 및 검증 도구도 프로젝트에 유지되어 있다. 이 구조는 핵심 소스 경로를 보여주는 요약이며 전체 에셋 목록은 아니다.

## 3. 런타임 책임 분리

| 영역 | 클래스 | 주요 책임 |
| --- | --- | --- |
| 입력 | [`GameplayInput`](../Assets/_Game/Scripts/Input/GameplayInput.cs) | Input System 장치 조회, 커서 캡처, 입력 상태 및 이벤트 전달 |
| 이동 | [`FirstPersonMover`](../Assets/_Game/Scripts/Gameplay/FirstPersonMover.cs) | CharacterController 이동, 시점, 앉기, 화물 질량별 이동 속도 |
| 생존 | `PlayerHealth`, `PlayerStamina` | HP·스태미나, 탈진, 상태 변화 |
| 플레이어 충돌 | [`PlayerDamageHandler`](../Assets/_Game/Scripts/Gameplay/PlayerDamageHandler.cs) | 캡슐과 화물의 접촉 판정 및 피해 후보 집계 |
| 운반 | [`CargoGrabber`](../Assets/_Game/Scripts/Gameplay/CargoGrabber.cs) | Raycast 선택, 운반 목표 계산, 힘·토크 제어, 해제 |
| 화물 데이터 | `CargoDefinition`, `CargoObject` | 정적 설정, Rigidbody 접근, 선택 가능 여부, 완파된 물리 객체의 은퇴 |
| 화물 피해 | [`CargoDamageHandler`](../Assets/_Game/Scripts/Gameplay/CargoDamageHandler.cs), [`CargoHealth`](../Assets/_Game/Scripts/Gameplay/CargoHealth.cs) | 충격 표본 집계, HP 및 가치 변화, 완파 이벤트 |
| 화물 표현 | `CargoHighlight`, `CargoPlacementIndicator` | 선택·운반 강조 및 배치 보조 표시 |
| 문 제어 | [`ElevatorController`](../Assets/_Game/Scripts/Gameplay/ElevatorController.cs), [`ElevatorDoor`](../Assets/_Game/Scripts/Gameplay/ElevatorDoor.cs) | 양쪽 패널 목표와 상태, 개별 패널 이동·장애물 검사 |
| 시설 피해 | [`ElevatorCondition`](../Assets/_Game/Scripts/Gameplay/ElevatorCondition.cs) | 끼임 사고 추적, 시설 내구도 및 수리비 |
| 배송 검증 | [`DeliveryValidator`](../Assets/_Game/Scripts/Gameplay/DeliveryValidator.cs) | 완전 적재, 객실 외부, 안정화, 화물 손실 집계 |
| 업무 | [`DeliveryJobController`](../Assets/_Game/Scripts/Gameplay/DeliveryJobController.cs), [`DeliveryJobSettings`](../Assets/_Game/Scripts/Gameplay/DeliveryJobSettings.cs) | 배송 업무의 생명주기, 시간 정책, 상태 전이, 종료 및 정산 |
| 표시 | [`DeliveryHud`](../Assets/_Game/Scripts/UI/DeliveryHud.cs), `CargoDamageHud`, `PlayerVitalsHud` | 진행 현황과 결과 표현 |

### 주요 의존 관계

실선은 호출 또는 상태 조회 방향(사용하는 쪽 → 사용되는 쪽), 점선은 이벤트 전달 방향이다. Unity 기본 컴포넌트와 일부 보조 참조는 생략했다.

```mermaid
flowchart LR
    I[GameplayInput]
    M[FirstPersonMover]
    G[CargoGrabber]
    PH[PlayerHealth]
    PS[PlayerStamina]
    PD[PlayerDamageHandler]
    C[CargoObject]
    D[CargoDamageHandler]
    H[CargoHealth]
    DEF[CargoDefinition]
    J[DeliveryJobController]
    S[DeliveryJobSettings]
    V[DeliveryValidator]
    E[ElevatorController]
    P[ElevatorDoor]
    EC[ElevatorCondition]
    U[DeliveryHud]

    M --> I
    M --> G
    M --> PH
    M --> PS
    M --> PD
    G --> I
    G --> C
    G --> PH
    PD --> PH
    PD --> G
    PD --> D
    D --> H
    D --> PD
    H --> DEF
    H --> C
    H -. Destroyed .-> G
    J --> I
    J --> S
    J --> G
    J --> PH
    J --> V
    J --> E
    J --> EC
    V --> C
    V --> H
    E --> P
    E --> G
    E -. StateChanged .-> J
    E -. CargoBlocked .-> EC
    EC --> H
    U --> J
    U --> E
    U --> EC
    J -. Finished .-> U
```

이 구조는 엄격한 단방향 계층형 아키텍처는 아니다. 예를 들어 화물 피해와 플레이어 피해 컴포넌트는 서로의 충돌 처리에 협력하고, 업무 컨트롤러와 문 컨트롤러는 명령과 이벤트를 주고받는다. 이벤트를 사용했다고 모든 결합이 사라지는 것은 아니며, 현재는 각 책임과 연결 지점을 명확히 유지하는 데 집중한다.

## 4. 실행 흐름 및 시간 기준

| 실행 위치 | 실제 처리 |
| --- | --- |
| `GameplayInput.Update` | 마우스·키보드 장치 상태, 커서 잠금, 잡기·놓기·배송 요청 이벤트 |
| `FirstPersonMover.Update` | 시점과 CharacterController 이동, 중력 적분, 실제 이동량 기반 스태미나 갱신 |
| `FirstPersonMover.FixedUpdate` | 접촉 화물에 제한된 밀기 힘 적용 |
| `CargoGrabber.Update` | 선택 및 목표 위치·회전 계산 |
| `CargoGrabber.FixedUpdate` | Rigidbody의 선형·각운동 제어 |
| 충돌 콜백 및 피해 `FixedUpdate` | 충격 후보 수집 후 피해 반영 |
| `ElevatorController.FixedUpdate` | 패널 이동 및 안전 상태 갱신 |
| `DeliveryJobController.FixedUpdate` | 업무 시간·적재 개수 갱신, 실패 조건, 문 목표 및 안정화 판정 |
| `DeliveryHud.LateUpdate` | 변경된 시간·적재·개방률·시설 HP·메시지 표시 |

`FirstPersonMover`, `CargoGrabber`, `DeliveryJobController`는 각각 `DefaultExecutionOrder(5)`, `(10)`, `(20)`을 사용한다. 이 설정은 각 Unity 이벤트의 상대 실행 순서에 영향을 주며, 모든 종류의 콜백을 하나의 전역 순서로 고정하는 것은 아니다.

업무 타이머는 `Time.fixedDeltaTime` 누적을 사용한다. 즉 실제 벽시계와 독립적으로 동작하는 실시간 서버 타이머가 아니라 Unity의 물리 시간에 종속된 게임플레이 타이머다.

## 5. 배송 업무 상태 전이

`DeliveryJobController`는 Enum과 조건문으로 단일 업무의 상태를 관리한다. 별도의 State 패턴 객체 계층은 사용하지 않는다.

```mermaid
stateDiagram-v2
    [*] --> Briefing
    Briefing --> Working: 커서 캡처 및 Begin
    Working --> Closing: 배송 요청 승인
    Closing --> Settling: 실제 문 닫힘
    Settling --> Completed: 전량 배송 및 1초 안정화
    Settling --> PartiallyCompleted: 생존 화물 배송 및 1초 안정화
    Closing --> Working: 문 막힘 또는 배송 조건 상실
    Settling --> Working: 조건 상실 또는 3초 내 안정화 실패
    Working --> Failed: 업무 실패 조건
    Closing --> Failed: 업무 실패 조건
    Settling --> Failed: 업무 실패 조건
    Completed --> [*]
    PartiallyCompleted --> [*]
    Failed --> [*]
```

| 상태 | 책임 및 전이 조건 |
| --- | --- |
| `Briefing` | 첫 입력을 기다린다. |
| `Working` | 운반 허용, 적재 확인, 자동 개방률 목표 갱신 |
| `Closing` | 승인된 수동 배송의 목표 0% 유지, 적재·외부 조건 확인 |
| `Settling` | 실제 닫힘 확인 이후 연속 1초 안정화 검사 |
| `Completed` | 필수 화물 전량 배송 |
| `PartiallyCompleted` | 완파된 화물을 제외한 모든 생존 화물 배송 |
| `Failed` | HP 소진, 시설 고장, 시간 초과 또는 전량 완파 |

실패 조건은 진행 중 매 물리 스텝에서 먼저 검사한다. 수동 닫힘 및 안정화 중에도 제한시간은 계속 감소한다. 안전 재개방 또는 안정화 실패로 재시도할 때는 `Working`으로 복귀하고 문 열림을 요청한다.

### 배송 요청 시퀀스

```mermaid
sequenceDiagram
    actor P as Player
    participant I as GameplayInput
    participant G as CargoGrabber
    participant J as DeliveryJobController
    participant V as DeliveryValidator
    participant E as ElevatorController
    participant U as DeliveryHud

    P->>I: 화물 놓기 및 F
    I->>G: GrabReleased
    I->>J: DoorTogglePressed
    J->>V: 객실 외부 및 적재 조건 확인
    J->>G: HeldCargo 조회
    J->>E: IsDeliveryInRange 확인
    alt 요청 승인
        J->>E: TrySetTargetOpenRatio(0)
        Note over J,E: Closing 동안 자동 목표 갱신 차단
        E->>E: 실제 패널 이동 및 장애물 검사
        J->>V: 실제 닫힘 후 안정화 확인
        J->>J: Finish / DeliverySettlement 생성
        J-->>U: Finished(result)
    else 요청 거절
        J->>J: 거절 사유 Message 설정
        U->>J: Message 조회
    end
```

## 6. 데이터 및 객체 생명주기

| 데이터 | 소유자 | 종류 |
| --- | --- | --- |
| 초기 가치, HP, 충격 저항, 피해 배율 | `CargoDefinition` | ScriptableObject 설정 |
| 제한시간, 자동 닫힘 시작 비율, 기본 보수 | `DeliveryJobSettings` | ScriptableObject 설정 |
| 현재 HP, 현재 가치, 누적 손실 | `CargoHealth` | 런타임 상태 |
| 목표 위치·회전 및 현재 운반 화물 | `CargoGrabber` | 런타임 상태 |
| 목표·실제 개방률, 문 상태 | `ElevatorController`, `ElevatorDoor` | 런타임 상태 |
| 배송 대상 목록, 적재 및 완파 수 | `DeliveryValidator`, `DeliveryJobController` | 고정 대상 목록 및 계산 상태 |
| 업무 결과, 보수, 손실, 수리비 | `DeliverySettlement` | readonly struct 결과 스냅샷 |

완파는 단순히 GameObject를 삭제하는 방식이 아니다. `CargoHealth.Destroyed` 이벤트를 통해 운반을 먼저 해제하고 `CargoObject`에서 물리·충돌·렌더링을 비활성화한다. 배송 목록과 HP/가치 상태를 유지하기 때문에 파괴된 화물의 최초 가치가 손실에 남고 필수 배송 개수도 줄어들지 않는다.

업무 종료 시 `Result`에 결과를 보존하고 입력 및 화물 잡기를 제한한 뒤 `Finished` 이벤트로 결과 UI에 알린다.

## 7. 현재 구조의 한계와 확장 기준

- `DeliveryJobController`는 업무 진행에 필요한 여러 구체 컴포넌트를 직접 참조한다. 현재 한 업무를 조율하는 수준에서는 이해하기 쉽지만, 상점·성장·다중 계약이 추가되면 해당 책임을 이 클래스에 계속 넣지 않아야 한다.
- `CargoGrabber`는 포인터 방식과 1인칭 방식을 모두 지원하고 있어 제어 계산이 커졌다. 추가 조작 모드가 필요할 때 공통부와 모드별 제어를 분리할지 검토할 수 있다.
- `DeliveryValidator`는 고정된 업무 대상과 초기 Collider 캐시를 전제로 한다. 실행 중 화물 생성·형상 교체를 지원하려면 목록 및 캐시 갱신 정책이 필요하다.
- `CargoDamageHandler`의 연속 스텝 필터는 중복 피해를 줄이지만, 서로 다른 실제 충격이 연속 스텝에 발생하는 경우도 억제될 수 있다. 충돌 사건 모델을 더 정교화할 필요가 생기면 재현 테스트를 먼저 작성한다.
- 현재 배포는 단일 업무의 알파 검증 범위이며, 전체 게임 기능이나 모든 하드웨어·해상도에서 검증된 구조를 의미하지 않는다.

## 8. 검증 및 문서 기준

[v0.1.3 검증 요약](TEST_RESULTS.md)에 회귀 테스트, 참조 보존 및 사용자 플레이 확인 범위를 기록했다.

구현 설명은 v0.1.2 소스와 v0.1.3 네이밍 변경·검증 보고를 기준으로 하며, 이름 변경 후의 전체 원본 코드와 Unity 실행 결과는 로컬 프로젝트의 실제 파일 및 로그로 최종 대조할 수 있다.
