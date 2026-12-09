# 작업 목록

## 현재 진행 (갱신: 2026-12-09 캐릭터 색상 명세)
- 진행 중: 없음
- 마지막 완료: Char-52 외곽선 깊이 밀기·림 화면 비율 `cfee4a0`(사용자 확인), Char-51 목 옆으로 밀기를 Face 머리 위치로 `0ef84d1`(사용자 확인), Char-23 의상 프리팹 목록 `0a0f229`
- 대기: 사용자 0-32·0-33 확인(plan_review 1절)
- 다음: Char-53 → Char-54 → Char-55(명세 11 캐릭터 색상). 0-33 결과에 따라 조정. security는 `a82eaf4`까지 생략(새 통신·프로세스·권한 변경 없음), 다음 push 전에는 그 뒤 커밋만 봄

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-9, Char-56, Space-2, Doc-10, Fix-14, QA-2

## Data. 수신 데이터

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)
- [ ] Char-53 [P1] 툰 셰이더 색 맵(_ColorMask0·1, _SlotColor0∼7) — 기획: 없음(사용자 요청) / 명세: 05 §6
- [ ] Char-54 [P1] 캐릭터 색 적용과 `colors`·`toon_colors` 키 — 기획: 없음(사용자 요청) / 명세: 11 k10∼k12·k14·k20·k21·k23∼k25 / 이슈: VishasController-#18
- [ ] Char-55 [P1] 눈 텍스처 목록·`eye` 키·characters.get `eyes` — 기획: 없음(사용자 요청) / 명세: 11 k13·k22·k23·k26 / 이슈: VishasController-#18

## Fix. 명세 밖 버그

## 올린 이슈
