# 작업 목록

## 현재 진행 (갱신: 2026-12-24)
- 진행 중: `Roof` 크리스마스 밤 꾸미기(Vishamos-#43). 배치, 밤 조명(`Lighting` 켬, 기본값), 하늘 돔·보름달(`Moon 1`)·별(`NightStars`), 눈(`Snow`), 굴뚝 연기까지 `Roof.prefab`에 저장·커밋함. 배치는 사용자가 요청한 것만 Unity MCP로 함. 남은 것: 플레이 화면(60fps)·OBS 확인(사용자, Vishamos-#43). security 완료 @ce8dcdc(높음·중간 없음)
- 마지막 완료: 뿔 본 피직스(12 p3a·p3b) 8e0d0c0
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답 / Potato Please 상체 동작(06 a47·a48) 에셋 제작(사용자, Vishamos-#44). UMotion 프로젝트 `Vishamos_Default`에 클립 3개를 다듬음(사용자 요청으로 MCP 사용): `BothHandWorkIdle`(72f 반복, a48 손 작업), `Interact`(43f, 쥐는 순간 25f, a48 손 뻗기), `UpThrow`(32f, 놓는 순간 15f, a49에서 보류한 던지기라 쓸지 미정). 남은 것(사용자): 재생 확인, 프로젝트 저장, `BothHandWorkIdle` Loop 켜기, 내보내기. 끝나면 Controller·마스크를 확인하고 커밋
- 다음: 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-11, Data-10, Char-75, Space-10, Doc-10, Fix-15, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
