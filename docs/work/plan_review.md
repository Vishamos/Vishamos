# 기획 검토

사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 지운다. 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다.

## 사용자 할 일
- 0-1 명세 01 승인: `해석`·`AI 제안`(설정 키·기본값, 접속·등록 제한 시간, 64KB 초과, 로그 정책, 끊김 판정 등) 확인. 태그는 노션 `[vm-…]` 전환이 끝난 뒤 다시 연결
- 0-3 명세 03·04 승인: `해석`·`AI 제안` 확인. 03은 첫 FBX 내보내기 때 4a 축·크기 설정을 실측해 알려 주면 명세에 적음. 04는 1d·1e 대응표 형식
- 0-4 툰 실루엣 림 확인(명세 05 4g): Console 셰이더 오류 없음, Silhouette/Normal 머티리얼 비교 결과 알려 주기
- 0-5 표정 뼈 모델이 나온 뒤: 표정 대응표 Bone 줄 실행·"현재 포즈를 1로 기록" 확인(명세 04 1b)
- 0-6 잘못된 서버 주소 확인(명세 01 3.2f, 급하지 않음): `ServerHost`를 잘못된 값(예: `a b`)으로 → "재접속을 멈춥니다" 한 줄 뒤 재접속 없음
- 4-2a Face 실측: `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙여 방송처럼 10∼20분 기록 → 요약 CSV 전달(명세 04 1b-10에 씀)
- 0-12 FPS 게임에서 에임 측정(명세 07 4.5n, 06 a13): 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 게임 캐릭터 상체가 도는지 알려 주기(Char-19 뒤). 안 돌면 Synapse에 누적 이동량 송신을 요청
- 0-13 Char-25 확인: `Vishamos_Track` 루트에 `FaceLostFade` 붙이기(Hold 0.5·Return 0.5) → Face 끊으면 머리·표정·시선이 0.5초 뒤 함께 복귀, 몸을 놓치면 팔·상체·손이 내려감. 인스펙터 지연이 줄었는지도(`247945d`)
- 0-16 Char-28 확인(`6327eb0`): `Vishamos_Track`·`Vishamos_Anim`의 `HumanoidBody`에 `Left/Right Twist Bone` 연결(game 캐릭터에 `HumanoidBody`가 없으면 붙이기), 트위스트본의 Rotation Constraint 끄기 → 손목 비틀 때 아래팔 메시가 반쯤 따라 도는지: Animator만, 트래킹(손바닥 뒤집기, 좌우 방향), 손을 화면 밖으로 뺐다 넣을 때 튐 없음, game 모드. `Twist Ratio` 0이면 고정·1이면 손과 같이
- 0-17 Net-8 확인(`f5997fa`, 동작 불변): 컨트롤러에서 `config.get` 답에 키가 다 있는지(recenter 없음, 게임 캐릭터면 action_keys·set_keys), `reconnect_sec` 5 저장·100 경고, 캐릭터를 끄고 `root_locked` → "캐릭터가 없어" 경고, 대화 캐릭터에서 `action_keys` → "게임 캐릭터가 없어" 경고, `body_stats` 뒤 config.json 안 바뀜. 에디터에서 `Assets/Scripts/Network/ICalibration.cs`를 `ECharacterMode.cs`로 이름 바꾸기(안에 enum만 남음)
- 0-18 Net-9 확인(`2fd18af`, 동작 불변): 게임컴 키·마우스·휠 입력으로 게임 캐릭터가 이전처럼 걷고 에임하는지, 컨트롤러 설정 화면(`config.get`·`config.set`) 응답이 이전과 같은지
- 0-19 Char-29 확인(`2e4d877`, 0-20 뒤): 컨트롤러로 `move_keys`를 화살표·좌우만으로 보내 그 키로만 걷는지, `detect` 구성(`Equip` `EquipSword`→1, `null`→0)·hold(`Pose` `Crouch`) 항목을 넣고 감지 값을 바꿔 구성 교체·앉기 유지가 되는지(같은 값 반복엔 변화 없음), 인스펙터에서 종류 `detect`를 골랐을 때 입력란이 보이는지
- 0-20 Char-30·31 에디터 설정(`b2a9559`·`2ea3f34`): ① 에디터에서 `Assets/Scripts/SO/`(`CharacterSO.cs`) 삭제 ② `MotionProfile`(우클릭 Vishamos) 2개 — tracking: mode tracking, controller `TrackingController` / game: mode game, controller `AnimController`, animSets `Anim_Sword`·`Anim_Rifle`, actions(mouse 1 → Action/Once1 once, mouse 2 → Action/Hold1 hold), setKeys(key 49 → 0, key 50 → 1), moveKeys 기본 WASD. 프리팹 인스펙터에서 이 항목들이 빠져 옛 값은 보이지 않음 ③ `CharacterPreset` 2개(대화·게임 id = 컨트롤러 preset id, model `Vishamos_Track`) ④ 씬의 `Vishamos_Track` 삭제, `CharacterSwitcher`에 `presets`·`spawnPoint`·`startCharacter` ⑤ `Vishamos_Anim` Variant는 확인 뒤 삭제. 확인: 시작 캐릭터가 뜨고 방향이 맞는지, 컨트롤러 `character`로 오가며 Console `[캐릭터] … → …`, 대화 캐릭터 트래킹·자리비움, 게임 캐릭터 걷기·에임·클릭·1/2 구성, `action_keys`·`move_keys`·`root_locked`(F10 포함)를 바꾸고 다시 켜도 유지, 플레이를 멈춘 뒤 에셋에 git 변경 없음
