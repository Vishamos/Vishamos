# 작업 목록

## 현재 진행 (갱신: 2026-12-25 23:40)
- 진행 중: `[토큰털기]` 붉은 지속 레이저 — Char-88 (Developer), 전환 연출 — Space-10 (Developer). 감자 깎기 동작·무기(사용자, Vishamos-#44).
- 마지막 완료: Chat-6·Chat-7 `d9816ee`(채팅 묶음 끝. 모두 `[토큰털기]`, qa 안 함)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답. 스크립트 폴더 나누기(미승인 제안, 유니티를 닫아야 옮길 수 있음): `Character/`에는 매니저·프리셋만 두고 `Body`·`Face`·`Color`·`Input`으로, 무기는 `Weapon/`, 테스트용 2개는 `Test/`, `Math/`는 `Core/`로
- 다음: push 뒤 VishasController 이슈(전면부 오브젝트 조작 화면, `victory` 선택지). 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간, 전환 연출), Chat(채팅·전면부 오브젝트), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-12, Data-10, Char-89, Space-11, Chat-8, Doc-10, Fix-17, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간
- [ ] Space-10 [P1] 전환 연출(`TransitionManager`, `Transition.shader`, `transition` 키)과 공간·캐릭터·오브젝트·무기 연결 — 기획: 없음(사용자 요청) / 명세: 15

## Char. 캐릭터 적용
- [ ] Char-88 [P1] 붉은 지속 레이저 `RedLaser`(`WeaponLaser`)와 채팅 태우기 연속 판정 — 기획: 없음(사용자 요청) / 명세: 10 §5 w79∼w79-9, 14 §3 b3∼b4b
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishaSynapse-#30 채팅(`chzzk.chat`)을 Vishamos(11)에도 보내기
