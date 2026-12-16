# 작업 목록

## 현재 진행 (갱신: 2026-12-16 17:13)
- 진행 중: 없음
- 마지막 완료: 이펙트 무기 `DarkFlame` 외형과 제스처 펼치기 기준 `openBend` 80°, 이어서 폭발의 손 추종·충전 불꽃 방향 수정(사용자 확인)
- 대기: 서브모듈 `M_Doom.mat`의 `_BaseMap` 변경(커밋하거나 되돌림)과 `Texture/Effect/` 커밋 ← 사용자(커밋하면 서브모듈 참조 갱신. `DarkFlame`이 이 텍스처를 씀)
- 대기: `Default_Anim` Doom 의상의 `Suit` 색 항목 ← 사용자 확인(정장 머티리얼을 가리켜 Doom 모델에서 못 찾을 것으로 보임, 11 k16)
- 대기: 이슈 #28의 남은 항목(`DarkFlame` OBS 확인, 평소 자세 오인식, 무기 교체 등) ← 사용자. 끝나면 `Vishamos_Default_Track`의 `logGesture`를 끔
- 다음: VishasController-#25 수정 내용을 명세 10 w42와 대조해 닫기 → 13 g6(엄지·검지) 결정(재개 조건인 주먹·펼치기 실행 확인됨). 명세 12 점검.

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-9, Char-67, Space-2, Doc-10, Fix-14, QA-2

## Data. 수신 데이터

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#25 무기 기능 편집을 기능 1·2·3 공통 입력으로 변경(`weapon`·`type`·`funcs` 삭제), 제스처 스위치
