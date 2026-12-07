# Vishamos 프로토콜 (Vishamos ↔ 컨트롤러)

Vishamos(버추얼 캐릭터, 시그니처 11)가 컨트롤러(VishasController, 시그니처 41)와 주고받는 설정·명령·로그다. Vishamos는 Body(31)·Face(22)에서 받기만 하고 보내는 데이터 형식은 없으므로, 이 문서는 컨트롤러 연동만 다룬다.

- 기준: 기술 명세 [`docs/tech_spec/01_synapse_link.md`](../tech_spec/01_synapse_link.md) §3.1, §3.6. 이 문서는 컨트롤러가 지킬 부분만 옮긴 것이다. 둘이 다르면 명세가 맞고, 이 문서를 고친다.
- 접속·등록·헤더 `[to, from]`·에러 규칙과 `config.get`·`config.set`·`log`의 `type`·`data` 형식은 VishaSynapse 프로토콜(`Vishamos/VishaSynapse`의 `docs/protocol/README.md`) §5b를 따른다. 이 문서는 Vishamos가 쓰는 키와 동작이다.
- 상태: 구현됨(2026-11-30), 컨트롤러 연동 실행 확인 전.
- 갱신: 2026-11-30 (처음 작성, `body_stats` 추가), 2026-12-01 (§2 `upper_mode`·`away`·`stance_keys`), 2026-12-01 (§2 `character`·`action_keys`·`set_keys` 추가, `upper_mode`·`stance_keys` 삭제), 2026-12-02 (§2 `outfit` 추가, warn에 동작 이름·구성 번호 없음, 대화 캐릭터 경고 추가), 2026-12-02 (§1 `detect.state`, §2 `move_keys`·`"input":"detect"`, §2.2 추가), 2026-12-03 (§2 `root_locked`·`character`·`outfit`·`action_keys`·`set_keys`·`move_keys`를 Vishamos가 저장), 2026-12-03 (§2 `game` 추가, 게임 입력 목록을 캐릭터·게임별로 저장, 없는 동작 이름 warn 삭제), 2026-12-03 (§1·§2.3 `characters.get` 추가), 2026-12-05 (§1·§2·§2.4 `space`·`space_pose`·`spaces.get` 추가), 2026-12-05 (§2 `away` 삭제. 자리비움은 Vishamos 자동 판정만), 2026-12-07 (§1·§2.5 `keys.get`·`keys.set` 추가), 2026-12-07 (§2 `weapon` 추가, `set_keys` 항목을 무기 이름으로도 씀, §2.3 `sets`에 `weapon` 추가·`name`이 무기 이름으로 바뀜·대화 캐릭터도 `sets`를 채움), 2026-12-07 (주무기·보조무기: §2 `sub_weapon` 추가, `set_keys` 항목에 `sub_weapon`, §2.3 `sets`에 `slot`·`allow_sub`), 2026-12-07 (§2 `motion` 추가, `set_keys`를 트래킹에서도 받음, §2.3 `mode` 대신 `motions`, §1·§2.6 컨트롤러 `obs.input.key` 추가)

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
| 41 → 11 | `spaces.get` | `""` |
| 11 → 41 | `spaces.get` | 공간 목록(§2.4). 요청을 받았을 때만 보낸다 |
| 41 → 11 | `keys.get` | `{"character":"<id>","game":"<게임 id>"\|null}` (§2.5) |
| 41 → 11 | `keys.set` | `keys.get`의 `data` + `action_keys`·`set_keys`·`move_keys` (§2.5) |
| 11 → 41 | `keys.get` | 지정한 쌍의 목록(§2.5). `keys.get`·`keys.set` 둘 다 이 `type`으로 답한다 |
| 41 → 11 | `detect.state` | `{"group": "<묶음 이름>", "value": "<보낼 값>"\|null}` (§2.2). 답장 없음 |
| 41 → 11 | `obs.input.key` | `{"state":"down"\|"up","keycode":0,"rawcode":124∼135}` (§2.6). 답장 없음 |

