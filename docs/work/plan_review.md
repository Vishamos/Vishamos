# 기획 검토

- 사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 그 행을 지운다.
- 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다.
- 여러 단계 실행 확인은 `사용자확인` 이슈(지금: Vishamos-#12)에 있다.
- 표의 칸 안에서는 단계·확인할 것마다 `<br>`로 줄을 나눈다.

## 사용자 할 일

### 에디터 작업

| 번호 | 할 일 | 확인·주의 |
|---|---|---|
| **0-26**<br>캐릭터 합치기<br>(가장 먼저) | 1. `Default_Anim`의 `trackingMotion`에 `Vishamos_Default_Track` 넣기<br>2. `animatorMotion`에 `Vishamos_Default_Anim`이 있는지 확인<br>3. MainScene `CharacterSwitcher`의 `presets`에서 `Default_Track` 빼기<br>4. `startCharacter`를 `default_anim`으로 바꾸기(지금 값 `default_track_IK`는 없는 id)<br>5. `Default_Track` 에셋 삭제 | - 1을 빠뜨리면 트래킹을 고를 수 없음<br>- id를 바꾸면 컨트롤러 프리셋의 캐릭터도 다시 골라야 함<br>- 처음 켤 때 `저장된 캐릭터 …가 목록에 없음`이 나올 수 있음(캐릭터나 움직임을 바꾸면 없어짐)<br>- 명세 08 c10·c20, `3413fe3` |
| **0-23**<br>무기 에셋 | 1. `WeaponType.cs` 삭제(이제 안 씀)<br>2. Create › Vishamos › Weapon Data로 무기마다 에셋 만들기(`Sword`는 새 칸을 다시 채우기)<br>3. `slot`: 주무기만 `main`, 보조무기만 `sub`, 둘 다 `both`<br>4. 주무기로 쓸 무기는 `mainHand`·`allowSub`·`controller` 채우기<br>5. `Default_Anim`(`CharacterPreset`)의 `Weapons`에 넣기. 트래킹·애니메이터가 같이 씀 | - 구성 키 1·2는 `Weapons`의 첫째·둘째 주무기를 고름(빈 칸이거나 `sub`면 동작하지 않음)<br>- `controller`를 비우면 기본 모션<br>- 명세 10 w2·w5·w31 |
| **0-24**<br>손 소켓과 무기 프리팹 | 1. 모델 프리팹 루트에 `WeaponSockets` 붙이기<br>2. 양손 뼈 아래 빈 오브젝트를 `leftSocket`·`rightSocket`에 연결<br>3. 무기 프리팹은 빈 루트를 쥐는 위치로 두고 그 아래에 메시<br>4. Weapon Data `prefab`에 넣기 | - 주무기가 `mainHand` 쪽 손에 붙는지<br>- 그 뒤 명세 10 §6 표로 확인(보조무기와 `weapon`을 보내는 행은 컨트롤러 VishasController-#16 뒤)<br>- 명세 10 w2·w8 |
| **0-25**<br>두손 무기<br>(보류: 0-24 확인 뒤) | 1. 무기 프리팹 루트에 `WeaponGrip` 붙이기<br>2. 자루의 받치는 자리에 빈 오브젝트를 만들어 `supportPoint`에 연결(받치는 손 소켓이 이 오브젝트와 같은 위치·방향이 됨) | - 걷기·에임 중 손이 자루에서 떨어지지 않는지<br>- 팔꿈치가 튀지 않는지<br>- 대화 캐릭터 팔이 전과 같은지(팔꿈치 계산을 함께 쓰게 바뀜)<br>- 끄기: `supportWeight` = 0<br>- 명세 10 w20∼w24 |
| **0-19**<br>공간 `room` 연결 | 1. Room 프리팹 인스턴스를 씬 SpaceManager 아래에 놓기<br>2. `spaces[room].root`에 넣기 | - 0-18 확인 전에만 하면 됨(그 전엔 시작 경고 한 줄과 함께 목록에서 빠짐)<br>- 실행 확인 목록은 Vishamos-#16<br>- 나중 프리팹 방식은 명세 09 s17 보류 |

### 실행 확인 (Body 트래킹)

| 번호 | 할 일 | 확인·주의 |
|---|---|---|
| **0-14**<br>팔 IK 반대편 손 | 가슴 높이에서 손을 반대편으로 넘기기 | - 팔꿈치가 `defaultElbowAngle`로 유지되는지<br>- 어깨 앞을 지날 때 튀지 않는지<br>- 명세 02 m30c |
| **0-15**<br>높은 손·몸 충돌<br>(0-14와 함께 가능) | 1. 모델 프리팹 루트에 `BodyColliderShape` 붙이기<br>2. Scene 뷰 Gizmo로 머리 구·가슴·배 캡슐을 몸에 맞추기<br>3. 손을 머리 높이로 올리기, 가슴·배에 대기 | - 손을 올리면 팔꿈치가 45° 쪽으로 접히고 머리에 안 묻히는지<br>- 어깨 아래는 예전 각도인지<br>- 가슴·배 표면에서 손이 멈추는지<br>- Game 뷰에 Gizmo가 안 보이는지<br>- 명세 02 m37∼m37b, `f93fa23` |
| **0-16**<br>손가락 마디 z 보정 | 주먹을 카메라 쪽으로 향하기, 주먹 쥐기, 평소 손동작 | - 마디가 덜 찌그러지는지<br>- 주먹 쥘 때 손바닥 안쪽으로 접히는지(바깥으로 말리면 z 부호 가정이 틀림)<br>- 평소 손동작이 그대로인지<br>- 끄기: MotionProfile `fingerMinSeg`·`fingerTipMinSeg` = 0<br>- 명세 02 m38, `27d16e5` |
| **0-17**<br>Body 필터 뒤 보간 | 1. VishasBody를 최신(`e29ba7d`, OneEuro 적용)으로 띄우기<br>2. `poseSmoothTime`을 0.05 → 0.03으로 바꿔 비교 | - 떨림·계단 끊김과 손 지연<br>- 0.03이 괜찮으면 기본값을 줄임, 아니면 0.05 유지<br>- `useFilter`·`useRootFilter`는 꺼 둔 채로<br>- 명세 02 m19 |

### 때가 되면 할 일

| 번호 | 시점 | 할 일·확인 |
|---|---|---|
| **4-2a**<br>Face 실측 | 다음 방송·연습 때 | 1. `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙이기<br>2. 10∼20분 기록<br>3. 요약 CSV 전달(명세 04 1b-10에 씀) |
| **0-12**<br>에임 측정 | FPS 게임을 할 때 | - 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 게임 캐릭터 상체가 도는지<br>- 안 돌면 Synapse에 누적 이동량 송신을 요청<br>- 명세 07 4.5n, 06 a13 |
| **0-18**<br>공간 전환 | 컨트롤러 `space`·`space_pose` 연동 뒤,<br>또는 `Start Space`를 바꿔 켜 보며<br>(컨트롤러 없이는 F키가 없음) | - 캐릭터가 공간 기준점에 서는지<br>- 투명 공간에서 OBS에 캐릭터만 보이는지<br>- 명세 09 §2 표 |
| **0-27**<br>움직임·감지 키 | 컨트롤러가 `motion`과 감지 키를 구현한 뒤 | - 트래킹 ↔ 애니메이터 전환, 다시 켜도 유지되는지<br>- 트래킹 중 키로 무기만 바뀌고 걷기·에임·동작은 없는지<br>- 감지 키(F13∼F24)로 무기·동작이 바뀌는지, 프리셋 적용 직후에도 되는지<br>- 명세 08 §2, 07 4.5p |
| **0-22**<br>전환 없이 키 편집 | 컨트롤러가 프리셋별 키 편집을 구현한 뒤 | - 방송 중이 아닌 프리셋의 키를 저장해도 화면 캐릭터·지금 키가 그대로인지<br>- 그 프리셋으로 바꾸면 저장한 키가 쓰이는지<br>- 지금 쓰는 프리셋의 키는 저장하면 바로 바뀌는지<br>- 명세 01 3.6v, 08 c17-1·c17-2, `098efb4` |
| **0-3**<br>FBX 축·크기 | 첫 FBX 내보내기 때 | - 4a 축·크기 설정을 실측해 알려 주면 명세 03에 적음<br>- 04는 1d·1e 대응표 형식 확인 |
| **0-5**<br>표정 뼈 | 표정 뼈 모델이 나온 뒤 | - 표정 대응표 Bone 줄 실행<br>- "현재 포즈를 1로 기록" 확인<br>- 명세 04 1b |

### 정할 것 (0-21, 점검에서 나온 결정)

하나씩 답하면 명세·작업으로 옮긴다.

| 번호 | 지금 상태 | 정할 것 | 권장 |
|---|---|---|---|
| **②** | MicManager·SimpleCharacter는 옛 2D 캐릭터만 씀 | 립싱크(Char-2) 전까지 끄거나 지울지 | SimpleCharacter·안 쓰는 MicManager.prefab 삭제<br>MicManager는 Char-2 때 다시 |
| **③** | `MainCharacter`·`TestCaptureCharacter.prefab`을 어디서도 안 씀 | 삭제 여부 | 삭제 |
| **④** | `CharacterSwitcher`·`SpaceManager`가 coding-rule 싱글톤 규칙(`…Manager` + `SingletonMonoBehaviour`)과 다름 | 규칙에 맞출지 | 맞춤<br>(에디터에서 파일 이름 변경 필요) |
| **⑤** | 부위 컴포넌트(HumanoidBody·Head·Root) 체크를 끄면 F7∼F10 키만 꺼지고 적용은 계속 | 체크를 끄면 "없음"으로 볼지 | - |
| **⑥** | 끊긴 뒤의 끊김 이유는 컨트롤러에 도착할 수 없음 | 3.6d·규약 README §3 문구를 "연결 중 생긴 것만"으로 고치고<br>죽은 `controllerReason`을 삭제할지 | 고침 |
| **⑦** | `config.json`을 다시 쓸 때 모르는 키가 사라짐 | 그대로 둘지 | - |
| **⑧** | 하위 상태 머신 안 동작 이름(`Sub.Once1`) | 쓸 계획이 있는지<br>(있으면 실행 확인 뒤 수집기를 경로로 바꿈) | - |
| **⑨** | 명세 02·05·06·07·08 상태가 "초안" | 승인할지(05는 `AI 제안` 9행) | - |
