# Vishamos 프로토콜 (Vishamos ↔ 컨트롤러)

Vishamos(버추얼 캐릭터, 시그니처 11)가 컨트롤러(VishasController, 시그니처 41)와 주고받는 설정·명령·로그다. Vishamos는 Body(31)·Face(22)에서 받기만 하고 보내는 데이터 형식은 없으므로, 이 문서는 컨트롤러 연동만 다룬다.

- 기준: 기술 명세 [`docs/tech_spec/01_synapse_link.md`](../tech_spec/01_synapse_link.md) §3.1, §3.6. 이 문서는 컨트롤러가 지킬 부분만 옮긴 것이다. 둘이 다르면 명세가 맞고, 이 문서를 고친다.
- 접속·등록·헤더 `[to, from]`·에러 규칙과 `config.get`·`config.set`·`log`의 `type`·`data` 형식은 VishaSynapse 프로토콜(`Vishamos/VishaSynapse`의 `docs/protocol/README.md`) §5b를 따른다. 이 문서는 Vishamos가 쓰는 키와 동작이다.
- 상태: 구현됨(2026-11-30), 컨트롤러 연동 실행 확인 전.
- 갱신: 2026-11-30 (처음 작성, `body_stats` 추가), 2026-12-01 (§2 `upper_mode`·`away`·`stance_keys`), 2026-12-01 (§2 `character`·`action_keys`·`set_keys` 추가, `upper_mode`·`stance_keys` 삭제), 2026-12-02 (§2 `outfit` 추가, warn에 동작 이름·구성 번호 없음, 대화 캐릭터 경고 추가), 2026-12-02 (§1 `detect.state`, §2 `move_keys`·`"input":"detect"`, §2.2 추가), 2026-12-03 (§2 `root_locked`·`character`·`outfit`·`action_keys`·`set_keys`·`move_keys`를 Vishamos가 저장), 2026-12-03 (§2 `game` 추가, 게임 입력 목록을 캐릭터·게임별로 저장, 없는 동작 이름 warn 삭제), 2026-12-03 (§1·§2.3 `characters.get` 추가), 2026-12-05 (§1·§2·§2.4 `space`·`space_pose`·`spaces.get` 추가), 2026-12-05 (§2 `away` 삭제. 자리비움은 Vishamos 자동 판정만), 2026-12-07 (§1·§2.5 `keys.get`·`keys.set` 추가), 2026-12-07 (§2 `weapon` 추가, `set_keys` 항목을 무기 이름으로도 씀, §2.3 `sets`에 `weapon` 추가·`name`이 무기 이름으로 바뀜·대화 캐릭터도 `sets`를 채움), 2026-12-07 (주무기·보조무기: §2 `sub_weapon` 추가, `set_keys` 항목에 `sub_weapon`, §2.3 `sets`에 `slot`·`allow_sub`), 2026-12-07 (§2 `motion` 추가, `set_keys`를 트래킹에서도 받음, §2.3 `mode` 대신 `motions`, §1·§2.6 컨트롤러 `obs.input.key` 추가), 2026-12-08 (§1·§2.5 `keys.get`·`keys.set` 삭제. 절 번호 2.5는 비워 둠), 2026-12-08 (§2 `root_locked`는 캐릭터가 없어도 저장·읽기. 동작은 2026-12-05부터 같음), 2026-12-08 (§3 연결 중 생긴 로그만 보냄. 도착할 수 없던 끊김 이유·재접속 중단·설정 파일 오류를 빼고 설정 저장 실패를 적음. 동작은 같음), 2026-12-08 (§2 `outfit` 동작: 캐릭터별 저장, 무기 유지. §2.3 `outfits`를 채움), 2026-12-09 (§2 `colors`·`toon_colors`·`eye` 추가, §2.3 `eyes` 추가), 2026-12-09 (§2.3 `eyes`를 의상별 객체에서 캐릭터별 배열로), 2026-12-09 (§2 `colors`를 의상별 색 항목 이름 객체로 바꿈, §2.3 `colors` 추가), 2026-12-16 (§2 `weapon_func_keys`·`gesture`, §2.3 `funcs` 추가), 2026-12-16 (§2 `weapon_func_keys`의 `func`에 3 추가, 항목에서 `weapon`·`type` 삭제, §2.3 `funcs` 삭제), 2026-12-16 (§2 `weapon_func_keys`의 `shape`에 `point` 추가), 2026-12-17 (§2·§3.2 `frame_stats` 추가), 2026-12-17 (§2.4 `faces`, §1·§2·§2.7 `space_images.get`·`space_faces`·`space_face_fit` 추가), 2026-12-17 (§2·§2.7 `space_faces` 면 초기화 `null`, 그림 크기 한도 추가), 2026-12-18 (§1·§2·§2.8 `space_objects.get`·`space_object_add`·`space_objects` 추가), 2026-12-18 (§2·§2.8 `space_objects_set` 추가, 처리 순서에 넣음), 2026-12-22 (§2·§2.9 `space_interact`, §2.4 `interactables`, §2.8 `interactions` 추가), 2026-12-24 (§2 `action_keys` 항목에 선택 `weapon` 추가), 2026-12-24 (§2 `set_keys` 항목에 선택 `pose` 추가), 2026-12-25 (§2 읽기 전용 `version` 추가), 2026-12-25 (§2·§2.10 `states` 추가, 처리 순서에 넣음, §3 warn 추가), 2026-12-25 (§2 `weapon_func_keys` 제스처 모양 `victory` 추가), 2026-12-25 (§2·§2.11 `front_objects_set`·`front_object_add`·`front_objects` 추가, 처리 순서에 넣음), 2026-12-26 (§2·§2.12 `transition` 추가, 처리 순서에 넣음), 2026-12-28 (§1·§2.3 `characters.get`의 `sets`에서 `actions`를 빼고 `actions.get` 추가, §1 64KB 초과 메시지, §3 warn 추가), 2026-12-30 (§2·§3.3 `face_record` 추가), 2027-01-01 (§2·§3.4 `character_photo` 추가, 처리 순서에 넣음), 2027-01-01 (§2 `camera_frame`·`camera_adjust`, §2.13 방송 카메라), 2027-01-01 (§2 `space_pose` 부드러운 이동)

---

## 1. 메시지
| 방향 | `type` | `data` |
|---|---|---|
| 41 → 11 | `config.get` | `""` |
| 11 → 41 | `config.get` | §2 키 중 읽을 수 있는 것 전체 (예: `{"reconnect_sec":3,"register_timeout_sec":10,"root_locked":true}`) |
| 41 → 11 | `config.set` | 바꿀 키만. 처리 뒤 Vishamos가 `config.get` 답과 같은 형식으로 현재 값을 보낸다 |
| 11 → 41 | `log` | `{"level": "error"\|"warn"\|"info", "message": "<로그 줄>", "time": <Unix ms>}` (§3) |
| 41 → 11 | `characters.get` | `""` |
| 11 → 41 | `characters.get` | 캐릭터 목록(§2.3). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `actions.get` | `{"character":"<id>","set":<구성 번호>}` (§2.3) |
| 11 → 41 | `actions.get` | 그 무기의 동작 목록(§2.3). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `spaces.get` | `""` |
| 11 → 41 | `spaces.get` | 공간 목록(§2.4). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `space_images.get` | `""` |
| 11 → 41 | `space_images.get` | 배경 그림 목록(§2.7). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `space_objects.get` | `""` |
| 11 → 41 | `space_objects.get` | 배치 오브젝트 목록(§2.8). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `detect.state` | `{"group": "<묶음 이름>", "value": "<보낼 값>"\|null}` (§2.2). 답장 없음 |
| 41 → 11 | `obs.input.key` | `{"state":"down"\|"up","keycode":0,"rawcode":124∼135}` (§2.6). 답장 없음 |