- Vishamos는 Synapse에 등록된 상태(연결성공)에서, `from`이 41이고 `type`이 `config.get`·`config.set`·`characters.get`·`spaces.get`·`keys.get`·`keys.set`·`detect.state`·`obs.input.key`인 JSON만 처리한다. 다른 메시지는 무시한다.
- 모르는 키는 무시한다. **서버 주소·포트와 정면 보정 값은 키에 없다**(읽기·쓰기 모두 불가). 서버 주소를 바꾸려면 Vishamos PC의 `%LOCALAPPDATA%/VishaSTD/vishamos/config.json`을 직접 고친다.

## 2. 키
| 키 | 형식·허용 범위 | `config.get` 답 | 저장 | 적용 시점 |
|---|---|---|---|---|
| `reconnect_sec` | 수, 0 초과 60 이하 | 있음 | 저장 | 다음 재접속부터 |
| `register_timeout_sec` | 수, 0 초과 60 이하 | 있음 | 저장 | 다음 등록부터 |
| `root_locked` | `true`/`false`. 루트(캐릭터 위치) 이동 고정 | 캐릭터가 있을 때만 | 저장(캐릭터와 관계없는 값 하나). 처음 켤 때 `true` | 바로 |
| `recenter` | `"body"`·`"head"`·`"root"` (§2.1) | 없음(쓰기 전용) | 보정 값은 Vishamos가 저장 | 바로 |
| `character` | 문자열. 화면에 낼 캐릭터(체형) id(Vishamos 인스펙터 목록). `motion` 없이 보내면 지금 움직임을 유지하고, 새 캐릭터가 지원하지 않으면 지원하는 쪽이 된다. 바꾸면 캐릭터 안의 실행 상태(구성 번호 등)는 새로 시작하고, `action_keys`·`set_keys`·`move_keys`는 그 캐릭터와 지금 `game`에 저장된 값(`outfit`은 아래 예외). 목록에 없는 id면 `[설정] character 값이 잘못됨` | 있음 | 저장. 켤 때 마지막 캐릭터(없으면 Vishamos 시작 캐릭터) | 바로 |
| `motion` | `"tracking"`(트래킹) 또는 `"animator"`(애니메이터: 게임컴 입력으로 이동·에임·동작). 캐릭터와 따로 고른다. 바꾸면 캐릭터를 새로 만들어 무기는 맨손이 되므로 `weapon`을 함께 보낸다. 형식이 틀리거나 그 캐릭터의 `motions`(§2.3)에 없으면 `[설정] motion 값이 잘못됨` | 캐릭터가 있을 때만 | 저장. 처음은 `tracking`(지원하지 않으면 `animator`) | 바로 |
| `game` | 문자열(1자 이상) 또는 `null`. 지금 게임 id(컨트롤러 preset이 정함). `action_keys`·`set_keys`·`move_keys`를 캐릭터·게임 쌍마다 저장하고 불러오는 데 쓴다. 바꾸면 그 쌍에 저장된 목록을 쓰고, 저장된 것이 없으면 빈 목록(키를 눌러도 동작 없음). `null`이면 캐릭터별 목록(없으면 Vishamos 기본 목록). 캐릭터를 바꿔도 유지 | 있음 | 저장. 처음은 `null` | 바로 |
| `outfit` | 문자열. 지금 캐릭터의 의상 id(캐릭터 인스펙터 목록). 목록에 없는 id면 `[설정] outfit 값이 잘못됨`. `character`를 바꿀 때 새 캐릭터에 같은 의상 id가 있으면 그 의상을 유지하고, 없으면 새 캐릭터의 시작 의상 | 캐릭터가 있을 때만 | 저장(모델별). 처음은 캐릭터 시작 의상 | 바로 |
| `action_keys` | 배열. 항목 `{"input":"key"\|"mouse","code":정수,"layer":"레이어 이름","state":"상태 이름","type":"once"\|"hold"}`: 게임컴 입력(키보드 rawcode 0∼255, 마우스 버튼 1∼5)을 누르면 캐릭터 Animator의 그 레이어·상태 동작을 재생. `once`는 끝나면, `hold`는 입력을 떼면 원래 상태로 돌아감. 게임 캐릭터에서만 동작. 형식이 틀린 항목이 하나라도 있으면 전체 거부(이름이 지금 구성의 Animator에 없는 항목은 그 구성에서만 건너뜀, log 없음. 구성마다 Animator가 달라 같은 입력에 구성별로 다른 상태를 둘 수 있음) | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 `game`이 `null`이면 Vishamos 기본 목록, 아니면 빈 목록 | 바로 |
| `set_keys` | 배열. 항목 `{"input":"key"\|"mouse","code":정수,"weapon":"주무기 id"\|null,"sub_weapon":"보조무기 id"\|null}`: 입력을 누르면 그 주무기(`null`은 맨손)와 보조무기(`null`이거나 없으면 보조무기 없음)로 바뀌고 다른 구성 키까지 유지. 항목 하나가 무기 프리셋 하나다. `"weapon"` 대신 `"set":정수`(§2.3 `sets`의 번호, 0 맨손, 보조무기 없음)도 된다. `weapon`과 `set`은 항목마다 하나만 있어야 하고, 둘 다 있거나 없거나 `set`에 `sub_weapon`이 붙으면 형식 오류. 이름으로 보내면 Vishamos에서 무기 순서를 바꿔도 같은 무기를 가리킨다. 받은 형식 그대로 저장하고 답한다. 목록에 없는 이름·번호는 형식 오류가 아니며 그 항목만 쓰지 않고 log warn(§3). 보조무기만 쓸 수 없으면 log warn 뒤 주무기만 든다. 두 움직임 모두에서 동작한다(`tracking`에서는 손의 무기만 바뀜). 항목 하나라도 범위 밖이면 전체 거부 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 `game`이 `null`이면 Vishamos 기본 목록, 아니면 빈 목록 | 바로 |
| `move_keys` | 객체 `{"forward":[정수…],"back":[…],"left":[…],"right":[…]}`: 방향마다 게임컴 키보드 rawcode(0∼255) 목록. 그중 하나라도 누르면 그 방향으로 이동. 빈 배열인 방향은 쓰지 않음(예: 좌우만 쓰는 게임). 네 방향 모두 있어야 함. 게임 캐릭터에서만 동작. 하나라도 범위 밖이면 전체 거부 | 캐릭터가 있을 때만 | 저장(캐릭터·`game`별). 처음은 `game`이 `null`이면 Vishamos 기본 목록(WASD), 아니면 빈 목록 | 바로 |
| `weapon` | 문자열 또는 `null`(맨손). 지금 캐릭터가 들 주무기 id(§2.3 `sets`에서 `slot`이 `main`·`both`인 `weapon`). 두 움직임 모두 받는다. `animator`는 주무기에 맞는 모션으로도 바뀐다. `sub_weapon` 없이 보내면 보조무기는 없음이 된다. `set_keys` 입력과 겹치면 나중에 들어온 쪽을 따른다. 형식이 틀리거나 그 캐릭터 목록에 없거나 주무기로 쓸 수 없으면 바꾸지 않고 `[설정] weapon 값이 잘못됨`(함께 온 `sub_weapon`도 적용하지 않음) | 캐릭터가 있을 때만(맨손이면 `null`) | 저장 안 함. 켤 때와 `character`·`motion`을 바꿀 때 맨손. 유지하려면 컨트롤러가 다시 보낸다 | 바로 |
| `sub_weapon` | 문자열 또는 `null`(없음). 주무기의 반대 손에 들 보조무기 id(§2.3 `sets`에서 `slot`이 `sub`·`both`인 `weapon`). `sub_weapon`만 보내면 주무기는 그대로다. 모션은 바뀌지 않는다. 주무기의 `allow_sub`가 `false`면 손에 붙지 않고 `null`로 남는다(오류 아님). 형식이 틀리거나 그 캐릭터 목록에 없거나 보조무기로 쓸 수 없으면 `[설정] sub_weapon 값이 잘못됨` | 캐릭터가 있을 때만(없으면 `null`) | 저장 안 함. `weapon`과 같음 | 바로 |
| `space` | 문자열. 캐릭터 뒤 공간(배경) id(Vishamos 인스펙터 목록, §2.4). 투명 공간도 id 하나다. 바꾸면 캐릭터를 그 공간의 기준점 + 그 공간에 저장된 `space_pose`에 다시 놓는다. 카메라는 움직이지 않는다. 목록에 없는 id면 `[설정] space 값이 잘못됨` | 있음 | 저장. 켤 때 마지막 공간(없으면 Vishamos 시작 공간) | 바로 |
| `space_pose` | 객체 `{"x":수,"y":수,"z":수,"yaw":수}`: 지금 공간 안 캐릭터 위치 조정(미터, 공간 기준점 기준)과 Y축 회전(도, −180∼180으로 감아 씀). 네 값 모두 있어야 함 | 있음(지금 공간의 값, 없으면 모두 0) | 저장(공간별) | 바로 |
| `body_stats` | `true`/`false`. Body 수신 통계 로그(§3.1) | 있음 | 저장 안 함. 켤 때 `false` | 바로 |

