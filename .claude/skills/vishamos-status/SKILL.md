---
name: vishamos-status
description: Vishamos 상태 보고 때 visha-common:status에 더하는 항목. 기술 명세의 "구현 현황" 진행도와 외부 규약(Synapse·Body·Face)의 새 판 여부를 확인한다. 읽기만 한다.
---

# Vishamos 상태 보고 보충

`visha-common:status`의 수집·보고 형식에 아래를 더한다. 파일을 고치지 않는다.

## 빼는 것 (공통 스킬보다 우선, 사용자 결정 2026-12-23)
사용자 확인 이슈는 사용자가 필요할 때 직접 보고, 문제가 있으면 말한다. 상태 보고에서는 꺼내지 않는다.
- `사용자확인` 라벨 이슈를 조회하지 않는다(공통 1절 명령 2 생략). 다른 조회 결과에 섞여 나온 것도 뺀다(`확인필요`가 함께 붙은 것 포함).
- "사용자 할 일" 줄과 "qa 판정 필요" 추천을 넣지 않는다. worklist "현재 진행"에 적힌 사용자 확인 대기도 옮기지 않는다.
- worklist "현재 진행"에서 사용자가 하고 있는 일(`(사용자)` 표시, 에디터 작업·에셋 제작 등)도 옮기지 않고 다음 추천으로도 올리지 않는다(사용자 결정 2026-12-25). Claude가 할 일과 사용자의 답을 기다리는 결정만 적는다.
- 확인했는지 묻지 않는다. 사용자가 확인 이슈를 물을 때만 조회한다.
- 예외: 다음 추천 작업이 그 확인 결과 없이는 시작할 수 없으면 그 줄에 이슈 번호만 덧붙인다.

## 추가 수집
아래 명령을 그대로 쓴다. 표의 행과 바뀐 내용(patch)은 출력하지 않는다.

```bash
# 1. 구현 현황: 명세별 개수만. 상태 칸이 미착수·미구현·진행·대기·보류로 시작하면 미착수로 센다
awk -F'|' 'FNR==1{on=0; n=split(FILENAME,p,"/"); id=substr(p[n],1,2)} /^## /{on=/구현 현황/} on&&/^\|/&&!/^\|[-: |]+\|\r?$/&&!/^\| *항목/{s=$3; sub(/^ */,"",s); if(s ~ /^(미착수|미구현|진행|대기|보류)/) t[id]++; else d[id]++; ids[id]=1} END{for(i in ids) printf "%s 완료 %d / 미착수 %d\n", i, d[i], t[i]}' docs/tech_spec/[0-9]*.md | sort

# 2. 외부 규약: 07 머리에 적힌 커밋보다 새 커밋의 해시와 제목만. 세 저장소의 참조 판은 07 머리에 모두 있다
for r in VishaSynapse VishasBody VishaFace_IOS; do
  out=$(gh api "repos/Vishamos/$r/commits?path=docs/protocol/README.md&per_page=20" --jq '.[]|.sha[:7]+" "+(.commit.message|split("\n")[0])') || { echo "$r: 조회 실패"; continue; }
  echo "$out" | while read -r h m; do head -14 docs/tech_spec/07_data_receive.md | grep -q "$h" && break; echo "$r $h $m"; done
done
```
2번에 출력이 없으면 새 판이 없는 것이다. 바뀐 내용은 "명세 참조 갱신" 작업을 시작할 때 읽는다.

## 보고에 더할 줄
```
- 진행도: 01 완료 N / 미착수 N, 03 …
- 외부 규약 변경: <저장소: 새 커밋 해시와 제목> / 없음
```

## 다음 추천에 더할 것
- 외부 규약이 바뀌었으면 공통 순서의 2번(정리 대기) 앞에 "명세 참조 갱신"을 넣는다.
- 같은 순위 안에서는 실행 불가·크래시 → 연결 → 데이터 → 캐릭터 적용 순서.