- Vishamos는 Synapse에 등록된 상태(연결성공)에서, `from`이 41이고 `type`이 `config.get`·`config.set`·`characters.get`·`actions.get`·`spaces.get`·`space_images.get`·`space_objects.get`·`detect.state`·`obs.input.key`인 JSON만 처리한다. 다른 메시지는 무시한다.
- Vishamos는 64KB를 넘는 메시지를 보내지 않고 log warn `[Synapse] <type> 메시지가 64KB를 넘어 보내지 않음`을 보낸다. 이때 그 요청의 답은 오지 않는다.
- 모르는 키는 무시한다. **서버 주소·포트와 정면 보정 값은 키에 없다**(읽기·쓰기 모두 불가). 서버 주소를 바꾸려면 Vishamos PC의 `%LOCALAPPDATA%/VishaSTD/vishamos/config.json`을 직접 고친다.

## 2. 키
| 키 | 형식·허용 범위 | `config.get` 답 | 저장 | 적용 시점 |
|---|---|---|---|---|
| `reconnect_sec` | 수, 0 초과 60 이하 | 있음 | 저장 | 다음 재접속부터 |
| `register_timeout_sec` | 수, 0 초과 60 이하 | 있음 | 저장 | 다음 등록부터 |
| `root_locked` | `true`/`false`. 루트(캐릭터 위치) 이동 고정 | 있음 | 저장(캐릭터와 관계없는 값 하나). 처음 켤 때 `true` | 바로 |
| `recenter` | `"body"`·`"head"`·`"root"` (§2.1) | 없음(쓰기 전용) | 보정 값은 Vishamos가 저장 | 바로 |
| `character` | 문자열. 화면에 낼 캐릭터(체형) id(Vishamos 인스펙터 목록). `motion` 없이 보내면 지금 움직임을 유지하고, 새 캐릭터가 지원하지 않으면 지원하는 쪽이 된다. 바꾸면 캐릭터 안의 실행 상태(구성 번호 등)는 새로 시작하고, `action_keys`·`set_keys`·`move_keys`·`weapon_func_keys`·`states`는 그 캐릭터와 지금 `game`에 저장된 값(`outfit`은 아래 예외). 목록에 없는 id면 `[설정] character 값이 잘못됨` | 있음 | 저장. 켤 때 마지막 캐릭터(없으면 Vishamos 시작 캐릭터) | 바로 |
| `motion` | `"tracking"`(트래킹) 또는 `"animator"`(애니메이터: 게임컴 입력으로 이동·에임·동작). 캐릭터와 따로 고른다. 바꾸면 캐릭터를 새로 만들어 무기는 맨손이 되므로 `weapon`을 함께 보낸다. 형식이 틀리거나 그 캐릭터의 `motions`(§2.3)에 없으면 `[설정] motion 값이 잘못됨` | 캐릭터가 있을 때만 | 저장. 처음은 `tracking`(지원하지 않으면 `animator`) | 바로 |
| `game` | 문자열(1자 이상) 또는 `null`. 지금 게임 id(컨트롤러 preset이 정함). `action_keys`·`set_keys`·`move_keys`·`weapon_func_keys`·`states`를 캐릭터·게임 쌍마다 저장하고 불러오는 데 쓴다. 바꾸면 그 쌍에 저장된 목록을 쓰고, 저장된 것이 없으면 빈 목록(키를 눌러도 동작 없음). `null`이면 캐릭터별 목록(없으면 빈 목록). 캐릭터를 바꿔도 유지 | 있음 | 저장. 처음은 `null` | 바로 |
| `outfit` | 문자열. 지금 캐릭터의 의상 id(§2.3 `outfits`). 의상만 바꾸면 무기·자세와 지금 상태(§2.10)는 유지하고 나머지 실행 상태는 새로 시작한다. 목록에 없는 id면 `[설정] outfit 값이 잘못됨`. `character`를 바꿀 때 새 캐릭터에 같은 의상 id가 있으면 그 의상을 유지하고, 없으면 새 캐릭터에 저장된 의상, 그것도 없으면 첫 의상 | 캐릭터가 있을 때만 | 저장(캐릭터별). 처음은 그 캐릭터 목록의 첫 의상 | 바로 |
| `action_keys` | 배열. 항목 `{"input":"key"\|"mouse","code":정수,"layer":"레이어 이름","state":"상태 이름","type":"once"\|"hold"}`: 게임컴 입력(키보드 rawcode 0∼255, 마우스 버튼 1∼5)을 누르면 캐릭터 Animator의 그 레이어·상태 동작을 재생. `once`는 끝나면, `hold`는 입력을 떼면 원래 상태로 돌아감. 게임 캐릭터에서만 동작. 형식이 틀린 항목이 하나라도 있으면 전체 거부(이름이 지금 구성의 Animator에 없는 항목은 그 구성에서만 건너뜀, log 없음. 구성마다 Animator가 달라 같은 입력에 구성별로 다른 상태를 둘 수 있음). 선택 `"weapon":"무기 이름"\|null`을 넣으면 그 주무기를 들었을 때만 재생(`null`은 맨손, 없으면 항상). 이름은 §2.3 `sets`의 `weapon`. 목록에 없는 이름은 오류 없이 재생되지 않음 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 빈 목록 | 바로 |
| `set_keys` | 배열. 항목 `{"input":"key"\|"mouse","code":정수,"weapon":"주무기 id"\|null,"sub_weapon":"보조무기 id"\|null}`: 입력을 누르면 그 주무기(`null`은 맨손)와 보조무기(`null`이거나 없으면 보조무기 없음)로 바뀌고 다른 구성 키까지 유지. 항목 하나가 무기 프리셋 하나다. `"weapon"` 대신 `"set":정수`(§2.3 `sets`의 번호, 0 맨손, 보조무기 없음)도 된다. `weapon`과 `set`은 항목마다 하나만 있어야 하고, 둘 다 있거나 없거나 `set`에 `sub_weapon`이 붙으면 형식 오류. 선택 `"pose":"자세 상태 이름"\|null`을 넣으면 그 구성 동안 그 팔 자세를 유지한다(`null`은 자세 없음, 없으면 주무기에 정해진 기본 자세. 맨손과 `set` 형식에도 됨). 이름은 §2.3 `actions` 중 `layer`가 `UpperPose`인 `state`(`Empty` 제외). 목록에 없는 이름은 오류 없이 자세 없음. 문자열·`null`이 아니면 형식 오류. `animator`에서만 쓰고 `tracking`에서는 저장만 한다. 이름으로 보내면 Vishamos에서 무기 순서를 바꿔도 같은 무기를 가리킨다. 받은 형식 그대로 저장하고 답한다. 목록에 없는 이름·번호는 형식 오류가 아니며 그 항목만 쓰지 않고 log warn(§3). 보조무기만 쓸 수 없으면 log warn 뒤 주무기만 든다. 두 움직임 모두에서 동작한다(`tracking`에서는 손의 무기만 바뀜). 항목 하나라도 범위 밖이면 전체 거부 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 빈 목록 | 바로 |
| `move_keys` | 객체 `{"forward":[정수…],"back":[…],"left":[…],"right":[…]}`: 방향마다 게임컴 키보드 rawcode(0∼255) 목록. 그중 하나라도 누르면 그 방향으로 이동. 빈 배열인 방향은 쓰지 않음(예: 좌우만 쓰는 게임). 네 방향 모두 있어야 함. 게임 캐릭터에서만 동작. 하나라도 범위 밖이면 전체 거부 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 빈 목록 | 바로 |
| `weapon` | 문자열 또는 `null`(맨손). 지금 캐릭터가 들 주무기 id(§2.3 `sets`에서 `slot`이 `main`·`both`인 `weapon`). 두 움직임 모두 받는다. `animator`는 주무기에 맞는 모션으로도 바뀐다. `sub_weapon` 없이 보내면 보조무기는 없음이 된다. `set_keys` 입력과 겹치면 나중에 들어온 쪽을 따른다. 형식이 틀리거나 그 캐릭터 목록에 없거나 주무기로 쓸 수 없으면 바꾸지 않고 `[설정] weapon 값이 잘못됨`(함께 온 `sub_weapon`도 적용하지 않음) | 캐릭터가 있을 때만(맨손이면 `null`) | 저장 안 함. 켤 때와 `character`·`motion`을 바꿀 때 맨손. 유지하려면 컨트롤러가 다시 보낸다 | 바로 |
| `sub_weapon` | 문자열 또는 `null`(없음). 주무기의 반대 손에 들 보조무기 id(§2.3 `sets`에서 `slot`이 `sub`·`both`인 `weapon`). `sub_weapon`만 보내면 주무기는 그대로다. 모션은 바뀌지 않는다. 주무기의 `allow_sub`가 `false`면 손에 붙지 않고 `null`로 남는다(오류 아님). 형식이 틀리거나 그 캐릭터 목록에 없거나 보조무기로 쓸 수 없으면 `[설정] sub_weapon 값이 잘못됨` | 캐릭터가 있을 때만(없으면 `null`) | 저장 안 함. `weapon`과 같음 | 바로 |
| `weapon_func_keys` | 배열. 항목 `{"func":1\|2\|3,입력}`. 입력은 `"input":"key"\|"mouse","code":정수`(범위는 `set_keys`와 같음) 또는 `"input":"gesture","shape":"fist"\|"open"\|"point"\|"victory"`(주먹·손 펼치기·검지만 펴기·검지와 중지만 펴기). 입력은 무기와 관계없이 기능 번호에 걸고, 지금 손에 든 무기의 그 번호 기능이 발동한다. 누르는 동안·켜고 끄기·한 번 실행은 Vishamos의 무기가 정한다. 그 기능이 없는 무기는 눌러도 아무 일이 없다. 제스처는 그 손에 든 무기만 발동하고(캐릭터 기준 왼손·오른손), `tracking`에서만 동작한다. 키·마우스는 두 움직임 모두에서 동작하고, 양손에 무기를 들었으면 둘 다 발동한다. `detect` 입력은 받지 않는다(감지 키 §2.6은 `key`로 된다). 항목 하나라도 형식이 틀리면 전체 거부 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 빈 목록 | 바로(누르고 있던 기능은 뗀 것으로 처리) |
| `states` | 배열. 상태 목록(§2.10). 상태마다 진입 입력, 무기·자세, 시점·이동 잠금, 그 상태에서만 쓰는 키를 둔다. 빈 배열이면 상태 없이 나머지 키만으로 동작한다. 게임 캐릭터에서만 동작. 하나라도 형식이 틀리면 전체 거부하고 `[설정] states 값이 잘못됨` | 게임 캐릭터일 때만 | 저장(캐릭터·`game`별). 처음은 빈 목록. 지금 어느 상태인지는 저장하지 않는다 | 바로 |
| `gesture` | `true`/`false`. 제스처 인식 전체 스위치. `false`면 제스처로 켠 `hold` 기능이 바로 꺼지고 제스처를 인식하지 않는다. 키·마우스는 그대로 | 있음 | 저장. 처음은 `true` | 바로 |
| `colors` | 객체 `{"<색 항목 이름>":"#RRGGBB"\|null, …}`. 이름은 지금 의상의 색 항목(§2.3 `colors`). 색은 Vishamos가 그 항목에 정해 둔 머티리얼·슬롯의 색 맵이 칠한 곳에 섞인다. `null`은 머티리얼 원래 값. 보낸 이름만 바꾸고 빠진 이름은 그대로. 지금 의상에 없는 이름이나 형식이 틀린 값이 하나라도 있으면 전체 거부 | 캐릭터가 있을 때만. 지금 의상의 모든 이름과 값(받은 적 없으면 `null`, 항목이 없으면 `{}`) | 저장 안 함. 켤 때와 `character`·`motion`·`outfit`을 바꿀 때 원래 값. 유지하려면 컨트롤러가 다시 보낸다 | 바로 |
| `toon_colors` | 객체 `{"shade":"#RRGGBB"\|null,"rim":"#RRGGBBAA"\|null,"outline":"#RRGGBB"\|null}`: 툰 그림자 색, 림 색(`AA` = 세기, `00`이면 림 끔), 외곽선 색. 캐릭터의 모든 툰 머티리얼에 같은 값. `null`은 머티리얼 원래 값. 세 키 모두 있어야 함 | 캐릭터가 있을 때만(받은 적 없으면 세 값 `null`) | 저장 안 함. `colors`와 같음 | 바로 |
| `eye` | 문자열 또는 `null`(원래 텍스처). 지금 캐릭터의 눈 텍스처 id(§2.3 `eyes`, 의상과 관계없음). 목록에 없거나 형식이 틀리면 `[설정] eye 값이 잘못됨` | 캐릭터가 있을 때만(받은 적 없으면 `null`) | 저장 안 함. `colors`와 같음 | 바로 |
| `space` | 문자열. 캐릭터 뒤 공간(배경) id(Vishamos 인스펙터 목록, §2.4). 투명 공간도 id 하나다. 바꾸면 캐릭터를 그 공간의 기준점 + 그 공간에 저장된 `space_pose`에 다시 놓는다. `full` 구도의 카메라는 움직이지 않는다(§2.13). 목록에 없는 id면 `[설정] space 값이 잘못됨` | 있음 | 저장. 켤 때 마지막 공간(없으면 Vishamos 시작 공간) | 바로 |
| `space_pose` | 객체 `{"x":수,"y":수,"z":수,"yaw":수}`: 지금 공간 안 캐릭터 위치 조정(미터, 공간 기준점 기준)과 Y축 회전(도, −180∼180으로 감아 씀). 네 값 모두 있어야 함 | 있음(지금 공간의 값, 없으면 모두 0) | 저장(공간별) | 바로. 이것만 보내면 짧게(기본 약 0.15초) 부드럽게 따라가고, `space`와 함께 보내면 즉시 옮긴다 |
| `camera_frame` | `"full"`(전신)·`"bust"`(상반신)·`"face"`(얼굴). 방송 카메라의 구도(§2.13). 다른 값이면 `[설정] camera_frame 값이 잘못됨` | 지금 구도 | 저장 안 함. 켤 때 `full` | 바로(0.5초 동안 부드럽게 이동) |
| `camera_adjust` | 객체 `{"x":수,"y":수,"z":수,"yaw":수,"pitch":수,"zoom":수}` 중 보낸 것만, 또는 `null`. 지금 구도의 조정값을 바꾸고, `null`이면 그 구도의 조정을 모두 기본으로 되돌린다(§2.13). 하나라도 수가 아니거나 범위 밖이면 전체 거부하고 `[설정] camera_adjust 값이 잘못됨`. 모르는 키는 무시 | 지금 구도의 여섯 값 | 저장(구도별) | 바로(0.15초 동안 따라감) |
| `space_faces` | 객체 `{"<면 id>":{…}}`: 지금 공간의 배경 면 설정(§2.7). 보낸 면의 보낸 값만 바뀐다. 면 값이 `null`이면 그 면을 기본값으로 되돌린다. 하나라도 틀리거나 수정할 수 없는 공간이면 전체 거부하고 `[설정] space_faces 값이 잘못됨` | 수정할 수 있는 면이 있는 공간일 때만. 모든 면의 모든 값 | 저장(공간별) | 바로(그림은 읽은 뒤) |
| `space_objects_set` | 객체 `{"<uid>":{"preset":"…", …모든 값}}`: 지금 공간의 배치 전체를 이 내용으로 바꾼다(§2.8). 없는 uid의 배치는 지우고 `{}`이면 모두 지운다. 하나라도 틀리거나 개수 상한 초과·공간 없음이면 전체 거부하고 `[설정] space_objects_set 값이 잘못됨` | 없음(쓰기 전용) | 배치는 `space_objects`로 저장 | 바로(그림은 읽은 뒤) |
| `space_object_add` | 오브젝트 프리셋 id 문자열. 지금 공간에 그 오브젝트를 새로 배치한다(§2.8). 없는 id·공간 없음·개수 상한이면 `[설정] space_object_add 값이 잘못됨` | 없음(쓰기 전용) | 배치는 `space_objects`로 저장 | 바로 |
| `space_objects` | 객체 `{"<uid>":{…}}`: 지금 공간의 배치 오브젝트 설정(§2.8). 보낸 배치의 보낸 값만 바뀐다. 값이 `null`이면 그 배치를 지운다. 하나라도 틀리면 전체 거부하고 `[설정] space_objects 값이 잘못됨` | 투명 공간이 아니면 모든 배치의 모든 값과 `preset`(배치가 없으면 `{}`) | 저장(공간별) | 바로(그림은 읽은 뒤) |
| `front_objects_set` | 객체 `{"<uid>":{"preset":"…", …모든 값}}`: 화면 전면부 오브젝트 전체를 이 내용으로 바꾼다(§2.11). 없는 uid는 지우고 `{}`이면 모두 지운다. 하나라도 틀리거나 개수 상한 초과면 전체 거부하고 `[설정] front_objects_set 값이 잘못됨` | 없음(쓰기 전용) | 배치는 `front_objects`로 저장 | 바로(그림은 읽은 뒤) |
| `front_object_add` | 오브젝트 프리셋 id 문자열. 화면 전면부에 새로 놓는다(§2.11). 없는 id·개수 상한이면 `[설정] front_object_add 값이 잘못됨` | 없음(쓰기 전용) | 배치는 `front_objects`로 저장 | 바로 |
| `front_objects` | 객체 `{"<uid>":{…}}`: 전면부 오브젝트 설정(§2.11). 보낸 것의 보낸 값만 바뀐다. 값이 `null`이면 지운다. 하나라도 틀리면 전체 거부하고 `[설정] front_objects 값이 잘못됨` | 모든 전면부 오브젝트의 모든 값과 `preset`(없으면 `{}`, 투명 공간에서도 있음) | 저장(공간과 무관) | 바로(그림은 읽은 뒤) |
| `transition` | 객체 `{"space":"<id>","character":"<id>","object":"<id>","weapon":"<id>"}`: 바뀔 때 보이는 전환 연출(§2.12). 보낸 종류만 바뀐다. 하나라도 틀리면 전체 거부하고 `[설정] transition 값이 잘못됨` | 네 종류의 값 모두 | 저장(공통) | 다음 전환부터 |
| `space_face_fit` | 면 id 문자열. 그 면의 그림이 화면에 보이는 범위를 빈틈없이 덮게 크기·위치를 바꾼다(§2.7) | 없음(쓰기 전용) | 바뀐 값은 `space_faces`로 저장 | 바로 |
| `space_interact` | 객체 `{"uid":"…","action":"…"}` 또는 `null`. 지금 공간의 오브젝트와 상호작용을 실행하고, `null`이면 해제한다(§2.9). 실행할 수 없으면 무시하고 `[설정] space_interact 값이 잘못됨` | 없음(쓰기 전용) | 저장 안 함 | 바로 |
| `body_stats` | `true`/`false`. Body 수신 통계 로그(§3.1) | 있음 | 저장 안 함. 켤 때 `false` | 바로 |
| `frame_stats` | `true`/`false`. 프레임 통계 로그(§3.2) | 있음 | 저장 안 함. 켤 때 `false` | 바로 |
| `face_record` | `true`/`false`. Face 값을 파일로 기록(§3.3) | 있음(실제로 기록 중인지) | 저장 안 함. 켤 때 `false` | 바로 |
| `character_photo` | `"current"`(지금 의상 한 장) 또는 `"all"`(지금 캐릭터의 모든 의상, 한 장씩). 지금 자세·표정으로 배경이 투명한 PNG를 찍어 Vishamos PC에 저장한다(§3.4). 다른 값이거나 캐릭터가 없으면 `[설정] character_photo 값이 잘못됨` | 없음(쓰기 전용) | 저장 안 함 | 바로(저장은 몇 초 뒤. §3.4 로그로 알림) |
| `version` | 문자열. 실행 중인 Vishamos 빌드. `<버전>+<커밋 7자>[-dirty] (<빌드 시각 yyyy-MM-dd HH:mm>)`, 예: `0.1+6ebb002 (2026-12-24 14:59)`. `-dirty`는 커밋하지 않은 변경이 있는 빌드, 커밋 자리가 `unknown`이면 git 정보를 읽지 못한 빌드다. Unity 에디터 실행은 `0.1 (editor)`. 표시용이므로 나눠 읽지 않고 그대로 쓰는 것을 권장한다 | 있음 | 읽기 전용. `config.set`으로 보내면 무시(log 없음) | - |

