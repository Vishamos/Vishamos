# 작업 목록

## 현재 진행 (갱신: 2026-12-02)
- 진행 중: Net-9 (Developer)
- qa: Char-17∼21 구조 검토 통과
- 마지막 완료: Net-8 `f5997fa`, Char-28 `6327eb0`
- 대기: Net-9 커밋 ← DetectState.cs.meta(사용자 에디터 포커스)
- 다음: Char-29 → Char-22(같은 GameInputMotion이라 차례로), 끝나면 VishasController-#4에 형식 알림. 척추 앞뒤 숙임(02 m22 밖)은 사용자가 화면에서 필요하다 할 때만. 보류: Char-23·2(아래 항목), 구성별 SO 묶음(06 a40)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-30, Doc-10, Fix-9, QA-2

## Net. 연결
- [ ] Net-9 [P1] 메시지 종류별 처리기 등록(`obs.input.*` 해석을 GameInputReceiver로), `detect.state` 수신·묶음 값 보관 — 기획: 없음(사용자 요청) / 명세: 01 3.6r·3.6s, 06 a42-2 / 이슈: Vishamos-#10

## Char. 캐릭터 적용
- [ ] Char-29 [P1] 게임 입력에 `detect` 입력(누름·뗌·from)과 `move_keys` 추가 — 기획: 없음(사용자 요청) / 명세: 06 a9·a41∼a43, 01 3.6p / 이슈: Vishamos-#10
- [ ] Char-22 [P1] 캐릭터 교체 `character` 키(목록·생성·상태 초기화, 의상 제외) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`