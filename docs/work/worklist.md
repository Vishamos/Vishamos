# 작업 목록

## 현재 진행 (갱신: 2027-01-01)
- 진행 중: 감자 깎기 동작·무기(사용자, Vishamos-#44).
- 마지막 완료: Char-93 복주머니 무기·Char-94 한복 의상(화면 확인 전, 서브모듈 커밋 대기 Vishamos-#61), Char-92 `0f7c6c6`(시네머신 방송 카메라, 화면 확인 전 Vishamos-#60. 확인되면 요청 Vishamos-#54에 완료 댓글과 `확인필요`), Char-91 `2e010dc`·`4f5a20c`(투명 PNG 촬영, 화면 확인 전 Vishamos-#59), 서브모듈 참조 `74a2d1b`(Char-90·Space-12·Fix-18의 에셋). security `0a58632`까지 문제 없음(2027-01-01)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 스크립트 폴더 나누기(미승인 제안, 유니티를 닫아야 옮길 수 있음): `Character/`에는 매니저·프리셋만 두고 `Body`·`Face`·`Color`·`Input`으로, 무기는 `Weapon/`, 테스트용 2개는 `Test/`, `Math/`는 `Core/`로
- 다음: 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간, 전환 연출), Chat(채팅·전면부 오브젝트), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-13, Data-10, Char-95, Space-13, Chat-8, Doc-10, Fix-19, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishasController-#58: 투명 PNG 촬영 버튼(`character_photo`)
- VishasController-#59: 카메라 구도 버튼과 조정(`camera_frame`·`camera_adjust`)