- 값이 형식·범위를 벗어난 키는 적용하지 않고 log warn `[설정] <키> 값이 잘못됨`을 보낸다. 같은 메시지의 나머지 키는 적용한다.
- 이 문서에서 "게임 캐릭터"는 움직임이 `animator`인 캐릭터, "대화 캐릭터"는 `tracking`인 캐릭터다. `action_keys`·`move_keys`·`states`는 `animator`일 때만 `config.get` 답에 있다.
- 캐릭터가 없으면(교체·로딩 중) `motion`·`recenter`·`outfit`·`action_keys`·`set_keys`·`move_keys`·`weapon_func_keys`·`states`·`weapon`·`sub_weapon`·`colors`·`toon_colors`·`eye`는 적용하지 않고 log warn `[설정] 캐릭터가 없어 <키>를 처리하지 못함`을 보낸다. 대화 캐릭터에 `action_keys`·`move_keys`·`states`를 보내면 `[설정] 게임 캐릭터가 없어 <키>를 처리하지 못함`.
- `action_keys`·`set_keys` 항목의 입력 부분(`"input":"key"|"mouse","code":정수`)은 화면 감지로 바꿀 수 있다: `{"input":"detect","group":"묶음 이름","value":"보낼 값"|null}`, 선택 `"from":"보낼 값"|null`(§2.2).
- preset을 고를 때는 `character`·`motion`·`game`과 `action_keys`·`set_keys`·`move_keys`·`weapon_func_keys`·`states`(`tracking`이면 `set_keys`·`weapon_func_keys`만)를 같은 `config.set`에 함께 보낸다. `outfit`·`weapon`·`sub_weapon`·`colors`·`toon_colors`·`eye`도 함께 보낼 수 있다. Vishamos는 `transition` → `character` → `motion` → `game`·`outfit` → 목록 → `states` → `weapon` → `sub_weapon` → `colors`·`toon_colors`·`eye` → `space` → `space_faces` → `space_objects_set` → `space_object_add` → `space_objects` → `space_pose` → `camera_frame` → `camera_adjust` → `space_face_fit` → `space_interact` → `front_objects_set` → `front_object_add` → `front_objects` → `character_photo` 순서로 처리한다(메시지 안의 키 순서와 관계없이). 캐릭터와 공간을 함께 바꿀 때도 같은 `config.set`에 보내면 된다. 이미 저장된 목록을 쓰려면 목록 없이 `character`·`game`만 보내도 된다. 목록의 레이어·상태 이름은 그 캐릭터의 구성별 Animator에 맞춰져 있어야 한다. `states`를 쓰지 않는 preset은 `"states":[]`를 보낸다(같은 `game`에 저장된 상태가 남지 않게).
- `colors`·`toon_colors`·`eye`는 색 선택기를 끄는 동안 초당 10회 정도로 줄여 보낸다(권장). 받을 때마다 `config.get` 답이 온다.
- `root_locked`는 Vishamos 창의 F10으로도 바뀐다. 컨트롤러 화면은 `config.get`으로 다시 읽어 맞춘다.

