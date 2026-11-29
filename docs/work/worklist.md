# 작업 목록

## 현재 진행 (갱신: 2026-11-30 00:50)
- 진행 중: 없음
- 마지막 완료: Char-9 실루엣 림(`7b60f53`, 셰이더 컴파일 미확인 — 에디터 Console 확인 필요), Char-4·8 사용자 확인(표정 그대로, 자동 찾기, 드롭다운 정상, 2026-11-30), Char-8 표정 대응표 에디터(`a02f9f1`, 컴파일 확인), Char-4 실행 쪽(`433a30b`), 명세 04 §1b(`46565d3`), Char-7 필터 토글(사용자 확인)
- 대기: 사용자 — Char-9 에디터 설정(URP Asset Depth Texture 켜기, Renderer Depth Texture Mode `Force Prepass`)·Console 오류 확인·Silhouette/Normal 머티리얼 비교, 작업 폴더의 프리팹 변경(사용자 시험 중) 커밋 여부, Char-4·8 뼈 줄·포즈 기록 확인(표정 뼈 모델이 나온 뒤), Data-4 FaceRecorder를 Vishamos 프리팹 루트에 붙여 10∼20분 기록, 노션 태그 `[vm-…]` 전환(나중에), push 11건(push 전 security)
- 다음: Net-6 → Doc-3

## 운영 방식
- 형식·완료 처리는 `visha-common:design-work` 5절. worklist는 메인 스레드만 고친다.
- 영역: Net(연결), Data(수신 데이터), Char(캐릭터 적용), Doc(문서), Fix(명세 밖 버그), QA(검증 도구). 다음 번호: Net-7, Data-5, Char-10, Doc-7, Fix-5, QA-2.
- 기획 근거가 없으면 `기획: 없음(AI 발견)` 또는 `기획: 없음(사용자 요청, plan_review <번호>)`.

## 올린 이슈
- 없음

## Doc. 문서
- [ ] Doc-4 [P2] 노션 반영(사용자 작업, 기획 수준만. 세부 값·결정은 대화로 정하고 plan_review·명세에 둔다). 노션 작업 때 Claude가 대조한다 — 기획: 없음 / 명세: 없음
  - 적을 것은 plan_review "노션에 적을 것" A(노션 고치기)·B(새로 적기)·C(질문)