- 값이 형식·범위를 벗어난 키는 적용하지 않고 log warn `[설정] <키> 값이 잘못됨`을 보낸다. 같은 메시지의 나머지 키는 적용한다.
- 이 문서에서 "게임 캐릭터"는 움직임이 `animator`인 캐릭터, "대화 캐릭터"는 `tracking`인 캐릭터다. `action_keys`·`move_keys`는 `animator`일 때만 `config.get` 답에 있다.
- 캐릭터가 없으면(교체·로딩 중) `motion`·`root_locked`·`recenter`·`outfit`·`action_keys`·`set_keys`·`move_keys`·`weapon`·`sub_weapon`은 적용하지 않고 log warn `[설정] 캐릭터가 없어 <키>를 처리하지 못함`을 보낸다. 대화 캐릭터에 `action_keys`·`move_keys`를 보내면 `[설정] 게임 캐릭터가 없어 <키>를 처리하지 못함`.
- `action_keys`·`set_keys` 항목의 입력 부분(`"input":"key"|"mouse","code":정수`)은 화면 감지로 바꿀 수 있다: `{"input":"detect","group":"묶음 이름","value":"보낼 값"|null}`, 선택 `"from":"보낼 값"|null`(§2.2).
- preset을 고를 때는 `character`·`motion`·`game`과 `action_keys`·`set_keys`·`move_keys`(`tracking`이면 `set_keys`만)를 같은 `config.set`에 함께 보낸다. `outfit`·`weapon`·`sub_weapon`도 함께 보낼 수 있다. Vishamos는 `character` → `motion` → `game` → 목록 → `weapon` → `sub_weapon` → `space` → `space_pose` 순서로 처리한다(메시지 안의 키 순서와 관계없이). 캐릭터와 공간을 함께 바꿀 때도 같은 `config.set`에 보내면 된다. 이미 저장된 목록을 쓰려면 목록 없이 `character`·`game`만 보내도 된다. 목록의 레이어·상태 이름은 그 캐릭터의 구성별 Animator에 맞춰져 있어야 한다.
- `root_locked`는 Vishamos 창의 F10으로도 바뀐다. 컨트롤러 화면은 `config.get`으로 다시 읽어 맞춘다.

