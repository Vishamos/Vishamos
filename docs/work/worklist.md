# 작업 목록

## 현재 진행 (갱신: 2027-01-01 14:23)
- 진행 중: 감자 깎기 동작·무기(사용자, Vishamos-#44).
- 마지막 완료: Char-91 `2e010dc`(투명 PNG 촬영, security 안 함: 새 파일 쓰기·`config.json` 키, 묶음 끝에 점검), Data-9 `9ae249c`(`face_record`), Char-90(고리 양날검 3종·회전, 서브모듈의 `Twinblade` FBX 3개와 `Animation/Skill/Twin`은 사용자가 커밋한 뒤 참조 갱신), Space-12 `662a680`(통나무집 `Cabin`·흔들의자, 서브모듈 `Space/Cabin`은 사용자가 커밋한 뒤 참조 갱신), Space-11(자리가 바뀔 때 전환 띠 두 개), Fix-18(총 3개 방아쇠 방향, 서브모듈 `Assets/Imports`의 총 FBX 3개는 사용자가 커밋한 뒤 본 저장소 참조 갱신), Char-89·Net-12 `687b391`(`actions.get`, 64KB 초과 막기), Fix-17 `873ae05`, Space-10 `8b846e0`(전환 연출. `[토큰털기]`, qa 안 함)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: Char-92 ← 사용자 답(명세 17 k14 시네머신). 스크립트 폴더 나누기(미승인 제안, 유니티를 닫아야 옮길 수 있음): `Character/`에는 매니저·프리셋만 두고 `Body`·`Face`·`Color`·`Input`으로, 무기는 `Weapon/`, 테스트용 2개는 `Test/`, `Math/`는 `Core/`로
- 다음: Char-92 → VishasController에 `character_photo`·`camera_frame`·`camera_adjust` 화면 요청(사용자 동의 뒤) → 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간, 전환 연출), Chat(채팅·전면부 오브젝트), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-13, Data-10, Char-93, Space-13, Chat-8, Doc-10, Fix-19, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-92 [P1] 방송 카메라 구도 3개와 자유 이동(`camera_frame`·`camera_adjust`) — 기획: 없음(사용자 요청) / 명세: 17 §1∼§3 / 이슈: Vishamos-#54 (보류 대기: 17 k14)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- 없음