- [ ] Doc-2 [P2] 명세 01 승인 (`해석`·`AI 제안` 21건 확인, plan_review). 태그를 노션 `[vm-…]` 이름으로 다시 연결(사용자 노션 전환 뒤) — 기획: `[vm-Client]`, `[vm-Message]` / 명세: 01 (보류 대기: plan_review 0-1)
- [ ] Doc-3 [P1] 캐릭터 적용 명세(02) 작성: 지금 테스트 구현(휴머노이드 리타기팅, 팔 놓침 시 내리기, 뼈 회전 보간, 루트 원점·배율·기본 고정·데드존, 손 필터)을 기준으로 노션 정리 후. 명세로 옮긴 뒤 `HumanoidCharacter` 머리 주석은 줄인다(주석 최소 방침, 2026-11-24) — 기획: 없음(테스트 선행, 0-2 결정 필요)
  - 함께 옮길 세부 값(2026-11-26 plan_review 정리에서 노션 대상에서 뺌, 원문은 git `7306625`의 plan_review 2·3절): One Euro 방식·값(Char-7 결과로: 기본 꺼짐), 필터 `dt` = Body `timestamp_ms` 차이, visibility 기준 0.65(Body §3.1), 쓸 점(다리·골반 제외), 손 21점에서 같은 손 값이 반복된 패킷은 필터에 넣지 않음(Body §3.2, VishasBody#1, 구현 여부 확인), 머리 Neck 0.4 / Head 나머지 분배

- [ ] Doc-5 [P2] 명세 03 사람형 모델 기술적 제약 승인(`해석`·`AI 제안` 확인), 첫 FBX 내보내기 때 4a 축·크기 설정 실측 기록 — 기획: `[Vishamos-Character]` / 명세: 03
- [ ] Doc-6 [P2] 명세 04 캐릭터 연결 승인(초안 2026-11-25: 연결 지점 = Humanoid·블렌드셰이프·표정 뼈·머티리얼 값·모음·흔들림 뼈, 60fps). 1d·1e 대응표 형식은 `AI 제안` — 기획: `[Vishamos-Character]` / 명세: 04

## Net. 연결
- [ ] Net-6 [P1] 컨트롤러 연동 1단계: 명세 01의 Synapse 참조를 `59d27fe` → `c424b9e`로 갱신하고 ① §3a 클라이언트 공통 연결 동작(5초 안에 등록, 등록 답장 10초, 끊기면 3초 뒤 재연결, 주소 오류·404면 재시도 멈춤)을 지금 `SocketManager`와 대조해 맞춤 ② §5b `config.get`·`config.set`·`log` 수신·응답. Vishamos 키 목록은 명세에 정한다(서버 주소 제외). 명세를 먼저 쓰고(`design-work`) 구현 — 기획: `[vm-Client]`, `[vs-Client-CommonConnect]` / 명세: 01 (plan_review 2026-11-29)
  - 캐릭터·공간 전환 명령은 이 작업에 넣지 않는다(대상이 2개 이상 생긴 뒤)

## Data. 수신 데이터
- [ ] Data-4 [P2] Face 값 기록·범위 측정: 방송처럼 10∼20분 받은 Face 52개 값을 기록(CSV 등)하고 값마다 최대값·p95를 낸다. 결과는 모델 쪽에서 쓸 Face 값을 고를 때와 4-2 보정 `inMax`에 쓴다. 기록 파일·화면 표시는 방송 화면에 나오지 않게(안전 규칙 1) — 기획: `[Vishamos-Character-Concept]` / 명세: 04 §1
  - 방식(AI 제안, 2026-11-26): 새 컴포넌트 `FaceRecorder`. 인스펙터 체크(기본 꺼짐)로 기록 시작·중지. 받은 Face 프레임마다 `Logs/face_<yyyyMMdd_HHmmss>.csv`에 시각·flags·52값 한 줄. 중지(또는 종료) 때 같은 이름 `_summary.csv`에 값마다 최대·p95·평균·0.1 넘은 비율, 신호 없음 구간 제외. 화면·Console 출력 없음(시작·중지 때 Console 한 줄만). `Logs/`는 git 제외
  - 확인: 1∼2분 기록 후 요약 파일이 생기고, 일부러 크게 움직인 표정의 최대값이 높게 나옴

## Char. 캐릭터 적용 (테스트 구현, 명세 없음)
- [x] Char-5 [P1] 놓친 팔·손·손가락을 정지 Idle 포즈로 복귀(`HumanoidCharacter`) — 기획: 없음(사용자 요청, plan_review 4-1) / 명세: 없음(Doc-3에서 02로)
  - Idle: 인스펙터 필드로 클립 받기(`Assets/Imports/Animation/Idle.fbx`의 `Idle_OneFrame`, Humanoid). `Start`에서 ① T자세 저장(`CaptureRestPose`) ② 클립 1회 샘플링(`SampleAnimation`, 안 되면 Playables `Evaluate(0)`) ③ 팔·손·손가락 로컬 회전 저장 ④ T자세로 되돌림. 순서가 바뀌면 방향 계산 기준이 틀어진다(03 1c). Controller는 넣지 않는다
  - 손: 지금 `ApplyHand`(`HumanoidCharacter.cs:486`)는 손 미검출 또는 손목 안 보임이면 이전 회전 유지 → 키보드 아래에서 꺾인 채 남음. 팔과 같이 안 보인 시간을 재 0.5초(`armDownDelay`) 뒤 `armDownDuration`에 걸쳐 Idle 로컬 회전으로 보간(아래팔 기준이라 팔이 내려가도 붙어 감)
  - 팔: 지금 "내린 자세" 계산(`ArmDownDir`, `armDownOutAngle`, 아래팔 = 편 팔)을 Idle 회전으로 바꾼다
  - 사용자 실행 확인(2026-11-29): 정상
  - 확인: 손을 키보드 아래로 넣으면 0.5초 뒤 손목·손가락이 Idle 모양으로 풀림, 다시 꺼내면 추적으로 돌아옴. 클립이 비어 있으면 경고 한 줄 후 지금 동작(T자세 기준)
- [x] Char-6 [P1] 툰 셰이더 `Vishamos/Toon`(HLSL): 2단계 명암, 메시 뒤집기 외곽선, 림라이트. 눈은 URP Unlit 유지. 머티리얼 교체는 사용자(에디터) — 기획: 없음(사용자 요청, plan_review 6-1) / 명세: 05
- [x] Char-7 [P1] Body One Euro 필터 토글(#4): `HumanoidCharacter`·`HandTrack`(쓰면 `MainCharacter`도)의 몸 점·루트·손 필터를 인스펙터 체크로 끌 수 있게, 기본 꺼짐(값 그대로 통과). 루트만 필터를 거는 체크(기본 꺼짐)를 따로 둠. 켤 때 쓰는 `minCutoff`를 인스펙터에 노출(지금 코드 상수 1). `poseSmoothTime` 보간은 유지하고 인스펙터에서 바꿀 수 있는지 확인. 필터 중복 정리(Char-1의 필터 부분)도 여기서 — 기획: 없음(이슈 #4, plan_review 2026-11-29) / 명세: 없음(Doc-3에서 02로)
  - 확인: 컴파일. 실행 확인은 사용자(60fps 트래커로 손 흔들기 따라옴, 멈춘 손 떨림)
  - 사용자 실행 확인(2026-11-29): 이전보다 꽤 빨리 따라옴
  - 결과(`d8685a4`): 필드 `useFilter`(false)·`useRootFilter`(false)·`minCutoff`(1, 몸·루트·손 공용) — `HumanoidCharacter`·`MainCharacter`. 필터 공통 처리 `EuroPoints`(`OneEuro.cs`), 다시 켤 때 리셋. `poseSmoothTime`은 이미 실행 중 변경 가능
- [x] Char-9 [P1] 툰 셰이더 실루엣 림: `_RimMode`(Normal / Silhouette, 기본 Silhouette), 깊이 텍스처로 바깥 윤곽에만 림, `_RimPixelWidth`·`_RimDepthThreshold`. `Assets/Shaders/VishaToon.shader`만 — 기획: 없음(사용자 요청, plan_review 2026-11-30) / 명세: 05 §4(4c∼4g)
  - 확인: 셰이더 컴파일(에디터 Console 오류 없음은 사용자). 에디터 설정 4g 후 두 머티리얼 비교(사용자)
  - 결과(`7b60f53`): `_RimMode`는 키워드가 아니라 CBUFFER float 분기(기존 머티리얼도 기본값대로 동작, 변형 안 늘어남). 투시 카메라 기준. 실루엣 판정은 외곽선이 아니라 몸 메시 가장자리 기준. 화면 위아래에서 림이 안쪽에 생기면 y 처리 오류
- [ ] Char-2 [P1] 표정 마무리(`FaceExpression`): uLipSync 마이크 세팅·본인 목소리 프로필 보정, 입을 무엇과 무엇으로 블렌딩할지 결정(지금: 음소 비율 × 음량 × Face jawOpen, 미검증. 지금은 "아"만 동작). 세팅 시 uLipSync `Output Sound Gain` 0(마이크 소리가 방송에 다시 나가지 않게, 안전 규칙 1)·`MicManager` 끄기 — 기획: 없음(사용자 요청, plan_review 4-2·4-3)
  - 모델 한계(유니티짱): 한쪽 눈 감기·한쪽 눈썹 없음, 눈 뼈 없음(동공 안 움직임). 최종 모델 요구사항으로 Doc-3에 적는다
- [x] Char-3 [P1] 시선(동공 UV): `EyeGaze`(계산) + `EyeGazeDriver`(추상) + `EyeGazeUvDriver`(`_BaseMap` Offset). 새 파일만, `HumanoidCharacter`·`FaceExpression`은 고치지 않음 — 기획: `[Vishamos-Character-Concept]` / 명세: 04 1e, §1a
  - 확인: 새 모델 Eye 메시에 붙이고 시선을 옮기면 동공이 따라옴, 깜빡여도 안 튐, Face 끊기면 가운데로
- [x] Char-4 [P1] 표정 대응표 실행 쪽(`FaceExpression`): 줄 = 출력 하나, 종류 `BlendShape`/`Bone`, 렌더러·뼈 참조, 비면 이름으로 찾기, 뼈 포즈 보간, 경고(Humanoid 뼈, 같은 대상 중복). 기존 `target` 칸 이름 유지(프리팹 호환) — 기획: `[vm-Character-Concept]` / 명세: 04 §1b(1b-1∼1b-4, 1b-7∼1b-9)
  - 확인: 컴파일. 지금 프리팹으로 플레이하면 지금과 같은 표정(jawOpen·mouthSmile)
  - 결과(`433a30b`): 새 칸 `kind`(BlendShape)·`renderer`·`bone`·`rotation`·`position`·`scale`(1,1,1). 뼈 이름은 `target` 칸을 같이 씀. 렌더러를 지정하면 그 렌더러에서만 찾음. 경고는 종류별 한 줄(없는 대상 / Humanoid 뼈 / 같은 대상 중복). 기존 프리팹 줄의 `scale`이 1로 채워지는지 미확인(Bone으로 바꿀 때 확인)
- [x] Char-8 [P1] 표정 대응표 에디터 쪽: 블렌드셰이프 이름 드롭다운, 자동 찾기 버튼, `Bone` 줄 "현재 포즈를 1로 기록" 버튼. 새 에디터 파일의 `.meta`는 사용자 에디터 포커스 필요. Char-4 뒤 — 기획: `[vm-Character-Concept]` / 명세: 04 §1b(1b-2, 1b-5, 1b-6)
  - 결과(`a02f9f1`): `Assets/Editor/FaceExpressionEditor.cs`(자동 찾기 버튼, 플레이 중에도 사용 가능)·`FaceExpressionMappingDrawer.cs`(종류별 칸, 드롭다운, 목록에 없는 이름은 `(목록에 없음)` 표시, scale 0 경고, 포즈 기록 버튼은 원본이 FBX일 때만·플레이 중 비활성). 여러 렌더러에 같은 이름이면 렌더러마다 한 줄. 자동 찾기는 Humanoid 뼈를 거르지 않음(실행 때 경고)
- [ ] Char-1 [P2] `MainCharacter`(기즈모)와 `HumanoidCharacter` 정리: `MainCharacter` 내부 HandTrack 중복(필터 중복은 Char-7). 기즈모 테스트를 계속 쓸지 정한 뒤 — 기획: 없음(AI 발견)

## QA. 검증 도구
- [ ] QA-1 [P2] 시나리오 로그 기록기: `Logs/scenario.log`에 `[HH:mm:ss.fff] <event>` 한 줄씩(파일에만, 화면·Console 없음), 이벤트를 남길 정적 메서드 하나. 규칙은 `qa-test` 2절 — 기획: 없음(visha-common 적용, 2026-11-26) / 명세: 없음
