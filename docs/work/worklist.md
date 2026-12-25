# 작업 목록

## 현재 진행 (갱신: 2026-12-25 23:10)
- 진행 중: 감자 깎기 동작·무기(사용자, Vishamos-#44). 채팅 묶음: Chat-4(Developer, 구현 뒤 커밋 전 security), Chat-3(Developer), Char-87(Developer). 이 묶음은 커밋 제목·구현 현황에 `[토큰털기]`를 붙임(명세 README)
- 마지막 완료: Chat-5 `9eb0a6b`
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: Chat-6·Chat-7 ← Chat-4 커밋(같은 파일). 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답. 스크립트 폴더 나누기(미승인 제안, 유니티를 닫아야 옮길 수 있음): `Character/`에는 매니저·프리셋만 두고 `Body`·`Face`·`Color`·`Input`으로, 무기는 `Weapon/`, 테스트용 2개는 `Test/`, `Math/`는 `Core/`로
- 다음: Chat-4 security(범위 `800c478..HEAD`와 커밋 전 변경. Chat-1의 새 메시지 형식도 함께) → 커밋 → Chat-6·Chat-7 → VishasController 이슈(전면부 오브젝트 조작 화면, `victory` 선택지). 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Chat(채팅·전면부 오브젝트), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-12, Data-10, Char-88, Space-10, Chat-8, Doc-10, Fix-16, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간

## Chat. 채팅·전면부 오브젝트
- [ ] Chat-3 [P1] 화면 전면부 오브젝트 — 기획: 없음(사용자 요청) / 명세: 14 §4
- [ ] Chat-4 [P1] 이모티콘 그림(커밋 전 security) — 기획: 없음(사용자 요청) / 명세: 14 §5
- [ ] Chat-6 [P1] 검지로 가리킨 채팅 강조 — 기획: 없음(사용자 요청) / 명세: 14 §6a
- [ ] Chat-7 [P2] 편 손으로 채팅 쓸어 치우기 — 기획: 없음(사용자 요청) / 명세: 14 §6b

## Char. 캐릭터 적용
- [ ] Char-87 [P2] 제스처 모양 V(`victory`) — 기획: 없음(사용자 요청) / 명세: 13 g5c·g5d
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
- VishaSynapse-#30 채팅(`chzzk.chat`)을 Vishamos(11)에도 보내기