### 2.1 보정 (`recenter`)
| 값 | 동작 | Vishamos 로컬 키 | 실행하지 못하는 때 |
|---|---|---|---|
| `"body"` | 지금 어깨선을 몸 정면으로 저장(카메라가 정면에서 벗어난 만큼 뺌) | F7 | 두 어깨가 안 보일 때 |
| `"head"` | 지금 머리 자세를 정면으로, 머리·몸 위치를 목 밀기 기준으로 저장 | F8 | 얼굴을 추적 중이 아닐 때. 몸이 안 보이면 정면만 저장하고 warn |
| `"root"` | 지금 자리를 루트 원점으로 다시 잡음(다음 유효한 Body 값에서 적용) | F9 | 없음 |

- 실행하지 못하면 log warn을 보낸다(§3). 성공은 따로 알리지 않는다.
- 키 배치(어떤 단축키에 어떤 기능)는 컨트롤러 전역 단축키가 맡는다. Vishamos의 F7∼F10은 Vishamos 창에 포커스가 있을 때만 받는 예비 키다.

### 2.2 화면 감지 입력 (`detect.state`, `"input":"detect"`)
- `detect.state`의 `data` 형식과 보내는 때는 VishasController 명세 08 §4.11, §5.5∼5.7, §6이 기준이다. Vishamos는 묶음마다 마지막 값을 보관만 하고, 답장·log는 보내지 않는다. 형식이 틀린 메시지는 버린다.
- 묶음 값이 바뀌면 `"input":"detect"` 항목을 키처럼 본다.
  - 값이 항목의 `value`로 바뀐 순간 = 누름. `from`이 있으면 직전 값이 `from`일 때만.
  - 값이 `value`에서 다른 값(`null` 포함)으로 바뀐 순간 = 뗌.
  - 그다음은 키와 같다: `once`는 누름에 한 번, `hold`는 누름부터 뗌까지, `set_keys`는 누름에 구성 교체.
  - 같은 값이 다시 오면 아무것도 하지 않는다. 대응 항목이 없는 묶음·값은 무시한다.
