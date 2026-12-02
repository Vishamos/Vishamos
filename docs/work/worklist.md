# 작업 목록

## 현재 진행 (갱신: 2026-12-01)
- 진행 중: 없음
- qa: 명세 06 재작성(`bc4f8fe`)으로 `docs/qa/06_motion_mix.md` 시나리오가 옛 방식(상체 모드·Stance·파라미터). Char-17∼22 뒤 다시 씀
- 마지막 완료: 명세 06 재작성·08 추가 `bc4f8fe`(VishasController-#4에 키 변경 댓글)
- 대기: 사용자 컨트롤러 1차 연동 실사용 확인(plan_review 0-6∼0-8 컨트롤러 부분, Controller 설정 하위 탭 `fc0f623`). 캐릭터 작업(Char-17∼22)은 화면 확인이 많아 2026-12-02에 함(사용자 요청)
- 다음: Char-17 → Char-18·19 → Char-20 → Char-21 → Char-22 → Char-23 → qa. 그 뒤 `HumanoidCharacter` 나누기 검토. Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-24, Doc-10, Fix-7, QA-2

## Char. 캐릭터 적용
- [ ] Char-17 [P1] 옛 상체 모드·Stance·Lower/Upper 가중치·파라미터 코드 정리, `characterMode`(tracking/game) 도입 — 기획: 없음(사용자 요청) / 명세: 06 a4∼a6·a29, 01 3.6o
- [ ] Char-18 [P1] 자리비움을 CrossFade(`awayState`·`awayFade`)로, game 캐릭터는 자리비움 끔 — 기획: 없음(사용자 요청) / 명세: 06 a16·a38
- [ ] Char-19 [P1] 뼈 에임(`aimBones`), `AimX`·`AimY` 파라미터 제거, game 캐릭터 Face는 Head만 — 기획: 없음(사용자 요청) / 명세: 06 a10·a30·a31·a39
- [ ] Char-20 [P1] 동작 목록 `action_keys`(once·hold, 동작 레이어 가중치)와 이름 확인. 사용자가 `AnimController`에 동작 레이어(기본 가중치 0)·상태를 추가해야 실행 확인 가능 — 기획: 없음(사용자 요청) / 명세: 06 a28·a32∼a34, 01 3.6p
- [ ] Char-21 [P1] 구성 교체 `set_keys`(Override Controller `ApplyOverrides`) — 기획: 없음(사용자 요청) / 명세: 06 a35·a36, 01 3.6p
- [ ] Char-22 [P1] 캐릭터 교체 `character` 키(목록·생성·상태 초기화) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n
- [ ] Char-23 [P1] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`
