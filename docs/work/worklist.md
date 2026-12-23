# 작업 목록

## 현재 진행 (갱신: 2026-12-23)
- 진행 중: `Roof` 크리스마스 밤 꾸미기(Vishamos-#43). 집(사용자)·나무 13그루(`Trees`)·바닥(`terrain`) 배치됨, `Roof.prefab`에 저장(커밋 안 함: 서브모듈의 `AssetStore/` 커밋 뒤에). 배치는 사용자가 요청한 것만 Unity MCP로 함. 남은 것: `SpaceRoot` 밤 조명 켜고 색 맞추기 → 눈 파티클·OBS 확인. `MainScene`에 배치 확인용 `Roof`가 놓여 있음(플레이 전 치우기, 사용자)
- 마지막 완료: 비밀 값 차단 git 훅·상태 보고 축소(Vishamos-#42)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답 / `game` 캐릭터 앉기(09 i2a) 재개 조건 충족, 사용자 결정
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