- 감지 없음(`null`)일 때의 동작은 `"value":null` 항목으로 preset이 정한다(예: `Equip` `null` → `"weapon":null`). 없으면 구성은 그대로다.
- 감지 멈춤도 `null`이므로, `null`로 바뀔 때 재생하는 `once`는 게임 장면을 나갈 때도 한 번 재생될 수 있다. `from`으로 좁힌다(예: 스킬 활성 표시가 사라지면 사용 동작: `"value":null,"from":"Ready","type":"once"`).
- 모든 묶음은 `null`에서 시작한다. Vishamos의 Synapse 연결이 끊기거나 캐릭터를 바꾸면 `null`로 돌아간다. 컨트롤러가 다시 접속하면 현재 값을 다시 보내면 된다.
- 같은 기능에 키와 감지를 함께 걸어도 된다. 나중에 들어온 쪽을 따른다.

### 2.3 캐릭터 목록 (`characters.get`)
컨트롤러가 `character`·`outfit`·`weapon`·`sub_weapon`·`eye`·`colors`·`action_keys`·`set_keys`에 넣을 값을 고르기 위한 읽기 전용 목록이다. 저장하지 않고 바꿀 수 없다. 실행 중에는 바뀌지 않으므로 연결마다 한 번 받으면 된다.
```json
{"characters":[
  {"id":"slim","motions":["tracking"],"outfits":["default"],"eyes":[],"colors":{"default":[]},
   "sets":[
     {"set":0,"weapon":null,"slot":"main","allow_sub":true,"name":"맨손"},
     {"set":1,"weapon":"나무창","slot":"main","allow_sub":false,"name":"나무창"}]},
  {"id":"fighter","motions":["tracking","animator"],"outfits":["default","coat"],"eyes":["normal","red"],
   "colors":{"default":["피부","상의"],"coat":["피부","코트","단추"]},
   "sets":[
     {"set":0,"weapon":null,"slot":"main","allow_sub":true,"name":"맨손"},
     {"set":1,"weapon":"나무창","slot":"main","allow_sub":false,"name":"나무창"},
     {"set":2,"weapon":null,"slot":"main","allow_sub":false,"name":""},
     {"set":3,"weapon":"방패","slot":"sub","allow_sub":true,"name":"방패"}]}]}
```
- `characters`: Vishamos 캐릭터 목록 순서. `id`는 `character` 값, `motions`는 그 캐릭터에서 `motion`에 넣을 수 있는 값(하나 이상).
- `outfits`: `outfit`에 넣을 수 있는 id(하나 이상).
- `eyes`: `eye`에 넣을 수 있는 눈 텍스처 id. 캐릭터(체형)마다 하나이고 모든 의상이 같이 쓴다(없으면 빈 배열).
- `colors`: 의상 id마다 `colors` 키에 넣을 수 있는 색 항목 이름(보여 줄 순서). `outfits`의 모든 id가 있고, 색을 바꿀 수 없는 의상은 빈 배열이다. 컨트롤러는 지금 의상의 이름만 색 선택 칸으로 보여 준다.
- `sets`: 그 캐릭터가 고를 수 있는 무기(움직임과 관계없이 같음). `weapon`은 `weapon` 키와 `set_keys`의 `weapon`에 넣을 값(`null`은 맨손), `set`은 `set_keys`의 `set` 값, `name`은 표시 이름. 동작 이름은 아래 `actions.get`으로 따로 받는다.
- 동작 목록: `actions.get`에 `{"character":"fighter","set":1}`을 보내면 `{"character":"fighter","set":1,"actions":[{"layer":"Action","state":"Thrust"}]}`로 답한다. `character`와 `set`은 보낸 값 그대로다. 실행 중에는 바뀌지 않으므로 무기를 고를 때 요청하고 연결 동안 보관해 두면 된다. 지금 캐릭터가 아니어도 답한다.
- `actions`: 그 무기를 들었을 때 `action_keys`의 `layer`·`state`로 쓸 수 있는 이름. 단 `layer`가 `UpperPose`인 것은 자세라 `action_keys`에 쓰지 않고 `set_keys`의 `pose`에 쓴다. `actions`는 `motion`이 `animator`일 때만 쓰고, `animator`를 지원하지 않는 캐릭터는 항상 빈 배열이다. 없는 캐릭터나 번호도 빈 배열로 답하고 log warn `[캐릭터] actions.get의 캐릭터나 구성 번호가 없음`을 보낸다. `character`가 문자열이 아니거나 `set`이 정수가 아니면 답하지 않는다.
- `slot`: `main` 주무기로만, `sub` 보조무기로만, `both` 둘 다(같은 무기를 양손에 들어도 됨). `allow_sub`: 이 무기를 주무기로 들 때 보조무기를 함께 들 수 있는지. `false`면 보조무기를 고르지 못하게 한다. `slot`이 `sub`이면 `allow_sub`는 뜻이 없고 `actions`는 빈 배열이며 `set_keys`의 `set`·`weapon`에 쓸 수 없다.
- `name`이 `""`인 항목은 쓸 수 없는 무기다(번호만 유지, `actions`는 빈 배열). 고를 목록에서 뺀다. 맨손은 `set` 0 하나뿐이므로 `weapon`이 `null`이어도 `name`이 `""`이면 맨손이 아니다.
- 같은 캐릭터에 같은 `weapon`이 둘이면 이름으로는 첫 항목이 골라진다.

### 2.4 공간 목록 (`spaces.get`)
컨트롤러가 `space`에 넣을 값을 고르기 위한 읽기 전용 목록이다. 처리 조건은 `characters.get`(§2.3)과 같다.
```json
{"spaces":[{"id":"none","faces":[],"interactables":[]},{"id":"room","faces":["back","floor","ceiling","left","right"],"interactables":[{"uid":"@chair1","interactions":[{"id":"sit","type":"trigger"}]}]}]}
```
- `spaces`: Vishamos 공간 목록 순서. `id`는 `space` 값이다. 투명 공간(아무것도 그리지 않음)도 항목 하나이며 id는 Vishamos 인스펙터에서 정한다.
- `faces`: 컨트롤러에서 수정할 수 있는 면 id(§2.7). 빈 배열이면 수정할 수 없는 공간이며 그대로 쓴다. `space_pose`는 모든 공간에서 된다.
- `interactables`: 그 공간에 고정된 상호작용 오브젝트(§2.9). `uid`는 `@`로 시작한다. 없으면 빈 배열.

### 2.6 감지 키 (`obs.input.key`)
컨트롤러가 화면 감지 결과를 F13∼F24 키 입력으로 보낸다. 게임컴 키보드 입력(`from` 121)과 똑같이 다룬다.
```json
{"to":11,"from":41,"type":"obs.input.key","data":{"state":"down","keycode":0,"rawcode":124}}
```
- `rawcode` 124∼135만 받는다. 그 밖의 값과 형식이 틀린 메시지는 버린다(log 없음). `keycode`는 보지 않는다.
- `action_keys`·`set_keys`의 `"input":"key"`, `code` 124∼135 항목이 이 키로 동작한다(`once`·`hold`·무기 교체 모두 일반 키와 같음).
- 이미 눌린 키의 `down`은 무시한다. 다시 누름으로 보려면 `up`을 먼저 보낸다(바로 이어 보내도 된다).
- 캐릭터를 바꿔도 눌린 상태는 남지만 새 캐릭터에 누름으로 전해지지 않는다. `character`·`motion`을 보낸 뒤 `up` → `down`으로 다시 보낸다.
- Vishamos의 Synapse 연결이 끊기면 모두 뗌이 된다. 컨트롤러가 `up` 없이 꺼지면 다음 `up`까지 눌린 채로 남는다.
- `detect.state`와 `"input":"detect"`(§2.2)는 그대로 동작한다.