### 2.1 보정 (`recenter`)
| 값 | 동작 | Vishamos 로컬 키 | 실행하지 못하는 때 |
|---|---|---|---|
| `"body"` | 지금 어깨선을 몸 정면으로 저장(카메라가 정면에서 벗어난 만큼 뺌) | F7 | 두 어깨가 안 보일 때 |
| `"head"` | 지금 머리 자세를 정면으로 저장 | F8 | 얼굴을 추적 중이 아닐 때 |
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
컨트롤러가 `character`·`outfit`·`weapon`·`sub_weapon`·`action_keys`·`set_keys`에 넣을 값을 고르기 위한 읽기 전용 목록이다. 저장하지 않고 바꿀 수 없다. 실행 중에는 바뀌지 않으므로 연결마다 한 번 받으면 된다.
```json
{"characters":[
  {"id":"slim","motions":["tracking"],"outfits":[],
   "sets":[
     {"set":0,"weapon":null,"slot":"main","allow_sub":true,"name":"맨손","actions":[]},
     {"set":1,"weapon":"나무창","slot":"main","allow_sub":false,"name":"나무창","actions":[]}]},
  {"id":"fighter","motions":["tracking","animator"],"outfits":[],
   "sets":[
     {"set":0,"weapon":null,"slot":"main","allow_sub":true,"name":"맨손","actions":[{"layer":"Base Layer","state":"Idle"},{"layer":"Action","state":"Punch"}]},
     {"set":1,"weapon":"나무창","slot":"main","allow_sub":false,"name":"나무창","actions":[{"layer":"Action","state":"Thrust"}]},
     {"set":2,"weapon":null,"slot":"main","allow_sub":false,"name":"","actions":[]},
     {"set":3,"weapon":"방패","slot":"sub","allow_sub":true,"name":"방패","actions":[]}]}]}
```
- `characters`: Vishamos 캐릭터 목록 순서. `id`는 `character` 값, `motions`는 그 캐릭터에서 `motion`에 넣을 수 있는 값(하나 이상).
- `outfits`: `outfit`에 넣을 수 있는 id. 의상 기능이 생기기 전까지 빈 배열.
- `sets`: 그 캐릭터가 고를 수 있는 무기(움직임과 관계없이 같음). `weapon`은 `weapon` 키와 `set_keys`의 `weapon`에 넣을 값(`null`은 맨손), `set`은 `set_keys`의 `set` 값, `name`은 표시 이름. `actions`는 그 무기를 들었을 때 `action_keys`의 `layer`·`state`로 쓸 수 있는 이름. `actions`는 `motion`이 `animator`일 때만 쓰고, `animator`를 지원하지 않는 캐릭터는 항상 빈 배열이다.
- `slot`: `main` 주무기로만, `sub` 보조무기로만, `both` 둘 다(같은 무기를 양손에 들어도 됨). `allow_sub`: 이 무기를 주무기로 들 때 보조무기를 함께 들 수 있는지. `false`면 보조무기를 고르지 못하게 한다. `slot`이 `sub`이면 `allow_sub`는 뜻이 없고 `actions`는 빈 배열이며 `set_keys`의 `set`·`weapon`에 쓸 수 없다.
- `name`이 `""`인 항목은 쓸 수 없는 무기다(번호만 유지, `actions`는 빈 배열). 고를 목록에서 뺀다. 맨손은 `set` 0 하나뿐이므로 `weapon`이 `null`이어도 `name`이 `""`이면 맨손이 아니다.
- 같은 캐릭터에 같은 `weapon`이 둘이면 이름으로는 첫 항목이 골라진다.

