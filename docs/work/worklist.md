# 작업 목록

## 현재 진행 (갱신: 2026-12-01)
- 진행 중: 모션 합성 — Char-10 (Developer)
- 마지막 완료: Doc-9 `807c658`
- 대기: 없음
- 다음: Char-11 → Char-12 → Char-13 (모션 합성, 명세 06). Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-14, Doc-10, Fix-7, QA-2

## Char. 캐릭터 적용
- [ ] Char-10 [P1] Animator 자세 위에 트래킹을 가중치로 덮는 구조, 놓친 부위·머리는 Animator 자세로 복귀 — 기획: 없음(사용자 요청) / 명세: 06 §1·§2(a7·a8)·§5·§6, 02 m5·m11
- [ ] Char-11 [P1] 상체 모드 전환(`upper_mode`, Upper 레이어·트래킹 가중치 함께 전환) — 기획: 없음(사용자 요청) / 명세: 06 a5·a6, 01 3.6o
- [ ] Char-12 [P1] 게임 입력 → `MoveX`·`MoveY`·`AimX`·`AimY` 파라미터 — 기획: 없음(사용자 요청) / 명세: 06 §3
- [ ] Char-13 [P1] 자리비움 자동(10초)·수동(`away`) — 기획: 없음(사용자 요청) / 명세: 06 §4, 01 3.6o
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, 댓글로 `upper_mode`·`away` 추가) — 참조 `docs/protocol/README.md @32823ce`
