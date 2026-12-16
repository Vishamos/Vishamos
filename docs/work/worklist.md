# 작업 목록

## 현재 진행 (갱신: 2026-12-16 17:25)
- 진행 중: 없음
- 마지막 완료: 검지 펴기 제스처(`point`) `65fc91f`(실행 미확인)
- 대기: 서브모듈 참조 갱신(`b05377c`) ← 사용자 확인(서브모듈은 커밋·push됨. `M_Doom.mat` 텍스처 교체 포함)
- 대기: `DarkFlame` 레이저 빔 ← 사용자 답(10 w61∼w63)
- 대기: `Default_Anim` Doom 의상의 `Suit` 색 항목 ← 사용자 확인(정장 머티리얼을 가리켜 Doom 모델에서 못 찾을 것으로 보임, 11 k16)
- 대기: 이슈 #28의 남은 항목(`DarkFlame` OBS 확인, 평소 자세 오인식, 무기 교체 등) ← 사용자. 끝나면 `Vishamos_Default_Track`의 `logGesture`를 끔
- 다음: 레이저 빔 명세 마무리·구현 → `point` 인식 확인 뒤 VishasController에 선택지 요청 이슈 → VishasController-#25를 10 w42와 대조해 닫기. 명세 12 점검.

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-9, Char-67, Space-2, Doc-10, Fix-14, QA-2

## Data. 수신 데이터

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#25 무기 기능 편집을 기능 1·2·3 공통 입력으로 변경(`weapon`·`type`·`funcs` 삭제), 제스처 스위치
