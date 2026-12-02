# 작업 목록

## 현재 진행 (갱신: 2026-12-02)
- 진행 중: Fix-8(developer)
- qa: 1차 목표 Char-17∼21 구조 검토 통과(막을 위험 없음), 사용자 시나리오 `docs/qa/06_motion_mix.md`(`91d531e`) 실행 대기 → Vishamos-#11
- 마지막 완료: Char-21 `49aa26c`(구성 교체 `set_keys`, 동작 이름 경고 컨트롤러 warn, 실행 확인은 Vishamos-#11). Char-20 `de8ee11`(동작 목록 `action_keys`, 실행 확인은 Vishamos-#11). Fix-7(VishaSynapse-#21 수정 확인, 진단 로그 삭제). Char-24 `09dde24`. Char-19 `5720a3d`
- 대기: 사용자 컨트롤러 1차 연동 실사용 확인(plan_review 0-6∼0-8 컨트롤러 부분, Controller 설정 하위 탭 `fc0f623`). 캐릭터 1차 목표는 Char-17∼21(2026-12-02 사용자 지정). Char-22·23은 추가 모델(체형·의상)이 나올 때까지 보류. Char-22 전까지 게임 캐릭터 확인은 씬의 프리팹을 `Vishamos_Anim`으로 손으로 바꿔서 함
- 다음: Vishamos-#11 사용자 실행 → qa 판정. 그 뒤 `HumanoidCharacter` 나누기 검토, 받은 이슈 Vishamos-#10(`detect.state`) 명세. Char-22·23은 보류. Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-25, Doc-10, Fix-9, QA-2

## Char. 캐릭터 적용
- [ ] Char-22 [P2] 캐릭터 교체 `character` 키(목록·생성·상태 초기화) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그
- [ ] Fix-8 [P1] qa 지적 묶음: once 끝남 판정을 "동작 상태가 아니고 전환 중도 아니면 끝남"으로(나가는 전환이 있어도 Weight 1·구성 대기에 갇히지 않게), `MainCharacter.drawGizmos` 기본값 꺼짐, 자리비움 시작 때 Base가 전환 중이면 도착 상태 기억, `config.set` 정수 변환 넘침 예외 방지 — 기획: 없음(qa 지적, `91d531e` 보고) / 명세: 06 a33·a14∼a16, 01 3.6c·3.6p, coding-rule 3절

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`