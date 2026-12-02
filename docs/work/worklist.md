# 작업 목록

## 현재 진행 (갱신: 2026-12-02)
- 진행 중: Fix-7 원인 확인(2026-12-02): W 오래 누른 뒤 떼면 `down → up → down`이 옴(Vishamos는 받은 대로 처리). 간헐적(같은 날 다음 측정은 W·A·S·D 모두 down·up 짝 맞음). VishaSynapse-#21 대기. 진단 로그 `8e1f671`·`47657be`는 Synapse 수정 확인 뒤 삭제
- qa: 명세 06 재작성(`bc4f8fe`)으로 `docs/qa/06_motion_mix.md` 시나리오가 옛 방식(상체 모드·Stance·파라미터). Char-21 뒤 다시 씀
- 마지막 완료: Char-24 `09dde24`(game 머리 Face 가중치). Char-19 `5720a3d`(뼈 에임, `AimX`·`AimY` 제거, game Face는 Head만). 실행 확인은 plan_review 0-16. 앞서 Char-17 `156f571`, Char-18 `81d6fd0`(game 캐릭터 확인은 0-15)
- 대기: 사용자 컨트롤러 1차 연동 실사용 확인(plan_review 0-6∼0-8 컨트롤러 부분, Controller 설정 하위 탭 `fc0f623`). 캐릭터 1차 목표는 Char-17∼21(2026-12-02 사용자 지정). Char-22·23은 추가 모델(체형·의상)이 나올 때까지 보류. Char-22 전까지 게임 캐릭터 확인은 씬의 프리팹을 `Vishamos_Anim`으로 손으로 바꿔서 함
- 다음: Char-20 → Char-21 → qa(1차 목표). Char-22·23은 보류. 그 뒤 `HumanoidCharacter` 나누기 검토. Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-25, Doc-10, Fix-8, QA-2

## Char. 캐릭터 적용
- [ ] Char-20 [P1] 동작 목록 `action_keys`(once·hold, 동작 레이어 가중치)와 이름 확인. 사용자가 `AnimController`에 동작 레이어(기본 가중치 0)·상태를 추가해야 실행 확인 가능 — 기획: 없음(사용자 요청) / 명세: 06 a28·a32∼a34, 01 3.6p
- [ ] Char-21 [P1] 구성 교체 `set_keys`(Override Controller `ApplyOverrides`) — 기획: 없음(사용자 요청) / 명세: 06 a35·a36, 01 3.6p
- [ ] Char-22 [P2] 캐릭터 교체 `character` 키(목록·생성·상태 초기화) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그
- [ ] Fix-7 [P1] 마우스 버튼을 누른 채 W를 떼면 이동이 계속됨: 임시 진단 로그 `logKeyEvents` 추가(원인 확인 뒤 삭제) — 기획: 없음(사용자 보고) / 명세: 07 4.5l-1 / 이슈: VishaSynapse-#21 (대기: Synapse 수정 뒤 재측정하고 진단 로그 삭제)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`