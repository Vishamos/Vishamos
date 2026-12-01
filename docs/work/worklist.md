# 작업 목록

## 현재 진행 (갱신: 2026-12-01)
- 진행 중: 없음
- qa: 명세 06(Char-10∼13) 구조 검토 반려 없음 @`1f4e536`, 사용자 시나리오 대기(`docs/qa/06_motion_mix.md`, 0-10 뒤. Char-15·16은 시나리오에 아직 없음, 시나리오의 `MoveX`·`MoveY`는 `Direction`·`Speed`로 읽음). 위험 1은 Char-14 `e310e24`로 고침(시나리오 4로 확인)
- 마지막 완료: Char-16 `9fd9ffa`
- 대기: 없음
- 다음: 사용자 Controller 수정(0-10: `Lower`·`Upper`·Base 자리비움, `AimX`·`AimY`·`Away`·`Stance` 추가, 이동은 `Direction`·`Speed` 그대로) → `.controller` 구조 확인 → qa 시나리오 판정(Char-10∼16). 그 뒤 `HumanoidCharacter` 나누기 검토. Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-17, Doc-10, Fix-7, QA-2

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, 댓글로 `upper_mode`·`away`·`stance_keys`(preset) 추가) — 참조 `docs/protocol/README.md @58cfc9d`
