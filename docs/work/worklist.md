# 작업 목록

## 현재 진행 (갱신: 2026-12-01)
- 진행 중: 없음(Fix-6 송출컴 확인 대기, plan_review 0-9)
- 마지막 완료: Doc-3 `6d23412`(명세 02 확정, 숫자는 기본값)
- 대기: 없음
- 다음: Char-1(기즈모 유지, 공용 `HandTrack`으로 중복 정리 — 결정 2026-12-01). Char-2는 보류(04 §1b-11)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-6, Char-10, Doc-9, Fix-7, QA-2

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)
- [ ] Char-1 [P2] `MainCharacter`(기즈모) 내부 HandTrack 중복 정리: 내부 클래스를 지우고 공용 `HandTrack.cs`를 쓴다. 기즈모 테스트는 유지(확정 2026-12-01) — 기획: 없음(AI 발견)

## QA. 검증 도구
- [ ] QA-1 [P2] 시나리오 로그 기록기 `Logs/scenario.log`(파일만, 정적 메서드 하나) — 기획: 없음 / 명세: `qa-test` §2

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`) — 참조 `docs/protocol/README.md @cb336ec`
