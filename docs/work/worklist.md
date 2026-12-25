# 작업 목록

## 현재 진행 (갱신: 2026-12-25)
- 진행 중: 감자 깎기 동작·무기(사용자, Vishamos-#44)
- 마지막 완료: Char-80 제자리 점프(클립과 상태는 아래 대기), Char-78·Char-79 마법구 24f111a, Char-77 c440423 (Vishamos-#45 `확인필요`, 컨트롤러 쪽 확인 대기)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답, 서브모듈 커밋(`Animation/Jump`만 남음. 앞의 셋은 25ac49e) 뒤 `AnimController.controller`(앉기 06 a52, 한손검 베기 a53, 점프 a54, `OrbHold` 10 w71. 작업 폴더에 있음)·`Default_Anim.asset`(상태 이름 목록)와 서브모듈 참조를 함께 커밋
- 다음: 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-12, Data-10, Char-81, Space-10, Doc-10, Fix-15, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- 없음
