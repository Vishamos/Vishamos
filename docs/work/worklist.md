# 작업 목록

## 현재 진행 (갱신: 2026-12-07)
- 진행 중: 체형·움직임 나누기 — Data-8 → Char-44 (Developer)
- 마지막 완료: Char-43 `ca499d8`
- 대기: 실행 확인은 Vishamos-#12·#16(컨트롤러 구현됨, Char-32∼34 포함)
- 다음: 사용자 에디터 설정(plan_review 0-23·0-24) → push 전 security(`origin/main..HEAD`). 두손 무기 확인은 보류(0-25)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-9, Char-45, Space-2, Doc-10, Fix-14, QA-2

## Data. 수신 데이터
- [ ] Data-8 [P1] 컨트롤러(41)의 `obs.input.key`(F13∼F24)를 키 입력으로 받기 — 기획: 없음(사용자 요청) / 명세: 07 4.5p·4.5q / 이슈: Vishamos-#18

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-44 [P1] 체형과 움직임 나누기(`motion` 키, 캐릭터별 무기 목록), 트래킹 중 `set_keys` — 기획: 없음(사용자 요청) / 명세: 08 c3·c10·c17∼c20, 06 a5·a6, 01 3.6p·3.6x, 10 w5·w13 / 이슈: Vishamos-#19
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#16 무기 `weapon`·`sub_weapon` 키, `set_keys` 무기 프리셋, `characters.get` 변경 — 참조 `docs/protocol/README.md @2caf8c5`(push 뒤 GitHub에 보임)
- VishasController-#15 컨트롤러에서 `away` 키 삭제 요청 — 참조 `docs/protocol/README.md @dd9488c`(push 뒤 GitHub에 보임)
