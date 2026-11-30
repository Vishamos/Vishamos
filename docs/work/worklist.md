# 작업 목록

## 현재 진행 (갱신: 2026-11-30 20:00)
- 진행 중: Fix-5 developer
- 마지막 완료: Net-7 `a08f7f8`
- 대기: 없음
- 다음: Doc-7(Vishamos `docs/protocol/README.md` 컨트롤러 연동, Fix-5 뒤) → Doc-3

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-5, Char-10, Doc-8, Fix-6, QA-2

## Net. 연결

## Fix. 명세 밖 버그
- [ ] Fix-5 [P1] 컨트롤러 log에 예외 문장(`e.Message`) 대신 고정 문구·예외 종류, 서버 에러 message 200자 제한 — 기획: 없음(security 2026-11-30) / 명세: 01 3.6m

## Doc. 문서
- [ ] Doc-7 [P1] `docs/protocol/README.md`: Vishamos ↔ 41 컨트롤러 연동 규약(VishasBody §6 짜임, 명세 01 §3.6에서) — 기획: 없음(사용자 요청)
- [ ] Doc-3 [P1] 캐릭터 적용 명세 02를 재료 모음에서 명세로 정리, `HumanoidCharacter` 머리 주석 축소 — 기획: 없음(테스트 선행) / 명세: 02 (보류 대기: 0-2)

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류 대기: 4-3)
- [ ] Char-1 [P2] `MainCharacter`(기즈모) 내부 HandTrack 중복 정리, 기즈모 테스트 유지 여부 결정 뒤 — 기획: 없음(AI 발견)

## QA. 검증 도구
- [ ] QA-1 [P2] 시나리오 로그 기록기 `Logs/scenario.log`(파일만, 정적 메서드 하나) — 기획: 없음 / 명세: `qa-test` §2

## 올린 이슈
- 없음
