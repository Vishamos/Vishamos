# 작업 목록

## 현재 진행 (갱신: 2026-12-01)
- 진행 중: Char-15 (developer)
- qa: 명세 06(Char-10∼13) 구조 검토 반려 없음 @`1f4e536`, 사용자 시나리오 대기(`docs/qa/06_motion_mix.md`, 0-10 뒤). 위험 1은 Char-14 `e310e24`로 고침(시나리오 4로 확인)
- 마지막 완료: Char-14 `e310e24`
- 대기: 없음
- 다음: 사용자 Animator Controller 구성(0-10·0-11) → `.controller` 구조 확인 → qa 시나리오 판정. Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-16, Doc-10, Fix-7, QA-2

## Char. 캐릭터 적용
- [ ] Char-15 [P1] 자세 전환: Animator `Stance`·게임 입력 자세 키·`stance_keys` 키 — 기획: 없음(사용자 요청) / 명세: 06 a21∼a25, 01 3.6p
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, 댓글로 `upper_mode`·`away` 추가) — 참조 `docs/protocol/README.md @32823ce`