### 2.7 배경 면 (`space_faces`, `space_face_fit`, `space_images.get`)
지금 공간의 면마다 켜고 끄기, 그림, 위치, 크기, 반복을 바꾼다. 면 id는 `back`·`floor`·`ceiling`·`left`·`right`이고 `left`·`right`는 화면에서 본 방향이다.
```json
{"space_faces":{"back":{"on":true,"image":"throne.png","x":0,"y":0,"z":0,"size":10,"repeat_x":1,"repeat_y":1},"floor":{"on":false}}}
```
| 값 | 범위 | 기본 | 뜻 |
|---|---|---|---|
| `on` | `true`/`false` | Vishamos 프리팹 | 끄면 그 자리는 투명 |
| `image` | 목록에 있는 파일 이름 또는 `null` | `null` | `null`이면 공간의 원래 면. 이때 위치·크기·반복은 쓰지 않는다 |
| `x`·`y`·`z` | −100∼100 | 0 | 원래 면 위치에서 옮긴 거리(미터) |
| `size` | 0.1∼200 | 10 | 그림 한 장의 가로(미터). 세로는 그림 비율을 따른다 |
| `repeat_x`·`repeat_y` | 정수 1∼100 | 1 | 가로·세로 장수. 장수만큼 면이 넓어진다 |

- 면 초기화: `{"space_faces":{"back":null}}`처럼 면 값을 `null`로 보내면 그 면의 저장값을 지우고 모든 값을 위 표의 기본값으로 되돌린다(`on`은 프리팹 값). 다른 면의 값과 섞어 보낼 수 있고, `space`와 같은 `config.set`에 보내면 바뀐 공간에 적용한다. 결과는 `config.get` 답으로 온다.
- 그림 크기 한도: 파일 50MB, 한 변 8192px, 총 픽셀 16,777,216(4096×4096). 넘으면 읽기 실패로 처리한다.
- 그림 목록: `space_images.get`에 `{"images":["throne.png","wall.jpg"]}`(이름순)로 답한다. 요청마다 폴더를 다시 읽는다. 읽지 못하면 빈 배열과 log warn `[공간] 그림 폴더를 읽지 못함 (<예외 종류>)`.
- 그림을 읽지 못하면 `image`를 이전 값으로 되돌리고 log warn `[공간] <면 id> 그림을 읽지 못함: <파일 이름> (<이유>)`와 `config.get` 답을 다시 보낸다.
- `space_face_fit`은 그림이 없거나 읽는 중이거나, 화면에 보이지 않는 면이면 바꾸지 않고 `[설정] space_face_fit 값이 잘못됨`. 바뀐 값은 `config.get` 답으로 온다.
- 슬라이더는 초당 10회 정도로 줄여 보낸다(권장). 받을 때마다 `config.get` 답이 온다.

### 2.8 배치 오브젝트 (`space_objects.get`, `space_object_add`, `space_objects`, `space_objects_set`)
공간에 그림 오브젝트를 놓는다. 오브젝트 프리셋 목록은 모든 공간이 함께 쓰고, 배치는 공간별로 저장한다. 같은 프리셋을 여러 개 놓을 수 있다.
- 목록: `space_objects.get`에 `{"objects":[{"id":"picture","image":true,"interactions":[]},{"id":"chair","image":false,"interactions":[{"id":"sit","type":"trigger"}]}]}`(Vishamos 목록 순서)로 답한다. `image` = 그림을 고를 수 있는 오브젝트인지. `interactions` = 할 수 있는 상호작용(§2.9, 없으면 빈 배열). 처리 조건은 `characters.get`(§2.3)과 같다.
- 추가: `{"space_object_add":"picture"}`. Vishamos가 배치 id(`uid`, 공간 안에서 겹치지 않는 문자열)를 만들어 공간 루트 위치에 놓고, 결과는 `config.get` 답의 `space_objects`로 온다. 개수 상한(기본 32)이나 투명 공간이면 거부한다.
```json
{"space_objects":{"o1":{"on":true,"image":"throne.png","x":0,"y":1,"z":2,"rx":0,"ry":90,"rz":0,"size":1},"o2":null}}
```
| 값 | 범위 | 기본 | 뜻 |
|---|---|---|---|
| `on` | `true`/`false` | `true` | 끄면 그 배치가 보이지 않는다 |
| `image` | 목록(§2.7 `space_images.get`)에 있는 파일 이름 또는 `null` | `null` | `image`가 `false`인 오브젝트에는 보낼 수 없다. `null`이면 그림을 보이지 않는다 |
| `x`·`y`·`z` | −100∼100 | 0 | 공간 루트 기준 위치(미터) |
| `rx`·`ry`·`rz` | 수 | 0 | 공간 루트 기준 오일러 각(도). −180∼180으로 감아 저장한다 |
| `size` | 0.1∼200 | 1 | 비율 고정 배율. 그림 오브젝트는 그림 가로(미터) |

- 일괄 교체: `{"space_objects_set":{"a1":{"preset":"picture","on":true,"image":null,"x":0,"y":0,"z":0,"rx":0,"ry":0,"rz":0,"size":1}}}`. 지금 공간의 배치 전체를 이 내용으로 바꾼다(공간 프리셋마다 컨트롤러가 저장한 배치를 방송 중 한 번에 적용). 항목마다 `preset`과 위 모든 값이 있어야 하고, `uid`는 컨트롤러가 정한다(영문·숫자·`_`·`-`, 1∼32자). 없는 `uid`의 배치는 지우고 `{}`이면 모두 지운다. 형식이 틀린 `uid`·없는 `preset`·값 오류·개수 상한 초과·투명 공간 중 하나라도 있으면 전체를 거부한다(일부 적용 없음). 결과는 `config.get` 답의 `space_objects`로 온다. `uid`와 `preset`이 같은 배치는 다시 만들지 않고 값만 바꾸며(깜빡임 없음), 새 배치는 그림을 읽을 때까지 보이지 않는다. 이후 `space_objects` 부분 수정은 같은 `uid`를 쓴다. `space`와 함께 보내면 새 공간에 적용한다.
- `space_object_add`가 만드는 `uid`는 그 공간에 이미 있는 `uid`(일괄 교체로 정한 것 포함)를 건너뛴다.
- `config.get` 답의 `space_objects`는 지금 공간의 모든 배치를 위 값과 `preset`(프리셋 id)과 함께 담는다. 배치가 없으면 `{}`, 공간이 없으면(투명 공간) 키가 없다.
- 없는 `uid`·범위 밖 값·폴더 구분 문자나 다른 확장자가 든 그림 이름이 하나라도 있으면 전체를 거부한다.
- 그림 크기 한도, 읽기 실패 처리(`image`를 이전 값으로 되돌리고 `config.get` 답을 다시 보냄)는 §2.7과 같다. 로그의 면 id 자리에 `uid`가 들어간다.
- 슬라이더는 초당 10회 정도로 줄여 보낸다(권장).

### 2.9 오브젝트 상호작용 (`space_interact`)
- 대상은 두 가지이고 실행 방법은 같다.
  - 배치 오브젝트: `space_objects`의 `uid`. 할 수 있는 상호작용은 `space_objects.get`의 그 프리셋 `interactions`(§2.8).
  - 공간에 고정된 오브젝트: `spaces.get`의 `interactables`에 있는 `uid`(`@`로 시작, §2.4). 배치 목록에는 나오지 않고 옮기거나 지울 수 없다.
