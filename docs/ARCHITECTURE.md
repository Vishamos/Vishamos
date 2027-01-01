# Vishamos 구조

## 스크립트 (2026-12-26 기준)

`Assets/Scripts/` 아래를 역할별로 적는다. 자세한 동작은 각 파일 머리의 명세 번호를 따라간다.

### 공통 (`SingletonMonoBehaviour.cs`, `Core/`, `Math/`)
- `SingletonMonoBehaviour`: 씬에 하나만 두는 매니저의 기반. `OnAwake`·`OnStart`를 쓴다
- `FileIOManager`: 설정 파일(%LOCALAPPDATA%/VishaSTD/vishamos/config.json) 읽기·저장
- `BroadcastCamera`: 방송 카메라 구도·조정(17, `camera_frame`·`camera_adjust` 키). Main Camera에 붙인다. 구도별 `CinemachineCamera`를 만들고 움직일 때만 `CinemachineBrain`을 갱신한다. 캐릭터 자리 변경은 `CharacterManager`가 알리고, 면 맞춤은 `SpaceManager`가 `RunInFullView`로 감싼다
- `FrameStats`: 프레임 통계(01 §3.6aa). 시작할 때 스스로 만들어지고 컨트롤러 `frame_stats`로 켬
- `OneEuro`: One Euro 필터
- `MicManager`(폴더 밖): 마이크 입력 재생과 음량

### 연결·수신 (`Network/`, 명세 01·07)
- `SocketManager`: Synapse 접속·등록·재접속, 메시지 종류별 분기, `config.get`·`config.set` 공통 처리. 키별 처리는 기능 쪽이 `RegisterConfigKey`로 등록한다(01 §3.6r)
- `SynapseProtocol`: 등록 메시지 구조체
- `ECharacterMode`: 움직임 종류(tracking·game). 캐릭터 쪽이 쓴다
- `Data/BodyReceiveManager`·`FaceReceiveManager`·`GameInputReceiveManager`: 받은 데이터 검증·해석·보관
- `Data/DetectState`: 화면 감지 결과 `detect.state` 보관(정적)
- `Data/FaceRecorder`: Face 값 기록(04 §1b-12)

### 캐릭터 (`Character/`)
- 만들기·바꾸기(08): `CharacterManager`(프리셋·의상·무기·게임 키 처리), `CharacterPreset`·`MotionProfile`(에셋), `OutfitAttacher`(옷·숨김 마스크)
- 몸 적용(02): `HumanoidCharacter`가 순서를 맡고 `HumanoidBody`(팔·척추·손), `HumanoidHead`, `HumanoidRoot`, `HumanoidAway`(자리비움)를 부른다. 보조: `BodyColliderShape`, `HandTrack`, `TrackedBone`, `LostFade`
- 얼굴·눈(04): `FaceExpression`·`FaceExpressionProfile`(에셋), `FaceLostFade`, `EyeGaze` → `EyeGazeDriver`(`EyeGazeUvDriver`), `EyeChanger`(사용자 제작, 고치지 않음)
- 색(11): `CharacterColor`, `EyeTextureSet`
- 촬영(16): `CharacterPhoto`(`character_photo` 키, 프레임 나누기, 촬영 카메라. `CharacterManager`가 자기 오브젝트에 붙임) → `CharacterPhotoPose`(방송 캐릭터의 한 순간 기억) → `CharacterPhotoModel`(그리기만 남긴 촬영용 캐릭터) → `CharacterPhotoStore`(투명 PNG 저장)
- 게임 입력 동작(06): `GameInputKeys`(`action_keys`·`set_keys`·`move_keys`·`states` 형식과 JSON 해석), `GameInputMotion`(그 목록을 Animator에 적용)
- 손 모양(13): `HandGesture`(눌림·뗌을 무기로 보냄. `fist`·`point`는 `ShapeTaker`가 먼저 가져갈 수 있음)
- 무기(10): `WeaponData`(에셋), `WeaponSockets`(손에 붙이기), `WeaponGrip`(받치는 손), `WeaponFunctionInput` → `WeaponFunctions` → `WeaponFunction` 구현(`WeaponChargeEffect`·`WeaponChargeBurst`·`WeaponChargeBeam`·`WeaponLaser`(누르는 동안 레이저)·`WeaponSummon`·`WeaponLightning`), `WeaponBeam`(빔 두 무기가 함께 쓰는 검지 계산과 시작·끝점을 알리는 `Fired` 이벤트), `WorldUpright`, `BonePhysicsAnchor`(매달린 본 피직스의 기준점, 순간이동 처리 12 p8)
- 테스트용: `MainCharacter`(Body 점 기즈모, 지금 안 쓰지만 그대로 둠. 2026-12-08 사용자), `SimpleCharacter`(2D 마이크 입. 립싱크 Char-2 전까지 그대로 둠. 2026-12-08 사용자)

### 공간 (`Space/`, 명세 09)
- `SpaceManager`: 공간·배치·상호작용 키 처리. `SpaceCatalog`(에셋)에서 목록을 읽는다
- `SpaceRoot`: 공간 프리팹 루트(캐릭터 기준점, 수정할 면, 고정 상호작용, 조명 값)
- 면 그림: `SpaceFaceSet` → `SpaceFace`
- 배치 오브젝트: `SpaceObjectSet` → `SpaceObjectImage`
- 전면부 오브젝트(14 §4): `FrontObjectSet`(`SpaceManager`가 만듦. `Camera.main`의 자식으로 놓아 공간이 바뀌어도 남음)
- 그림 폴더 읽기: `SpaceImageStore`
- 상호작용: `ISpaceInteraction`, `SpaceInteractions`(찾기·목록), `SpaceChair`(앉기), `SpaceRocker`(앉아 있는 동안 의자를 흔듦)
- 구운 조명: `Assets/Shaders/BakedSpace.shader`, `SpaceFire`(불빛 일렁임)