### 2.4 공간 목록 (`spaces.get`)
컨트롤러가 `space`에 넣을 값을 고르기 위한 읽기 전용 목록이다. 처리 조건은 `characters.get`(§2.3)과 같다.
```json
{"spaces":[{"id":"none"},{"id":"room"}]}
```
- `spaces`: Vishamos 공간 목록 순서. `id`는 `space` 값이다. 투명 공간(아무것도 그리지 않음)도 항목 하나이며 id는 Vishamos 인스펙터에서 정한다.

### 2.5 지정한 쌍의 키 목록 (`keys.get`·`keys.set`)
방송 중인 캐릭터·게임을 바꾸지 않고, 지정한 (캐릭터, 게임) 쌍의 `action_keys`·`set_keys`·`move_keys`(§2 형식)를 읽고 저장한다. `config.get`·`config.set`은 이 메시지와 관계없이 그대로다.
```json
// 41 → 11 읽기
{"character":"fighter","game":"gameA"}
// 41 → 11 저장 (목록은 있는 것만. game이 null이면 "게임 지정 없음" 쌍)
{"character":"fighter","game":"gameA",
 "action_keys":[{"input":"key","code":32,"layer":"Action","state":"Punch","type":"once"}],
 "set_keys":[{"input":"key","code":49,"set":1}],
 "move_keys":{"forward":[87],"back":[83],"left":[65],"right":[68]}}
// 11 → 41 답 (type은 keys.get. 요청이 keys.get이든 keys.set이든 처리 뒤 그 쌍의 값)
{"character":"fighter","game":"gameA",
 "action_keys":[…],"set_keys":[…],"move_keys":{"forward":[…],"back":[…],"left":[…],"right":[…]}}
```
- `character`(§2.3 목록의 `id`, `motions`에 `animator`가 있는 것)와 `game`(문자열 1자 이상 또는 `null`)은 항상 있어야 한다.
- 저장값이 없는 쌍의 답: `game`이 문자열이면 빈 목록(`action_keys`·`set_keys` 빈 배열, `move_keys` 네 방향 빈 배열). `game`이 `null`이면 Vishamos 기본 목록(실제로 쓰이는 값). 빈 목록을 보고 그대로 저장하면 기본 키가 사라지므로 `null` 쌍은 답을 그대로 쓰면 된다.
- `keys.set`은 목록마다 §2 형식을 따로 검사한다. 항목이 하나라도 틀린 목록은 저장하지 않고 log warn `[설정] <키> 값이 잘못됨`, 나머지 목록은 저장한다. 없는 목록은 그대로 둔다. 일부가 틀려도 답은 온다.
- 저장은 그 쌍에만 한다. 지금 캐릭터·`game`·마지막 캐릭터·마지막 게임은 바뀌지 않는다. 그 쌍이 지금 쓰는 쌍이면 바로 적용하고(쓸 수 없는 무기 경고 포함), 아니면 저장만 한다.
- 쌍을 처리할 수 없으면 저장도 답도 없이 log warn 한 줄만 온다(모든 요청은 답이나 warn을 받는다): `[설정] <type>의 data가 객체가 아니라 처리하지 않음`, `[설정] <type> character 값이 잘못됨`(없거나 목록에 없음), `[설정] <type> game 값이 잘못됨`(없거나 형식 틀림), `[설정] 게임 캐릭터가 아니라 <type>을 처리하지 못함`(`animator`를 지원하지 않는 캐릭터). `<type>`은 `keys.get` 또는 `keys.set`.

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