- 실행: `{"space_interact":{"uid":"o3","action":"sit"}}` 또는 `{"space_interact":{"uid":"@chair1","action":"sit"}}`. `action`은 `interactions`의 `id`. 지금 `type`은 `trigger`(한 번 보내 실행)뿐이다.
- 해제: `{"space_interact":null}`. 언제든 보낼 수 있고, 활성인 것이 없으면 아무 일도 없다.
- `sit`: 캐릭터가 의자로 바로 옮겨 앉고, 상체·얼굴 트래킹은 계속된다. 해제하면 원래 자리에 선다. 앉은 채 다른 의자를 실행하면 바로 옮겨 앉는다. 지금은 `tracking` 캐릭터만 된다.
- 의자를 옮기면 캐릭터가 따라간다. 의자를 끄거나 지우거나, 공간·캐릭터가 바뀌면 저절로 해제된다. 앉은 동안 보낸 `space_pose`는 저장되고 해제할 때 적용된다.
- 같은 `config.set`의 다른 공간 키를 모두 처리한 뒤 마지막에 처리한다.
- 없는 `uid`·`action`, 꺼진 오브젝트, 캐릭터 없음, 투명 공간이면 무시하고 `[설정] space_interact 값이 잘못됨`.

### 2.10 상태 (`states`)
preset이 정한 상태(예: 평소, 감자 깎기) 목록이다. Vishamos가 게임컴 입력으로 지금 상태를 바꾸고 그 상태의 설정을 쓴다. `id`의 뜻은 보지 않으며, 지금 상태는 컨트롤러에 알리지 않는다.
```json
{"states":[
  {"id":"default","enter":[{"input":"key","code":125}],"weapon":null,
   "action_keys":[{"input":"mouse","code":2,"layer":"Upper","state":"Throw","type":"once"}]},
  {"id":"peel","enter":[{"input":"key","code":124}],"weapon":"Potato","sub_weapon":"PotatoBlade","pose":"HandHold",
   "look_lock":true,"move_lock":true,
   "action_keys":[{"input":"mouse","code":1,"layer":"Upper","state":"HandWork","type":"hold"}]}]}
```
| 필드 | 형식 | 없으면 | 뜻 |
|---|---|---|---|
| `id` | 문자열 1∼64자, 목록 안에서 겹치지 않음 | 오류 | 상태 이름 |
| `enter` | 배열 1∼8개. 항목 `{"input":"key"\|"mouse","code":정수}`(범위는 `action_keys`와 같음). `detect`는 받지 않는다(감지 키 §2.6은 `key`로 된다) | 오류 | 누르면 이 상태로 바뀐다 |
| `weapon`·`sub_weapon`·`pose` | `set_keys`와 같음. `sub_weapon`은 `weapon`과만 | `weapon`: 든 무기를 유지하고 `pose`가 있으면 자세만 바꿈. `pose`: `weapon`이 있으면 그 무기의 기본 자세, 둘 다 없으면 자세 유지 | 상태에 들어갈 때 적용 |
| `look_lock` | `true`/`false` | `false` | 마우스로 몸이 돌지 않는다. 이미 돌아간 몸은 정면으로 돌아온다. 얼굴 트래킹은 그대로 |
| `move_lock` | `true`/`false` | `false` | 이동 키로 걷지 않는다. 상체 동작은 재생된다 |
| `action_keys`·`weapon_func_keys` | 같은 이름의 최상위 키와 같음. 각각 64개까지 | 빈 목록 | 이 상태에서만 쓰는 키 |

- 상태는 32개까지. 모르는 필드는 무시한다. `config.get` 답에는 `look_lock`·`move_lock`·`action_keys`·`weapon_func_keys`가 항상 있고(빠진 것은 기본값), `weapon`·`sub_weapon`·`pose`는 보낸 것만 있다.
- 시작 상태는 첫 항목이다. `character`·`motion`·`game`을 바꾸면 시작 상태로 들어간다. `outfit`만 바꾸면 지금 상태를 유지한다.
- 진입: 한 번 들어가면 다른 상태에 들어갈 때까지 유지한다. 지금 상태의 진입 입력은 아무것도 하지 않는다. 여러 상태가 함께 눌리면 목록에서 뒤쪽 상태로 간다(두 상태에 같은 키를 두면 번갈아 바뀐다). 상태를 바꾼 그 누름은 동작·무기 교체·무기 기능에 쓰지 않는다.
- 최상위 `action_keys`·`set_keys`·`weapon_func_keys`는 모든 상태에서 쓰는 공통 목록이다. 지금 상태의 항목과 같은 입력을 쓰는 공통 항목은 어느 목록이든 그 상태에서 쓰지 않는다. `move_keys`는 겹쳐도 쓴다.
- 상태가 바뀌면 새 상태에 똑같은 항목이 없는 진행 중 동작은 멈추고, 누르고 있던 무기 기능은 뗀 것으로 처리한다. 누르고 있던 입력은 다시 눌러야 새 상태의 동작이 나온다.
- 상태 안에서 `set_keys` 입력이나 컨트롤러 `weapon`·`sub_weapon`은 무기·자세만 바꾼다. 상태와 그 키·잠금은 그대로다.
- 목록만 다시 보내면 같은 `id`의 지금 상태를 유지하고, 무기·자세는 그 상태의 설정이 달라졌을 때만 다시 적용한다. 새 목록에 그 `id`가 없거나 시작 상태에 들어간 뒤 진입 입력으로 바뀐 적이 없으면 새 목록의 첫 상태로 간다. 빈 배열을 보내면 무기·자세는 두고 잠금만 풀린다.
- 같은 `config.set`의 `weapon`은 `states` 뒤에 처리되어 시작 상태의 무기를 덮는다. 상태가 무기를 정하는 preset은 `weapon`을 함께 보내지 않는다.
- 쓸 수 없는 무기는 형식 오류가 아니다. 목록을 받을 때 log warn(§3)을 보내고, 그 상태에 들어가면 무기·자세는 그대로 두고 나머지만 적용한다. 보조무기만 쓸 수 없으면 주무기만 든다.

### 2.11 전면부 오브젝트 (`front_object_add`, `front_objects`, `front_objects_set`)

- 화면 앞쪽에 놓는 오브젝트다. 공간과 별개라 공간을 바꿔도 남고 투명 공간에서도 보이며, 항상 캐릭터와 공간보다 앞이다. 상호작용(§2.9)은 없다.
- 놓을 수 있는 프리셋은 `space_objects.get`의 `objects`와 같다(§2.8).
- 추가: `{"front_object_add":"picture"}`. Vishamos가 `uid`를 만들어 화면 가운데에 기본값으로 놓고, 결과는 `config.get` 답의 `front_objects`로 온다. 개수 상한(기본 16)이면 거부한다.
- 수정·삭제: `{"front_objects":{"f1":{"on":true,"image":"logo.png","x":0.6,"y":0.35,"rz":0,"size":0.3,"order":1},"f2":null}}`.
- 일괄 교체: `{"front_objects_set":{"a1":{"preset":"picture","on":true,"image":null,"x":0,"y":0,"rz":0,"size":0.3,"order":0}}}`. 항목마다 `preset`과 모든 값이 있어야 하고 `uid`는 컨트롤러가 정한다(영문·숫자·`_`·`-`, 1∼32자). `uid`와 `preset`이 같으면 다시 만들지 않고 값만 바꾼다.

| 값 | 뜻 | 범위 | 기본 |
|---|---|---|---|
| `on` | 보임 | bool | `true` |
| `image` | 그림 파일 이름(§2.8과 같음). 그림을 받는 오브젝트만 | 문자열 또는 `null` | `null` |
| `x`·`y` | 화면 가운데에서 떨어진 거리(화면 높이 = 1, 오른쪽·위가 +) | −2∼2 | 0 |
| `rz` | 화면 안 회전(도, 반시계가 +) | −180∼180으로 감아 씀 | 0 |
| `size` | 오브젝트의 1미터를 화면 높이의 몇 배로 볼지(그림 오브젝트는 그림 가로) | 0.01∼5 | 0.3 |
| `order` | 겹칠 때 순서(클수록 앞) | 정수 0∼99 | 0 |

### 2.12 전환 연출 (`transition`)