### 전환 연출 (`Transition/`, 명세 15)
- `TransitionManager`(`MainManager` 프리팹의 자식 오브젝트): 바꾸는 쪽이 부르는 `Begin`·`End`·`EndMove`, 진행·끝내기, `transition` 키와 저장. 없거나 셰이더 칸이 비면 연출 없이 바로 바뀐다
- `TransitionLayer`: 함께 연출하는 묶음 하나(공간, 캐릭터, 배치, 전면부, 왼손, 오른손). 옛 그림·새 그림과 화면에 그리는 면
- `TransitionCapture`: 고른 렌더러만 방송 카메라와 같은 모습으로 찍는다(채팅창 제외)
- `Assets/Shaders/Transition.shader`: 두 그림을 섞는 무늬. 연출을 늘릴 때 여기와 `ETransitionEffect`에 더한다

### 채팅 (`Chat/`, 명세 14)
- `ChatReceiveManager`(정적): `chzzk.chat` 검증 뒤 `Received` 이벤트로 알림
- `ChatBoard`(채팅창 배치 오브젝트 루트): 글자 정리, 줄 쌓기·밀려나기·풀, 빔(`WeaponBeam.Fired`) 판정 전달, 불티 파티클, 집기·던지기, 가리켜 강조, 쓸어 치우기, 시험 채팅
- `ChatLine`(채팅 하나, `TextMeshPro`): 줄바꿈·자르기, 글자 정점 색, 이동·흐려짐, 화면 겹침 판정·태우기, 손 따라가기·날아가기
- 이모티콘(14 §5): `ChatEmojiStore`(주소 검사·받기·저장) → `ChatEmojiImage`(머리 검사·줄이기)·`GifFirstFrame`(GIF 첫 장면) → `ChatEmojiAtlas`(그림 한 장에 모아 TMP 스프라이트 글자로 등록)

### 에디터 도구 (`Assets/Editor/`)
- `BuildVersionStamper`(01 §3.6ac), `MotionProfileCollector`(08 c19), `MaterialJsonApplier`(05 §9), 인스펙터: `MotionProfileEditor`·`FaceExpressionEditor`·`FaceExpressionMappingDrawer`

### 흐름
- 트래킹: `SocketManager` → `BodyReceiveManager.Receive` → `OnChangeFrameID` 이벤트 → 캐릭터가 필터 → `LateUpdate`에서 적용
- 상호작용: `SpaceManager` → `ISpaceInteraction.Trigger(캐릭터)` → 구현(`SpaceChair`) → `HumanoidCharacter.HoldPose`. `SpaceManager`는 앉기를, 캐릭터는 의자를 알지 못한다
- 전환 연출: 바꾸는 쪽(`CharacterManager`·`WeaponSockets`·`SpaceManager`·`SpaceChair`·`SpaceObjectSet`·`FrontObjectSet`) → `TransitionManager.Begin`(옛 모습 찍기) → 바꾸기 → `End` → 매 프레임 `LateUpdate` 맨 뒤에서 새 모습 찍기 → 방송 카메라가 그리는 동안만 새것을 숨기고 섞은 그림을 그림
- `BodyFrame`의 Left/Right는 **미러 후 캐릭터 기준**이다(명세 07 4.3i). 캐릭터는 +z를 바라보는 기준이라, 모델 루트를 y 180° 돌려 카메라를 보게 한다

## 씬·에셋
- `Assets/Scenes/MainScene.unity`: Main Camera(배경 알파 0, `BroadcastCamera`)와 `Prefab/Core/`의 `MainManager`(접속·수신·설정·마이크), `CharacterManager`, `SpaceManager` 프리팹. 캐릭터는 `CharacterManager`가 실행 중에 만든다
- `Assets/_SO/`: 캐릭터 프리셋, 움직임·표정 프로필, 무기, 공간 목록 에셋
- `Assets/Prefab/Vishamos.prefab`: 기본 모델
- `Assets/Prefab/Character/TestCaptureCharacter.prefab`: 기즈모 테스트용
- `Assets/Imports/`(비공개 서브모듈): 모델·그림·애니메이션 원본

## 렌더링
- URP 17.3. Quality 1단계(`Default`) → `Assets/URPDefaultResources/Ultra.asset`. Graphics 기본 파이프라인도 같은 에셋. HDR(64비트)·후처리·Alpha Output 켬. 이 설정에서 OBS 투명 배경 정상(2026-12-16 사용자 확인). Bloom 번짐도 어두운 배경 위 투명 영역에서 잘림 없이 나옴(밝은 배경은 미확인).

## 입력
- Input System 패키지(1.18), 입력 설정은 새 Input System만(`activeInputHandler: 1`). 옛 `Input.*`는 예외가 난다.

## 외부 규약
접속·데이터 형식은 다른 저장소가 기준이다(`CLAUDE.md` 지도). 이 문서에는 옮겨 적지 않는다.
