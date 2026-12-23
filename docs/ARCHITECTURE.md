# Vishamos 구조

## 스크립트 (2026-11-23 기준)

```
Assets/Scripts/
  SingletonMonoBehaviour.cs   제네릭 싱글턴 기반 클래스 (Awake에서 Instance 지정)
  MicManager.cs               마이크 입력 → AudioSource 재생, 음량(dB)·피치 계산. 출력은 믹서 MasterVolume으로 끔
  Core/
    FileIOManager.cs                 설정 파일(%LOCALAPPDATA%/VishaSTD/vishamos/config.json) 읽기, 없으면 기본값 생성
    MainManager.cs            MainCharacter 하나를 등록해 두는 싱글턴
    FrameStats.cs             프레임 통계(명세 01 §3.6aa). 시작할 때 스스로 만들어지고 컨트롤러 frame_stats로 켬
  Math/
    OneEuro.cs                One Euro 필터(OneEuro), 3축 묶음(EuroVector3). 네임스페이스 MyMath
  Network/
    SocketManager.cs          VishaSynapse 접속·JSON 등록·재접속 3초·수신(64KB 이어 붙이기). from 31 → BodyReceiveManager
    SynapseProtocol.cs        JSON 메시지 구조체(to, from, type, data)
    Data/GameInputReceiveManager.cs 게임컴 입력(from 121)과 컨트롤러 감지 키(from 41, F13∼F24): rawcode별 키·버튼 상태와 이번 프레임 눌림·뗌, 휠, 마우스 속도(px/초). MainScene `Input` 오브젝트
    Data/BodyReceiveManager.cs      Body v2 검증·해석·보관(BodyFrame), 항상 미러, FrameId 이벤트, 수신 상태. EBodyParts·EHandParts
  Character/
    SimpleCharacter.cs        2D 스프라이트 캐릭터의 마이크 입 움직임. 립싱크(Char-2) 전까지 그대로 둠(2026-12-08 사용자)
    MainCharacter.cs          [테스트] Body 점 필터 + 에디터 기즈모 표시(몸·손·루트). 빌드에는 안 나옴. 지금 안 쓰지만 그대로 둠(2026-12-08 사용자)
    HumanoidCharacter.cs      [테스트] Humanoid 모델에 Body 적용: 팔·척추·손·손가락(FromToRotation), 루트 위치(원점·배율·F9·F10)
    HandTrack.cs              손 21점 필터(손별 초기화, 반복 값 건너뜀). HumanoidCharacter가 씀
    LostFade.cs               놓침 복귀 계산 구조체(hold 뒤 duration에 걸쳐 0→1, SmoothStep). 팔·척추·손·Face 쪽이 씀(명세 02 m25)
    FaceLostFade.cs           캐릭터 루트의 Face 놓침 가중치(hold·duration 인스펙터, 프레임당 한 번 계산). 머리·표정·시선이 읽음
  Space/
    SpaceManager.cs           공간·배치·space_interact 키 처리. 상호작용은 대상에 전달하고 활성인 것 하나만 기억(명세 09 i6a)
    SpaceRoot.cs              공간 프리팹 루트: 캐릭터 기준점, 수정할 면, 고정된 상호작용 오브젝트 목록, 공간별 메인 조명 값
    SpaceObjectSet.cs         지금 공간의 배치 오브젝트. 끄거나 지우기 직전에 SpaceManager에 알림
    ISpaceInteraction.cs      상호작용 인터페이스(Id·Type·IsActive·Trigger·Release)
    SpaceInteractions.cs      오브젝트에 붙은 상호작용 찾기와 목록 JSON
    SpaceChair.cs             앉기(sit). 캐릭터를 sitPoint에 두고 HumanoidCharacter의 HoldPose·ReleasePose를 부름
```

- 상호작용: `SpaceManager` → `ISpaceInteraction.Trigger(캐릭터)` → 구현(`SpaceChair`) → `HumanoidCharacter.HoldPose`. `SpaceManager`는 앉기를, 캐릭터는 의자를 알지 못한다.
- 데이터 흐름: `SocketManager` → `BodyReceiveManager.Receive` → `OnChangeFrameID` 이벤트 → 각 캐릭터가 필터 → `LateUpdate`에서 적용
- `BodyFrame`의 Left/Right는 **미러 후 캐릭터 기준**이다(명세 07 4.3i). 캐릭터는 +z를 바라보는 기준이라, 모델 루트를 y 180° 돌려 카메라를 보게 한다.
- `MainCharacter`와 `HumanoidCharacter`는 서로 독립이고 필터를 각자 가진다. 손 필터는 둘 다 공용 `HandTrack`을 쓴다.
- 캐릭터 적용(휴머노이드, 루트, 손)은 **명세 없이 진행한 테스트 구현**이다. 최종 캐릭터 명세는 `docs/tech_spec/02_character_apply.md`(재료 모음, worklist Doc-3).

## 씬·에셋
- `Assets/Scenes/MainScene.unity`: Main Camera(배경 알파 0), 매니저(`Prefab/Core/FileIOManager.prefab` 안에 SocketManager·BodyReceiver·MainManager 등), 캐릭터 프리팹
- `Assets/Prefab/TestCaptureCharacter.prefab`: 기즈모 테스트용(옛 MainCharacter 프리팹, GUID 유지)
- `Assets/Prefab/InfectedUnitychan.prefab`: Unity-chan + HumanoidCharacter 테스트
- `Assets/Imports/`(비공개 서브모듈): 그림, 테스트용 Unity-chan(머티리얼은 URP로 교체)

## 렌더링
- URP 17.3. Quality 1단계(`Default`) → `Assets/URPDefaultResources/Ultra.asset`. Graphics 기본 파이프라인도 같은 에셋. HDR(64비트)·후처리·Alpha Output 켬. 이 설정에서 OBS 투명 배경 정상(2026-12-16 사용자 확인). Bloom 번짐도 어두운 배경 위 투명 영역에서 잘림 없이 나옴(밝은 배경은 미확인).

## 입력
- Input System 패키지(1.18), 입력 설정은 새 Input System만(`activeInputHandler: 1`). 옛 `Input.*`는 예외가 난다.

## 외부 규약
접속·데이터 형식은 다른 저장소가 기준이다(`CLAUDE.md` 지도). 이 문서에는 옮겨 적지 않는다.