## 3. 로그
| `level` | 보내는 것 |
|---|---|
| `error` | 재접속 중단, 설정 파일을 읽지 못함, 서버 주소 없음 |
| `warn` | 서버 에러(등록 뒤 404 제외), 잘못된 설정 값(`keys.get`·`keys.set` 요청 오류 포함), 캐릭터가 없음, 보정 실패, `set_keys`의 번호·무기 이름이 캐릭터에 없거나 쓸 수 없는 무기(항목마다 한 줄) |
| `info` | 연결 상태 전환(`이전 → 다음`, 끊김이면 이유) |

- 상태 이름은 Synapse §3a와 같은 5개(대기중·연결중·등록중·연결성공·연결실패)다.
- `message`는 Unity 로그와 같은 문장(한국어)이다. 캐릭터 등 그 밖의 앱 로그는 보내지 않는다.
- 서버 주소, 받은 바이너리, 예외 문장은 들어가지 않는다. 예외로 끊기면 이유는 `연결 예외 <예외 종류>`(예: `[Synapse] 연결중 → 연결실패 (연결 예외 WebSocketException)`)로만 보낸다. 서버 에러(`error`)의 `message`는 200자로 자른다. 서버가 연결을 닫을 때의 설명과 등록 전 404로 재접속을 멈출 때의 서버 문장은 자르지 않는다.
- 등록 전에 생긴 로그는 보내지 않는다(2026-12-02 변경. 전에는 최근 20건을 모아 등록 뒤 보냈다). 등록 뒤 첫 로그는 상태 전환 `… → 연결성공` 한 줄이다.
- 등록 뒤 Synapse가 보내는 에러 404(41이 접속해 있지 않음)는 로그로 보내지 않는다.


### 3.1 Body 수신 통계 (`body_stats`)
- 켜져 있으면 5초마다 `info` 한 줄: `[Body 통계] 수신 <N>개(초당 <r>), seq 건너뜀 <G>, 카메라 간격 평균 <a>ms·최대 <b>ms, 도착 간격 최대 <c>ms, 지연 흔들림 <d>ms, 지연 증가 <e>ms`. 받은 것이 없으면 `[Body 통계] 수신 0개`.
- 지연은 Vishamos 처리 시각 − Body `timestamp_ms`라 절대값은 의미 없다. 흔들림 = 5초 안의 최대−최소, 증가 = 5초 평균 − 켠 뒤 최솟값(밀림이 쌓이면 커짐).
- 진단용이다. 평소에는 끈다.
---

## 4. 변경 이력 관리
- 키를 더하거나 형식·동작이 바뀌면 명세 01 §3.6과 이 문서를 함께 고치고, 위 "갱신"에 날짜와 바뀐 절을 적는다.
