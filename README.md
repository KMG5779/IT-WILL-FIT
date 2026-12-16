# IT WILL FIT

**1인칭 물리 기반 화물 적재 시뮬레이션 | Unity 게임 클라이언트 포트폴리오**

![Unity](https://img.shields.io/badge/Unity-6000.3.30f1-222222?logo=unity)
![C%23](https://img.shields.io/badge/C%23-512BD4)
![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D4)
![Version](https://img.shields.io/badge/Version-v0.1.3-555555)
![Tests](https://img.shields.io/badge/Tests-74%2F74%20passed-22863A)

**[Windows x64 다운로드 (v0.1.3)](https://github.com/KMG5779/IT-WILL-FIT/releases/tag/v0.1.3)** · [핵심 기술](#핵심-기술-구현) · [트러블슈팅](#트러블슈팅) · [테스트 결과](#테스트-및-검증) · [아키텍처](Docs/ARCHITECTURE.md) · [기술 상세](Docs/TECHNICAL_DETAILS.md)

![IT WILL FIT 실제 플레이 — 화물 운반 및 적재](Docs/Media/gameplay.gif)

*실제 Windows 빌드 플레이 화면*

## 프로젝트 개요

제한시간 120초 안에 다양한 크기와 질량의 화물 6개를 좁은 엘리베이터에 적재하고 배송을 완료하는 게임입니다. 화물의 위치와 회전을 조절하는 공간 퍼즐에 충돌 피해, 플레이어 체력·스태미나, 시간에 따른 문 닫힘을 결합했습니다. 무리하게 운반하면 화물이 손상되고, 발생한 손실과 시설 수리비가 최종 보수에서 차감됩니다.

이 프로젝트는 물리 기반 오브젝트 제어, 입력 처리, 게임플레이 상태 관리, 판정 및 정산, 자동화 테스트를 하나의 플레이 가능한 게임으로 연결하는 것을 목표로 제작했습니다.

| 항목 | 내용 |
| --- | --- |
| 프로젝트 형태 | 개인 게임 개발 포트폴리오 (AI 코딩 도구 활용) |
| 현재 버전 | v0.1.3 Naming Refactor / Portfolio Alpha |
| 개발 환경 | Unity 6.3 LTS (6000.3.30f1), C# |
| 렌더링 및 입력 | URP 17.3.0, Input System 1.20.1, uGUI |
| 검증 환경 | Unity Test Framework 1.6.0, Windows x64 |
| 구현 범위 | 훈련 배송 업무 1개, 화물 6개, 종료·정산·재시작 |

## 게임 플레이

1. 화면을 클릭하여 업무를 시작합니다.
2. 화물을 선택하고 거리·높이·회전을 조절해 엘리베이터 안에 적재합니다.
3. 충돌과 파손을 피하면서 체력·스태미나 및 남은 시간을 관리합니다.
4. 생존한 모든 화물을 적재하고 객실 밖 출입구 근처에서 `F`로 배송을 요청합니다.
5. 문이 실제로 닫히고 화물이 안정화되면 배송 결과와 순수익이 확정됩니다. `R`로 다시 시작할 수 있습니다.

- **시간 압박:** 120초 중 72초가 경과하면 문이 서서히 닫힙니다. 승인된 수동 닫기 요청은 자동 닫힘보다 우선합니다.
- **성공 / 부분 배송 / 실패:** 최초 6개 화물을 모두 배송하면 완전 성공, 일부 완파 후 생존 화물을 모두 배송하면 부분 배송입니다. 시간 초과, 플레이어 또는 시설 내구도 소진, 전량 완파 시 실패합니다.
- **정산:** 배송 수에 따른 기본 보수에서 화물 가치 손실과 시설 수리비를 차감합니다. 전량 배송 기본 보수는 $300, 5개 배송 기본 보수는 $250입니다.

## 스크린샷

| 게임 환경 | 화물 선택 및 운반 |
| --- | --- |
| ![게임 환경](Docs/Media/screenshots/overview.jpg) | ![화물 선택 및 운반](Docs/Media/screenshots/cargo-grabbing.jpg) |

| 화물 회전 | 엘리베이터 적재 |
| --- | --- |
| ![화물 회전](Docs/Media/screenshots/cargo-rotation.jpg) | ![엘리베이터 적재](Docs/Media/screenshots/cargo-loading.jpg) |

| 배송 성공 및 정산 | 업무 실패 및 재시작 |
| --- | --- |
| ![배송 성공 및 정산](Docs/Media/screenshots/delivery-result.jpg) | ![업무 실패 및 재시작](Docs/Media/screenshots/failure-result.jpg) |

## 핵심 기술 구현

### 1. Rigidbody 기반 화물 선택 및 운반

관련 코드: [`CargoGrabber`](Assets/_Game/Scripts/Gameplay/CargoGrabber.cs) · [`CargoObject`](Assets/_Game/Scripts/Gameplay/CargoObject.cs) · [`FirstPersonMover`](Assets/_Game/Scripts/Gameplay/FirstPersonMover.cs)

- 카메라 Raycast로 화물을 선택하며, 자식 Collider가 아니라 연결된 Rigidbody에서 화물 루트를 찾습니다. 벽 등의 장애물도 선택 차폐에 반영합니다.
- 위치 오차로 목표 속도를 계산하고, 현재 속도와의 차이를 지수 응답 및 가속·제동 상한으로 제어합니다.
- `FixedUpdate`에서 `AddForce`와 `AddTorque`를 적용해 동적 Rigidbody의 충돌과 관성을 유지합니다. 중력 보상과 질량·관성에 따른 이동 및 회전 응답을 적용합니다.
- 잡고 있는 동안에는 화물과 플레이어의 Collider 쌍만 충돌을 무시하고, 놓거나 완파될 때 복원합니다.

### 2. 양방향 충돌 피해와 화물 생명주기

관련 코드: [`CargoDamageHandler`](Assets/_Game/Scripts/Gameplay/CargoDamageHandler.cs) · [`CargoHealth`](Assets/_Game/Scripts/Gameplay/CargoHealth.cs) · [`CargoDefinition`](Assets/_Game/Scripts/Gameplay/CargoDefinition.cs) · [`PlayerDamageHandler`](Assets/_Game/Scripts/Gameplay/PlayerDamageHandler.cs)

- 충돌 상대 속도의 법선 방향 성분으로 유효 충격을 판별하고, 충격량과 화물별 최소 충격량·피해 배율·충격 저항을 이용해 피해량을 계산합니다.
- 동일한 충돌 표본을 양쪽 화물에 전달하되 각 화물의 내구성 설정을 적용합니다.
- 상대 Rigidbody ID를 기준으로 물리 스텝별 가장 강한 피해 후보를 집계하고, 연속 충격 표본을 필터링해 복합 Collider의 중복 피해를 줄입니다.
- 화물 HP가 0이 되면 완파 이벤트로 운반을 해제하고 물리 참여와 기존 렌더링을 중단합니다. 업무 대상 및 가치 손실 기록은 유지하여 완파를 이용한 성공 판정 우회를 방지합니다.
- `ScriptableObject` 기반 `CargoDefinition`으로 화물별 초기 가치, HP 및 피해 관련 설정을 관리합니다.

### 3. 엘리베이터 제어 및 안전 처리

관련 코드: [`ElevatorController`](Assets/_Game/Scripts/Gameplay/ElevatorController.cs) · [`ElevatorDoor`](Assets/_Game/Scripts/Gameplay/ElevatorDoor.cs) · [`ElevatorCondition`](Assets/_Game/Scripts/Gameplay/ElevatorCondition.cs)

- 시간에 의해 결정되는 **목표 개방률**과 Rigidbody 위치에 따른 **실제 개방률**을 분리합니다.
- 문 패널은 Kinematic Rigidbody의 `MovePosition`으로 이동하며, 예정 이동 경로의 장애물을 검사합니다. 가벼운 화물의 제한적 밀기와 플레이어 안전 재개방을 지원합니다.
- 같은 화물이 출입구를 벗어나기 전까지 하나의 끼임 사고로 추적해 양쪽 문이나 재닫힘에 따른 중복 피해 및 수리비 청구를 방지합니다.
- 수동 배송이 승인되면 목표 개방률을 즉시 0%로 설정하고, 업무 상태가 닫힘·안정화인 동안 자동 목표 갱신을 차단합니다.

### 4. 적재 검증 및 업무 상태 관리

관련 코드: [`DeliveryValidator`](Assets/_Game/Scripts/Gameplay/DeliveryValidator.cs) · [`DeliveryJobController`](Assets/_Game/Scripts/Gameplay/DeliveryJobController.cs) · [`DeliveryJobSettings`](Assets/_Game/Scripts/Gameplay/DeliveryJobSettings.cs)

- 단순 Trigger 겹침으로 배송을 인정하지 않고, 각 화물의 Collider 전체 범위가 적재 볼륨 내부에 있는지 검사합니다.
- BoxCollider의 중심과 축별 범위를 적재 볼륨의 로컬 좌표계로 변환하여 회전된 복합 화물을 검사합니다. 비박스 Collider는 월드 AABB를 투영하여 보수적으로 판정합니다.
- 플레이어의 객실 외부 위치, 실제 문 닫힘, 화물 선속도 및 각속도 기준의 연속 1초 안정화를 확인한 후 결과를 확정합니다.
- `DeliveryJobState`로 업무 흐름을 관리하고, `DeliverySettlement` 읽기 전용 구조체로 배송 수, 보수, 손실 및 수리비를 결과에 보존합니다.

## 시스템 구조

```mermaid
flowchart TD
    I[GameplayInput] --> M[FirstPersonMover]
    I --> G[CargoGrabber]
    I --> J[DeliveryJobController]
    M --> G
    G --> C[CargoObject / Rigidbody]
    D[CargoDamageHandler] --> H[CargoHealth]
    H --> C
    H -. 완파 이벤트 .-> G
    E[ElevatorController] --> P[ElevatorDoor]
    E -. 끼임 이벤트 .-> EC[ElevatorCondition]
    EC --> H
    J --> E
    J --> V[DeliveryValidator]
    V --> C
    V --> H
    J --> EC
    J -. 결과 이벤트 .-> U[DeliveryHud]
```

> 핵심 호출·상태 조회·이벤트 흐름을 중심으로 단순화한 구조도입니다. 전체 참조 관계를 표현한 UML은 아닙니다.

| 영역 | 구성 및 책임 |
| --- | --- |
| 입력·플레이어 | `GameplayInput`, `FirstPersonMover`, `PlayerHealth`, `PlayerStamina`: 입력, 시점과 이동, 체력 및 스태미나 |
| 화물 | `CargoGrabber`, `CargoObject`, `CargoDefinition`, `CargoDamageHandler`, `CargoHealth`: 선택·운반, 물리 상태, 내구도·가치 |
| 시설 | `ElevatorController`, `ElevatorDoor`, `ElevatorCondition`: 문 상태, 물리 이동, 시설 피해 |
| 업무 | `DeliveryValidator`, `DeliveryJobSettings`, `DeliveryJobController`: 적재 검증, 업무 상태 전이 및 정산 |
| UI | [`DeliveryHud`](Assets/_Game/Scripts/UI/DeliveryHud.cs): 업무 시간과 진행 상태, 문 안내 및 정산 표시 |

## 트러블슈팅

### CASE 01. 배송 요청 거절 및 자동 닫힘 지속 (v0.1.2)

**문제:** 화물 적재 후 출입구 가장자리에서 `F`를 누르면 배송 요청이 거절되고, 자동 닫힘만 계속되는 현상이 발생했습니다.

**원인:** 폭 4.7m의 출입구 중앙 한 점을 기준으로 거리 판정을 수행해, 중앙에서 옆으로 떨어진 유효 위치도 제외됐습니다. 마지막 화물을 놓는 입력과 배송 요청이 동시에 들어올 때의 처리 순서도 문제였습니다.

**해결:** 출입구 전체 폭 앞 2.5m를 배송 요청 범위에 포함하고, 같은 프레임에 화물 해제를 먼저 처리하도록 변경했습니다. `Working` 상태에서만 자동 목표를 갱신하고, `Closing` 및 `Settling`은 수동 배송과 안정화에 집중하도록 분리했습니다.

**검증:** 수정 전 재현 검사 4개 중 1개 실패. 수정 후 신규 회귀 검사 5개를 포함한 전체 74개 통과가 개발 기록에 남아 있습니다. 장애물이 없는 완전 개방 상태에서 닫힘 1.60초, 50% 개방 상태에서 0.82초를 측정했습니다. 기존 중앙에서 승인된 수동 요청 역시 1.60초였으므로 핵심 문제는 단순 속도 부족이 아니라 요청 승인 및 상태 처리였습니다.

관련 코드: [`ElevatorController`](Assets/_Game/Scripts/Gameplay/ElevatorController.cs) · [`GameplayInput`](Assets/_Game/Scripts/Input/GameplayInput.cs) · [`DeliveryJobController`](Assets/_Game/Scripts/Gameplay/DeliveryJobController.cs) · [`PortfolioAlphaTests`](Assets/_Game/Tests/PlayMode/PortfolioAlphaTests.cs)

### CASE 02. 복합 Collider 및 충돌 콜백의 중복 피해 (v0.1.1)

**문제:** 양방향 피해를 단순히 각 충돌 콜백에서 즉시 적용하면 여러 Collider 및 양쪽 콜백에 의해 같은 충격이 중복 집계될 수 있습니다.

**해결:** 동일 충격 표본을 두 화물에 전달하고 상대 Rigidbody ID별로 가장 강한 후보를 선택한 뒤 `FixedUpdate`에서 집계합니다. 직전 스텝의 유효 피해 후보도 확인해 연속 피해를 제한합니다.

**검증:** 정면 충돌 시험에서 동일한 11.28N·s의 충격으로 큰 박스는 3 HP, 작은 박스는 9 HP를 잃었습니다. 낙하, 연쇄 충돌, 저속·지속 접촉 및 완파 처리도 회귀 검사에 포함했습니다.

관련 코드: [`CargoDamageHandler`](Assets/_Game/Scripts/Gameplay/CargoDamageHandler.cs) · [`CargoDamageTests`](Assets/_Game/Tests/PlayMode/CargoDamageTests.cs)

### CASE 03. 단순 겹침과 실제 적재 판정의 차이

**문제:** 화물 일부만 적재 영역에 들어와도 Trigger 접촉이 발생하므로 겹침 개수만으로 완전 적재 여부를 판단할 수 없습니다.

**해결:** `DeliveryValidator`에서 각 Collider를 적재 볼륨 로컬 공간에 투영하고 중심과 범위를 비교합니다. 실제로 문이 닫힌 뒤에도 속도 조건을 만족하는 안정화 시간이 연속 1초 유지되어야 정산합니다.

관련 코드: [`DeliveryValidator`](Assets/_Game/Scripts/Gameplay/DeliveryValidator.cs) · [`PortfolioAlphaTests`](Assets/_Game/Tests/PlayMode/PortfolioAlphaTests.cs)

## 테스트 및 검증

Unity Test Framework를 이용한 EditMode·PlayMode 테스트를 분리했습니다. 다음 결과는 프로젝트의 [개발 기록](Docs/DEVELOPMENT_LOG.md)에 기록된 Unity 6000.3.30f1 실행 결과입니다.

| 버전 | EditMode | PlayMode | 합계 |
| --- | ---: | ---: | ---: |
| v0.1.0 Portfolio Alpha | 7/7 | 58/58 | 65/65 |
| v0.1.1 Gameplay Balance | 7/7 | 62/62 | 69/69 |
| v0.1.2 Hotfix | 7/7 | 67/67 | 74/74 |
| **v0.1.3 Naming Refactor** | **7/7** | **67/67** | **74/74** |

| 주요 검증 | 기록된 결과 |
| --- | --- |
| 실제 물리 운반을 사용하는 자동화 배송 경로 | 화물 6/6, 59.0초 |
| 수동 문 닫힘 (완전 개방 / 50% 개방) | 1.60초 / 0.82초 |
| 양방향 충돌, 중복 피해 방지, 완파 처리 | 통과 |
| 적재 검증, 전량·부분 배송, 시간 초과 | 통과 |
| 문 안전 재개방 및 R 재시작 | 통과 |
| Windows x64 빌드 및 독립 실행 씬 초기화 | 성공 |
| v0.1.3 Scene 9개 및 Prefab 12개 참조 검사 | Missing Script 0건 |
| v0.1.3 업무 및 HUD 직렬화 참조 19개 | 정상 |

테스트 소스: [EditMode](Assets/_Game/Tests/EditMode) · [PlayMode](Assets/_Game/Tests/PlayMode)

### 실제 플레이 검증

촬영한 Windows 빌드의 정상 배송 결과입니다.

| 항목 | 결과 |
| --- | ---: |
| 배송 완료 화물 | 6/6 |
| 남은 시간 | 01:15 |
| 업무 소요 시간 (HUD 기준) | 약 45초 |
| 플레이어 HP | 40/40 |
| 시설 내구도 | 100/100 |
| 기본 보수 | $300 |
| 화물 손실액 | $2 |
| 시설 수리비 | $0 |
| **최종 순수익** | **$298** |

[실제 배송 성공 화면](Docs/Media/screenshots/delivery-result.jpg)

**검증 범위:** 자동화 배송 59.0초와 실제 플레이 약 45초는 서로 다른 검증 결과입니다. v0.1.3의 자동화 테스트 및 Unity 참조 검사 결과는 개발 기록과 작업 보고에 근거하며, 플레이 영상에서는 정상 배송·업무 실패·재시작을 확인했습니다. 모든 수동 검수 항목 및 해상도별 HUD 검증이 완료되었다는 의미는 아닙니다. 원본 테스트 XML과 Windows 실행 로그는 로컬에 보존되어 있습니다.

## 실행 방법

### Windows 빌드

1. [v0.1.3 Release](https://github.com/KMG5779/IT-WILL-FIT/releases/tag/v0.1.3)의 Assets에서 Windows x64 ZIP 파일을 다운로드합니다.
2. 전체 파일을 압축 해제하고 `IT WILL FIT.exe`를 실행합니다.
3. 화면을 클릭해 조작을 시작합니다.

### Unity Editor

```bash
git clone https://github.com/KMG5779/IT-WILL-FIT.git
```

- Unity Hub에서 프로젝트를 추가하고 Unity `6000.3.30f1`로 엽니다.
- `Assets/_Game/Scenes/PortfolioAlpha.unity` 씬을 열어 Play를 실행합니다.
- Test Runner에서 EditMode 및 PlayMode 테스트를 실행할 수 있습니다.
- Windows 빌드 메뉴: `Tools > IT WILL FIT > Build Portfolio Alpha (Windows)`

### 조작 방법

| 입력 | 동작 |
| --- | --- |
| WASD / 마우스 | 이동 / 시점 조절 |
| Shift / Ctrl | 달리기 / 앉기 |
| 마우스 왼쪽 버튼 누르기 / 놓기 | 화물 잡기 / 놓기 |
| 마우스 오른쪽 버튼 + 드래그 | 화물 회전 |
| Q / E | 연속 롤 회전 |
| Z / X | 수직축 90° 회전 |
| 마우스 휠 / Alt + 휠 | 운반 거리 / 높이 조절 |
| F | 객실 밖에서 배송 요청 및 수동 문 닫기 |
| Esc / R | 커서 해제 / 업무 재시작 |

## v0.1.3 네이밍 리팩터링

게임 내부 시스템의 책임을 명확히 표현하기 위해 제작 목적을 나타내던 `Portfolio` 접두사를 배송 도메인에 맞게 변경했습니다.

| 기존 타입 (v0.1.2) | 현재 타입 (v0.1.3) |
| --- | --- |
| `PortfolioJob` | `DeliveryJobController` |
| `PortfolioJobSettings` | `DeliveryJobSettings` |
| `PortfolioJobState` | `DeliveryJobState` |
| `PortfolioOutcome` | `DeliveryOutcome` |
| `PortfolioSettlement` | `DeliverySettlement` |
| `PortfolioHud` | `DeliveryHud` |

기존 `.meta` GUID, 직렬화 필드, Enum 값 및 게임플레이 동작을 유지했습니다. 기존 74개 자동화 테스트를 모두 재실행했으며, 특정 배포 검증을 위한 `PortfolioAlphaTests` 및 `PortfolioAlphaBuild`의 이름은 유지했습니다.

## 개발 기록 및 작업 범위

| 문서 | 내용 |
| --- | --- |
| [시스템 아키텍처](Docs/ARCHITECTURE.md) | 클래스 책임, 실행 흐름, 상태 전이 및 설계 한계 |
| [핵심 기술 상세](Docs/TECHNICAL_DETAILS.md) | 물리 제어, 피해 집계, 적재 판정, 안전 제어 및 트러블슈팅 |
| [테스트 및 검증 기록](Docs/TEST_RESULTS.md) | 자동화 테스트 결과 요약, 실제 플레이 및 재현 절차 |
| [게임 디자인 문서 (GDD)](Docs/IT_WILL_FIT_GDD.md) | 게임 규칙, 밸런스, 장기 성장 및 콘텐츠 기획 |
| [개발 기록](Docs/DEVELOPMENT_LOG.md) | 단계별 구현, 문제 분석, 테스트 및 빌드 기록 |
| [AGENTS.md](AGENTS.md) | 개발 원칙과 AI 코딩 작업 범위 |
| [릴리스](https://github.com/KMG5779/IT-WILL-FIT/releases) | 공개된 버전별 배포 파일 |

현재는 기본 그래픽으로 구성한 Portfolio Alpha입니다. 상점, 저장, 전체 스테이지 및 성장 시스템, 정식 그래픽은 후속 개발 범위이며 현재 구현된 기능이 아닙니다.

## 개발 방식 및 AI 활용

게임 기획, 기능 요구사항, 개발 우선순위와 플레이 피드백은 개발자가 결정했습니다. Codex는 코드 및 로그 분석, 구현 편집, 테스트 설계·실행, 빌드와 문서 작성에 활용했습니다. 구현 결과를 검토하고 실제 플레이에서 발견한 문제를 다시 요구사항과 회귀 테스트로 연결하는 방식으로 개발을 진행했습니다.

AI 활용 범위와 버전별 검증 결과는 [개발 기록](Docs/DEVELOPMENT_LOG.md)에서 확인할 수 있습니다.
