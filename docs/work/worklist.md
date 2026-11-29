# 작업 목록

## 현재 진행 (갱신: 2026-11-30 14:00)
- 진행 중: 없음
- 마지막 완료: Char-9 실루엣 림(`7b60f53`), Data-4 FaceRecorder(`b7ebc6a`)
- 대기: 사용자 확인은 plan_review "보류"(0-3∼0-5, 4-2)
- 다음: Net-6 → Doc-3

## 운영 방식
- 형식·완료 처리는 `visha-common:design-work` 5절. worklist는 메인 스레드만 고친다.
- 완료 보고를 받으면 명세 "구현 현황"을 갱신하고 항목을 바로 지운다. 명세가 없는 항목은 결과를 그 명세를 쓸 Doc 항목으로 옮긴 뒤 지운다.
- 사용자 확인(실행 확인, 승인, 에디터 설정)은 worklist에 두지 않고 plan_review "보류"에 둔다.
- 영역: Net(연결), Data(수신 데이터), Char(캐릭터 적용), Doc(문서), Fix(명세 밖 버그), QA(검증 도구). 다음 번호: Net-7, Data-5, Char-10, Doc-7, Fix-5, QA-2.
- 기획 근거가 없으면 `기획: 없음(AI 발견)` 또는 `기획: 없음(사용자 요청, plan_review <번호>)`.

## 올린 이슈
- 없음

## Doc. 문서
- [ ] Doc-3 [P1] 캐릭터 적용 명세(02) 작성: 지금 테스트 구현(휴머노이드 리타기팅, 놓친 팔·손 Idle 복귀, 뼈 회전 보간, 루트 원점·배율·기본 고정·데드존, 손 필터)을 기준으로 노션 정리 후. 명세로 옮긴 뒤 `HumanoidCharacter` 머리 주석은 줄인다(주석 최소 방침, 2026-11-24) — 기획: 없음(테스트 선행, 0-2 결정 필요)
  - 함께 옮길 세부 값(원문은 git `7306625`의 plan_review 2·3절): visibility 기준 0.65(Body §3.1), 쓸 점(다리·골반 제외), 손 21점에서 같은 손 값이 반복된 패킷은 필터에 넣지 않음(Body §3.2, VishasBody#1, 구현 여부 확인), 머리 Neck 0.4 / Head 나머지 분배
  - Char-5 결과(Idle 복귀): 인스펙터 클립(`Idle.fbx`의 `Idle_OneFrame`). `Start`에서 T자세 저장 → 클립 1회 샘플링 → 팔·손·손가락 로컬 회전 저장 → T자세 복귀(순서가 바뀌면 방향 기준이 틀어짐, 03 1c). 안 보인 지 `armDownDelay`(0.5초) 뒤 `armDownDuration`에 걸쳐 Idle 회전으로 보간, 손은 아래팔 기준. 클립이 비면 경고 한 줄 후 T자세 기준. 사용자 확인 정상(2026-11-29)
  - Char-7 결과(One Euro 토글, `d8685a4`): `useFilter`·`useRootFilter`(기본 false), `minCutoff`(1, 몸·루트·손 공용) — `HumanoidCharacter`·`MainCharacter`. 공통 처리 `EuroPoints`(`OneEuro.cs`), 다시 켤 때 리셋. 필터 `dt` = Body `timestamp_ms` 차이. `poseSmoothTime`은 실행 중 변경 가능. 근거: 이슈 #4(beta 0이면 약 160ms 지연)

## Net. 연결
- [ ] Net-6 [P1] 컨트롤러 연동 1단계: 명세 01의 Synapse 참조를 `59d27fe` → `c424b9e`로 갱신하고 ① §3a 클라이언트 공통 연결 동작(5초 안에 등록, 등록 답장 10초, 끊기면 3초 뒤 재연결, 주소 오류·404면 재시도 멈춤)을 지금 `SocketManager`와 대조해 맞춤 ② §5b `config.get`·`config.set`·`log` 수신·응답. Vishamos 키 목록은 명세에 정한다(서버 주소 제외). 명세를 먼저 쓰고(`design-work`) 구현 — 기획: `[vm-Client]`, `[vs-Client-CommonConnect]` / 명세: 01 (plan_review 2026-11-29)
  - 캐릭터·공간 전환 명령은 이 작업에 넣지 않는다(대상이 2개 이상 생긴 뒤)

## Char. 캐릭터 적용 (테스트 구현, 명세 없음)
- [ ] Char-2 [P1] 표정 마무리(`FaceExpression`): uLipSync 마이크 세팅·본인 목소리 프로필 보정, 입을 무엇과 무엇으로 블렌딩할지 결정(지금: 음소 비율 × 음량 × Face jawOpen, 미검증. 지금은 "아"만 동작). 세팅 시 uLipSync `Output Sound Gain` 0(마이크 소리가 방송에 다시 나가지 않게, 안전 규칙 1)·`MicManager` 끄기 — 기획: 없음(사용자 요청, plan_review 4-2·4-3)
  - 모델 한계(유니티짱): 한쪽 눈 감기·한쪽 눈썹 없음, 눈 뼈 없음(동공 안 움직임). 최종 모델 요구사항으로 Doc-3에 적는다
- [ ] Char-1 [P2] `MainCharacter`(기즈모)와 `HumanoidCharacter` 정리: `MainCharacter` 내부 HandTrack 중복(필터 중복은 Char-7에서 정리됨). 기즈모 테스트를 계속 쓸지 정한 뒤 — 기획: 없음(AI 발견)

## QA. 검증 도구
- [ ] QA-1 [P2] 시나리오 로그 기록기: `Logs/scenario.log`에 `[HH:mm:ss.fff] <event>` 한 줄씩(파일에만, 화면·Console 없음), 이벤트를 남길 정적 메서드 하나. 규칙은 `qa-test` 2절 — 기획: 없음(visha-common 적용, 2026-11-26) / 명세: 없음
