# IT WILL FIT 개발 원칙

- 기획 기준은 `Docs/IT_WILL_FIT_GDD.md`입니다. 기획 변경이 필요하면 이유와 대안을 제시하고 임의로 반영하지 않습니다.
- 작업을 시작하기 전에 `Docs/IT_WILL_FIT_GDD.md`와 `Docs/DEVELOPMENT_LOG.md`를 읽고, 현재 단계와 실제 구현 상태를 확인합니다.
- 작업을 완료한 뒤 `Docs/DEVELOPMENT_LOG.md`에 변경 사항, 검증 결과와 미검증 항목, 남은 작업을 갱신합니다.
- Unity 컴포넌트 기반 설계를 우선합니다.
- SOLID 원칙을 실용적으로 적용하고 각 클래스의 책임을 명확히 분리합니다.
- 과도한 추상화와 디자인 패턴 적용을 피하고 불필요한 Singleton과 Manager를 만들지 않습니다.
- 입력 처리, 게임 로직, 물리 처리를 분리합니다.
- UI는 추후 MVP 패턴을 적용합니다.
- 스테이지와 화물 데이터는 ScriptableObject 기반으로 관리합니다.
- 매 프레임 불필요한 메모리 할당을 방지합니다.
- Inspector 참조는 private 필드와 `[SerializeField]`로 관리합니다.
- 코드 주석과 개발 관련 설명은 한국어로 작성합니다.
- 현재 개발 단계와 관계없는 기능은 미리 구현하지 않습니다.
- Unity 에셋을 이동할 때는 .meta 파일을 함께 이동하여 GUID와 참조를 보존합니다.
