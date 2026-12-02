# 작업 목록

## 현재 진행 (갱신: 2026-12-03)
- 진행 중: 캐릭터 프리셋·저장 — Char-30 (Developer)
- 마지막 완료: Char-22 `214d9f2`, Char-29 `2e4d877`, Net-9 `2fd18af`
- 대기: VishasController-#4 댓글(08 c12∼c16 저장, 규약 §2 저장 열) ← push 뒤(참조 해시가 GitHub에 있어야 함)
- 다음: Char-30 → Char-31. 척추 앞뒤 숙임(02 m22 밖)은 사용자가 화면에서 필요하다 할 때만. 보류: Char-23·2(아래 항목), 구성별 동작 목록(06 a40)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-32, Doc-10, Fix-9, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-30 [P1] 캐릭터 프리셋: `CharacterPreset`·`MotionProfile` 에셋, `CharacterSwitcher` 재작성(spawnPoint, 에셋 값 주입) — 기획: 없음(사용자 요청) / 명세: 08 c1·c3·c5·c10·c11, 06 a5·a34·a35·a43
- [ ] Char-31 [P1] 캐릭터 설정 저장: 마지막 id·프리셋별 키 목록·`root_locked` 전역·저장값 오류 처리 — 기획: 없음(사용자 요청) / 명세: 08 c4·c12∼c16, 01 3.6l·3.6n·3.6p
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @d4584bc`(2026-12-02 댓글: `detect.state`·detect 입력·`move_keys`)