- 공간·캐릭터·오브젝트·무기가 바뀔 때 화면에 보이는 연출을 종류마다 고른다. 전역 설정이라 한 번 보내면 유지되고, preset에 넣어 함께 보내면 그 메시지의 전환부터 쓴다.
- 연출은 화면에만 영향을 준다. 바뀐 값은 지금처럼 바로 적용되고 `config.get` 답도 기다리지 않고 온다.
- 연출을 끄려면 `"none"`을 보낸다. 모두 끄기: `{"transition":{"space":"none","character":"none","object":"none","weapon":"none"}}`.

| 종류 | 쓰는 때 | 고를 수 있는 id | 기본 |
|---|---|---|---|
| `space` | `space`가 바뀔 때. 캐릭터는 그대로 보이고 공간만 이어진다 | `none`·`fade`·`dissolve`·`iris` | `fade` |
| `character` | `character`·`motion`·`outfit`이 바뀔 때, 앉기·일어나기(§2.9), 공간이 바뀌며 캐릭터 자리가 달라질 때 | `none`·`fade`·`dissolve`·`scan` | `scan` |
| `object` | 배치·전면부 오브젝트(§2.8·§2.11)를 놓기, 지우기, 켜고 끄기, 그림 바꾸기. 위치·크기·회전·순서만 바뀌면 쓰지 않는다 | `none`·`fade`·`dissolve`·`pop` | `pop` |
| `weapon` | 손의 무기가 바뀔 때. 게임 캐릭터의 자세가 함께 바뀌면 몸 전체 | `none`·`fade`·`dissolve`·`flash` | `flash` |

- `fade` 서서히, `dissolve` 얼룩무늬로 타들어 가듯, `iris` 원이 퍼지며, `scan` 빛나는 띠가 발에서 머리로, `pop` 튀어나오듯, `flash` 빛 덩어리로 변했다가.
- 채팅창 오브젝트는 어떤 연출도 쓰지 않고 바로 나타나고 바로 사라진다.
- 켠 뒤 1초 안에 바뀐 것은 연출하지 않는다.

### 2.13 방송 카메라 (`camera_frame`, `camera_adjust`)
기준은 [`docs/tech_spec/17_camera.md`](../tech_spec/17_camera.md)다.
- 구도는 `full`(씬에 놓인 카메라 그대로)·`bust`·`face` 셋이다. `bust`·`face`는 캐릭터 자리와 머리 높이에 맞추고, 캐릭터·공간·`space_pose`가 바뀌면 바로 다시 맞춘다. 트래킹·동작으로 움직이는 캐릭터는 따라가지 않는다.
- 조정값은 지금 구도의 기준에 더한다. `x`·`y`·`z`는 미터(카메라 기준 오른쪽·위·앞이 +, −100∼100), `yaw`·`pitch`는 도(오른쪽·위가 +, `yaw`는 −180∼180으로 감아 씀, `pitch` −89∼89), `zoom`은 배율(클수록 크게 보임, 0.1∼10). 기본값은 `zoom`만 1이고 나머지는 0이다.
- `camera_frame`과 `camera_adjust`를 함께 보내면 조정은 새 구도에 적용한다.
- 카메라가 움직이는 동안에는 전환 연출(§2.12) 없이 바로 바뀐다.
- `space_face_fit`은 지금 구도와 관계없이 `full` 구도에서 보이는 범위로 계산한다.
- Vishamos의 카메라에 이 기능이 붙어 있지 않으면 두 키를 처리하지 않고(`[설정] <키> 값이 잘못됨`) `config.get` 답에서도 뺀다.

## 3. 로그
| `level` | 보내는 것 |
|---|---|
| `error` | 설정 저장 실패 |
| `warn` | 서버 에러(등록 뒤 404 제외), 잘못된 설정 값, 캐릭터가 없음, 보정 실패, `set_keys`의 번호·무기 이름이 캐릭터에 없거나 쓸 수 없는 무기(항목마다 한 줄), `actions.get`의 캐릭터·번호가 없음, 64KB를 넘어 보내지 않은 메시지, `states`의 쓸 수 없는 무기·보조무기(상태마다 한 줄), Face 기록 실패(§3.3), 촬영 실패·이미 찍는 중(§3.4) |
| `info` | 연결 상태 전환 `… → 연결성공`, Body 수신 통계(§3.1), 프레임 통계(§3.2), Face 기록 시작·중지(§3.3), 촬영 완료(§3.4) |

- 상태 이름은 Synapse §3a와 같은 5개(대기중·연결중·등록중·연결성공·연결실패)다.
- `message`는 Unity 로그와 같은 문장(한국어)이다. 캐릭터 등 그 밖의 앱 로그는 보내지 않는다.
- 서버 주소, 받은 바이너리, 예외 문장은 들어가지 않는다. 서버 에러(`error`)의 `message`는 200자로 자른다.
- 연결 중(등록된 동안) 생긴 로그만 보낸다. 끊김 이유, 재접속 중단, 설정 파일을 읽지 못함, 서버 주소 없음은 연결이 없을 때 생겨 오지 않는다(Vishamos의 Unity 로그에만 남음).
- 등록 전에 생긴 로그는 보내지 않는다(2026-12-02 변경. 전에는 최근 20건을 모아 등록 뒤 보냈다). 등록 뒤 첫 로그는 상태 전환 `… → 연결성공` 한 줄이다.
- 등록 뒤 Synapse가 보내는 에러 404(41이 접속해 있지 않음)는 로그로 보내지 않는다.


### 3.1 Body 수신 통계 (`body_stats`)
- 켜져 있으면 5초마다 `info` 한 줄: `[Body 통계] 수신 <N>개(초당 <r>), seq 건너뜀 <G>, 카메라 간격 평균 <a>ms·최대 <b>ms, 도착 간격 최대 <c>ms, 지연 흔들림 <d>ms, 지연 증가 <e>ms`. 받은 것이 없으면 `[Body 통계] 수신 0개`.
- 지연은 Vishamos 처리 시각 − Body `timestamp_ms`라 절대값은 의미 없다. 흔들림 = 5초 안의 최대−최소, 증가 = 5초 평균 − 켠 뒤 최솟값(밀림이 쌓이면 커짐).
- 진단용이다. 평소에는 끈다.

### 3.2 프레임 통계 (`frame_stats`)
- 켜져 있으면 5초마다 `info` 한 줄: `[프레임 통계] 평균 <f>FPS, 가장 느린 프레임 <m>ms`. 평균은 소수 첫째 자리, ms는 정수.
- 켜거나 끌 때 5초 구간을 처음부터 다시 잰다.
- 진단용이다. 평소에는 끈다.
### 3.3 Face 기록 (`face_record`)
- `true`면 Face 값을 Vishamos PC의 파일(실행 파일 옆 `Logs/`)에 쓰기 시작하고, `false`면 끝내고 요약 파일을 만든다.
- 시작: `info` `[Face 기록] 시작: <파일 이름>`. 중지: `info` `[Face 기록] 중지: 추적 프레임 <N>개, 요약 <파일 이름>`. 경로는 보내지 않는다.
- 실패: `warn` `[Face 기록] 파일을 만들지 못함`, `[Face 기록] 쓰기 실패로 중지`, `[Face 기록] 요약 파일을 쓰지 못함`. 앞의 둘은 `config.get` 답의 `face_record`가 `false`로 온다.
- 이미 켜져 있을 때 `true`를 다시 보내면 기록을 이어간다. Vishamos를 끄면 기록도 끝난다.

### 3.4 캐릭터 촬영 (`character_photo`)
- 모두 저장하면 `info` `[촬영] <N>장 저장`.
- 실패한 장이 있으면 `warn` `[촬영] <N>장 중 <M>장 실패: <이유>` 한 줄. 나머지 장은 저장된다. 이유는 처음 실패한 장의 것이다.
- 찍는 중에 다시 보내면 무시하고 `warn` `[촬영] 이미 찍는 중`.
- 그림과 폴더 경로는 보내지 않는다.

---

## 4. 변경 이력 관리
- 키를 더하거나 형식·동작이 바뀌면 명세 01 §3.6과 이 문서를 함께 고치고, 위 "갱신"에 날짜와 바뀐 절을 적는다.
