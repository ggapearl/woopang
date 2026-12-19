# 공공 장소 데이터 일괄 등록 가이드

> 최종 갱신: 2026-12-19
> 공공데이터 DB INSERT 작업 시 참조

---

## 주간 점검 — `server/public_data/weekly_sync.py` (2026-11-06 대표님 지시)
> 「일주일에 한번씩은 체크해서 업데이트 하는 식으로 운영 … (관광공사 데이터 포함) … 업데이트 할 때마다 뭘 바꾸고 수정했는 지 '효딩쓰' 를 통해서 보고」

작업 스케줄러 **`QUE Public Data Weekly`** — 매주 월 08:30, `C:\Python314\pythonw.exe`. AI(토큰) 안 씀. 보고는 `que_outbox.send(src='공공데이터 주간 점검')` → 효딩쓰 앱.
`server/` 는 git 미추적(로컬 전용)이라 코드는 PC 에만 있다. 로그 `server/logs/public_data_weekly.log` · 보고 `server/public_data/reports/<회차>.md|json` · 상태 `state.json` · 관광공사 목록 `snapshots/`(8주치).

| 본다 | 자동으로 바꾼다 (백업 표 `locations_weekly_bk_<회차>`) | 후보로만 올린다 |
|---|---|---|
| 청사(시·군·구·도청·교육청) ~420곳을 카카오로 다시 찾기 | 좌표 — 이름 일치 + 150m~3km + 같은 이름 다른 자리 없음 (한 번에 20곳까지) | 이름 바뀜(행정구역 개편) · 3km 넘게 어긋남 · 같은 이름 여러 곳 |
| 고도 0/NULL | Open-Elevation 해발(한 주 600곳, 값 0 이하는 다시 안 물음) | — |
| 중복(H1 규칙: 같은 분류·같은 이름 100m / 지역명+이름 50m) | **지난번 뒤로 새로 들어온** 행끼리만 (20곳까지) | 예전부터 있던 중복 |
| 뜻없는 이름(점구분·정류장·교차로·IC·「보건소」 한 단어 …) | — | 전부 |
| 사진 파일 · 한반도 밖 좌표 · 분류별 건수 · 공공교통 건수 · 화장실 원본 수정일 | — | 보고만 |
| **관광공사** 반려동물 여행지(`KorPetTourService2`) — 응답 · 우리 프록시(`/proxy/*` 4종, 앱과 같은 파라미터) · 앱이 읽는 칸 · 전국 목록 지난주와 비교 | — (앱이 그때그때 받아 씀 — DB 에 저장 안 함) | 보고만: 새로 · 빠짐 · 이름 바뀜 · 자리 옮김 |
| 축제·행사 3곳(`KorService2 searchFestival2` · 표준데이터 문화축제 · 공연행사) 활용신청 상태 | — | 보고만 (11-06 기준 셋 다 「등록되지 않은 서비스키」 → 앱 「축제」 칩 비어 있음) |
| **가게(상가정보)** 원본 기준월 — 상가정보 API 응답 머리의 `stdrYm` (한 번만 부름) (12-18) | 우리가 넣은 기준월(`state.json` 의 `stores_stdr`, 처음 `202609`)보다 새로우면 **전국 다시 받기 `stores_all.py` 를 창 없이 띄운다**(`hidden.spawn` · 로그 `logs/stores_refresh.log`). 다음 주에 끝났는지 보고, 멈췄으면 다시(세 번까지) | 세 번 띄워도 못 끝내면 보고만 |
| **해외 장소(Overture)** 새 판 — `world_places.weekly()` (12-18) | 새 판이면 대만 · 도쿄 일대를 받아 넣기 · 고치기 · 사라진 곳 끄기 | 한 지역에서 사라지는 곳 15% 넘거나 전체가 15% 넘게 줄면 그 지역은 보류 → 보고 |

- **사용자 데이터는 못 건드린다**: 공공 11종 분류 + 공공 출처(`GOV.KR` 꼴 username)만 대상, 쓰기 직전에 분류를 다시 보고 아니면 건너뜀. 지울 행에 사람 흔적(REFS 8표)이 있으면 안 지움. 점검 뒤 값이 바뀐 행은 건너뜀(`expect`).
- 한 종류가 평소보다 많으면(CAP) 그 종류는 자동 반영을 멈추고 후보로 돌린다. 첫 회차는 청사 좌표도 후보로만(기준선).
- **H1 정리(`locations_h1_backup_20261031`)가 반영되기 전엔 자동으로 아무것도 안 바꾼다** — 같은 행을 두 번 고치지 않게.
- 효딩쓰가 「공공데이터 후보 반영해줘」를 받으면: `python C:\woopang\server\public_data\weekly_sync.py --apply-proposals latest`
  (일부만 `--only rename,coord_far,unclear,coord,dup,dup_new,junk` · `--ids 1,2` · 먼저 `--dry` 로 돌려 보고 결과를 대표님께). 반영 결과도 효딩쓰 앱으로 간다.
- 되돌리기: `--rollback <회차>` (그 회차 백업 표로 값·지운 행을 되살리고 표 이름 끝에 `_rolledback`).
- 시험: `--dry`(끝까지 돌리고 ROLLBACK · 알림·상태 그대로) · `--dry --assume-h1`(자동 반영 경로까지) · `--selftest <보고 회차>`(한 트랜잭션에서 반영→되돌리기→처음과 같은지 비교→전부 ROLLBACK).
- 판정 규칙을 바꿀 땐 `--dry` 결과를 H1 계획과 맞춰 볼 것 — 11-06 첫 시험에서 좌표 후보 24곳이 H1 이 정한 자리와 전부 일치(차이 0). 「삼거리·사거리」는 정크 규칙에서 뺐다(천안삼거리공원 · 장군봉삼거리 전망대).

---

## 근처 가게 — 상가정보(`public_stores`) · 인허가 영업 상태(`public_store_status`) (2026-11-27)
> 대표님 「폐업하거나 한 가게들은 보여줄 필요가 없을 것 같은데?」 — 앱 「근처 가게」(StoreManager · 운영 `/api/stores/near`)

- 가게: `server/public_data/stores_import.py` — 소상공인 상가정보 → `public_stores` (11-27 전국 1,547,807곳 · 시군구 256곳).
- 영업 상태: `stores_status.py --sigungu <다섯 자리> [--apply]`(한 곳) · `stores_status_all.py [--only 41,26 …]`(여러 곳) — 행정안전부 인허가 6개 서비스 → `public_store_status`.
  폐업 · 휴업으로 맞은 가게는 근처 응답에서 빠지고, 영업이면 전화번호가 붙는다. 사용법 · 맞추는 규칙은 두 파일 머리 설명.
- 함정 (11-27 확인):
  - 인허가 주소는 **새 시도 이름**(전남광주통합특별시 · 강원특별자치도 · 전북특별자치도)으로 적혀 있다 — 옛 이름(광주광역시 · 전라남도 · 강원도 · 전라북도)으로는 0줄.
  - **세종**은 가게 표의 시군구 이름이 시도 이름과 같다 — 주소 앞부분은 「세종특별자치시」 한 번만 (`area_codes`).
  - **구가 있는 시**(수원 · 성남 · 부천 · 화성 · 창원 · 청주 · 전주 …)는 구마다가 아니라 **시청 코드 하나**로 시 전체를 받는다 — 러너는 같은 시(시군구 코드 앞 네 자리)의 구를 다 넣은 뒤에 받은 쪽을 지운다(구마다 지우면 시 전체를 구 수만큼 다시 받는다).
  - API 는 한 쪽 1~2초인데 가끔 1~3분 멈춘다(시간 초과 → 다시). 시도를 나눠 동시에 돌린다(11-27 다섯 줄). 하루 한도는 서비스마다 10,000번(개발계정) → **2026-11-28 운영계정 승인으로 100,000번**(인증키는 그대로 · 포털에서 쓰는 API 27개 모두 운영계정 신청 — 23개 자동승인, 관광공사 국문 · 반려동물 · 에어코리아 측정소 · 대기오염 4개는 제공기관 심의) — 한도면 바로, 여덟 곳 잇달아 실패하면 러너가 멈추고 다음 날 다시 돌리면 이어서. 밤엔 원천 서버가 무거워 30초에 504 가 잦다.
  - 받은 쪽 파일은 다 쓴 뒤 바꿔 끼운다(쓰다 꺼져 반쪽 파일이 남으면 그 시군구가 매번 JSONDecodeError — 11-28 평창).
- 끝낸 시군구는 `status_cache/_done.txt`(기본 7일 안에 맞춘 곳은 건너뜀 · `--fresh-days N`). 확인: 폐업으로 맞은 가게가 운영 `/api/stores/near` 에서 빠지는지 (11-27 서울 종로 · 광진 5/5). 11-28 10:14 전국 256곳 끝.
- **숙소 길 `/api/stores/stay` (2026-11-29 — 관광공사 숙박이 20km 안에 없어 앱 「숙소」가 비던 곳)**: 같은 `public_stores` 의 숙박업(호텔/리조트 · 여관/모텔 · 펜션 · 캠핑 …)을 가까운 순으로 준다.
  `radius` 500~20000m(기본 10000) · `limit` 1~150(기본 100) · 폐업 · 휴업 빼고 · `기숙사/고시원` 은 뺀다(`STAY_SKIP_UPJONG`). 응답 모양은 `/api/stores/near` 와 같다.
  약 1.1km 칸마다 10분 캐시(`_stay_cells`). 앱은 「숙소」를 고른 동안만 묻는다(`StoreManager` — `docs/claude/data-managers.md`).
- **달마다 자동 (11-28 대표님 「한달에 한번씩 자체적으로 체크해서」)**: `server/launchers/stores_status_guard.py` 를 헬스체크(30분)가 부른다 —
  낮 9~17시에 하루 한 번 `stores_status_all.py --fresh-days 30 --part i/4` 네 갈래를 창 없이 띄운다(맞춘 지 30일 지난 곳만 · 시 단위로 나눔 · 로그 `server/logs/stores_status_part<n>.log`).
  한도로 멈추면 다음 날 이어서. 맞춘 지 40일 넘은 시군구가 생기면 텔레그램으로 알린다.
- **원본이 새로 나오면 전국 다시 받기 (12-18 대표님 「일주일에 한번 업데이트 여부 체크해서 갱신」)**: 상가정보는 분기마다 새 기준월로 바뀐다
  (data.go.kr 파일 제목 `상가(상권)정보_20260930` · 차기 등록 예정 2027-01-31 · API 응답 머리 `header.stdrYm`). 주간 점검이 매주 기준월만 보고, 새로우면 `stores_all.py` 를 띄운다(위 주간 점검 표).
  - **막는 장치 (12-18)**: `stores_import.py` 는 받은 원본이 그 시군구의 지금 켜진 가게(사장님 가게 빼고)의 **절반도 안 되면 아무것도 안 바꾸고 멈춘다** — API 가 0건 · 덜 준 것으로 시군구 가게를 전부 끄지 않게. 원본이 맞으면 `--force`.

---

## 해외 장소 — Overture Maps Places (`world_places`) (2026-12-18)
> 대표님 「응 그러면 Overture Places 로 해」 — 나라마다 공공 DB 가 고르지 않아(조사 `E:\효딩쓰\우팡앱\1218_해외공공DB\` — 관광지 · 가게를 둘 다 공공으로 주는 곳은 프랑스 · 대만뿐) 전 세계 개방 데이터를 바탕으로 쓴다.

- 넣기 · 갱신: `server/public_data/world_places.py` (`--ddl --apply` · `--region tw|jp-tokyo` · `--all` · `--apply|--dry` · `--check` · `--force`). 사용법은 파일 머리. 주간 점검이 `weekly()` 를 부른다(위 표).
- 원본: Overture 판은 **매달**(10-21 · 11-18 · 12-16 …) — 최신 판 번호 `https://stac.overturemaps.org/catalog.json` 의 `latest`. 파일은 S3 공개(계정 · 키 없음), duckdb(`pip install duckdb` — 12-18 설치)로 **지역 범위만** 골라 받는다(동아시아가 파일 하나 816MB → 대만 122MB · 도쿄 116MB, 각 30초 안팎). 받은 원본은 넣은 뒤 지운다(`world_cache/`).
- 라이선스: 행마다 `sources`(meta · Foursquare · AllThePlaces · Microsoft …) · `license`(CDLA-Permissive-2.0 · Apache-2.0 · CC0-1.0). **OSM 이 안 섞여 있어 우리 DB 공개 의무 없음.** 앱에 보여 줄 땐 출처 「Overture Maps Foundation」 표시.
- 지역: `REGIONS` 에 한 줄(대만 · 일본 도쿄 일대 — 서 · 남 · 동 · 북). 같은 장소는 Overture 번호(GERS id — 판이 바뀌어도 같다)로 알아본다. 우팡M 숨김(`hidden`)은 갱신이 안 건드린다.
- 고르는 것: `CATS`(Overture `basic_category` → 우팡 분류 food · cafe · shop · stay · landmark · culture · park · religious, 분류별 최소 신뢰도) · `operating_status` 가 영업 중이 아니면 뺌 · 그 나라 주소.
- 12-18 첫 판(2026-12-16.0): **대만 377,882곳 · 도쿄 일대 419,255곳**(표 464MB). 같은 판으로 다시 돌리면 새로 · 고침 · 끔 0, 범위를 줄여 80% 가 사라지게 하면 보류(되돌림) — 둘 다 확인.
- 품질 (12-18 확인 — 자세히 `E:\효딩쓰\우팡앱\1218_해외공공DB\overture_시범.html`):
  - 유명한 곳 18곳(동네 · 역 빼고) 모두 있다 — 이름이 조금 다른 곳 포함(台灣九份老街 · 東京スカイツリータウン). 좌표는 대부분 100m 안. 분류는 틀린 것이 섞임(메이지 신궁 → christian_place_of_worship · 스린 야시장 → market 「가게」).
  - **한국어 이름 거의 없음**(대만 0 · 도쿄 87) · 영어 이름도 2~3%. 현지어 이름 = 간판과 같은 말.
  - 영업 상태 칸은 거의 비어 있다 — 신뢰도(`confidence`)가 사실상 실존 판단. 서울 종로에서 상가정보와 견주니 이름까지 맞는 비율이 신뢰도 0.9+ 43% · 0.7~0.9 36% · 0.5~0.7 20% · 0.5 미만 16%, 맞은 곳 좌표 차이 중앙값 7m.
- **앱에는 아직 안 나온다** — 서버가 한국 밖 좌표로 이 표를 내려 주는 길(`/api/stores/near` 등은 지금 한국 좌표만 받음)과 앱 출처 표시는 대표님 확인 뒤.
- **앱에 내려 주기 `GET /api/world/near?lat=&lon=[&wide=0]`** (`server/world_near.py`, 12-19 — 앱 `WorldManager` 가 1.3.00 부터 부른다): 한국 안이거나 둘레에 장소가 하나도 없으면 `status=no_region`. 「한국 안」은 사각형(`_KOREA` — `public_stores` 와 같다)에서 그 안의 일본(쓰시마 · 규슈 북부 · 야마구치, 북위 34.95 아래 · 동경 129.05 동쪽 — `in_korea`)을 뺀 곳 (12-19 — 예전엔 후쿠오카 · 기타큐슈 · 쓰시마도 「한국」으로 읽어 빈 목록을 줬다). 가게류(food · cafe · shop) 50m · 20곳 + 넓게(landmark · park · stay · sport · toilet) 5km · 100곳, 가까운 순 · 칩 8개 이름만(culture · religious 가 남아 있으면 landmark). 우팡M 숨김(`hidden` + `public_hide`) · 같은 이름 우팡 장소 30m 안이면 뺀다. 0.001도 · 0.005도 칸마다 10분 기억(시부야 실측 18ms · 160ms). 앱 쪽 규칙은 [data-managers.md](data-managers.md) `WorldManager`.

## 장소 이름의 「읽는 줄」(로마자) — 국내 · 해외 공통 (2026-12-18)
> 대표님 「그 말을 쓰는 사람이 아니면 아래에 로마자 발음이 나오면 돼 · 1줄은 현지 글자 그대로 · 로마자가 없으면 로마자로 바꿔 줘야 — 외국인은 태국어를 못 읽잖아」
- 앱: 1줄 = 이름(현지 글자 그대로), 2줄 = `name_read`. **기기(앱) 언어가 `name_lang` 과 같으면 2줄 없음**(한국어 기기 + 한글 이름). 기기 언어 = `AppLanguage.Extra ?? AppLanguage.Code`. 앱 `R0926Romanizer.ReadFor` — 목록(`R0926PlaceRows`) · AR 박스(`Indicator` 의 ReadText) · 정보창(`R0926RomanLine`) 세 곳이 쓴다. 매니저가 자료를 받을 때 `Remember(이름, name_read, name_lang)`.
- 서버가 붙인다: `/api/stores/near`(가게) · `/proxy/locationBasedList` · `/proxy/stay/…`(관광공사 — `_tour_add_reads`) · `/api/nearby-facilities`(공공교통). 한글은 `server/place_names.py` 가 그 자리에서(외부 라이브러리 없음), 일본어 · 중국어 · 태국어는 무거운 사전이 필요해 **미리 만들어 둔 값**: 해외 장소 `world_places.name_read`(넣을 때) · 해외 역 · 터미널 `public_facility_reads`(`public_data/facility_reads.py` — 주간 점검이 새 이름을 채움).
- 규칙(`public_data/romanize.py` 의 `read_line`): 이름에 로마자 짝이 이미 있으면 2줄 없음(`already_read` — 「Seoul Station (서울역)」 · 「法船咖啡 Fachuan cafe」) → 공식 영어(`names.common.en` · `rules`) → 브랜드 영어 → 소리 옮김(**이름 속 영어 · 숫자는 그대로, 현지 글자만** — 「WILLERバスターミナル大阪梅田 → WILLER Basu Terminal Osaka Umeda」) → 옮길 도구가 없는 말(홍콩 · 마카오 광둥어 · 아랍어 등)은 이름 속 영어만.
  - 한국어: 국어의 로마자 표기법(연음 · 비음화 · 유음화 · 구개음화 · ㅎ 축약, 명사의 ㄱㄷㅂ+ㅎ 은 밝혀 적음 — 묵호 Mukho). 체인은 공식 영어(`_BRANDS` — 스타벅스 강남역점 → Starbucks Gangnamyeok), 역 · 터미널은 영어 꼬리(서울역 → Seoul Station · 2호선 → Line 2). 앱의 `R0926Romanizer.Romanize` 가 같은 규칙 — **고치면 둘 다**.
  - 일본어: fugashi + unidic-lite 낱말 나누기 → pykakasi 헵번식(장음 줄임). 외래어는 원래 영어(珈琲 → Coffee), 지점 꼬리 「店」는 뺀다. 중국어: pypinyin(한자 덩어리째 읽고 낱말끼리 붙임 — 长春 Changchun · 长安 Chang'an), 대만 관용 지명은 `ZH_PLACE`(台北 → Taipei). 태국어: pythainlp 낱말 나누기 → royin.
  - 「Point (…)」 는 공공교통 표의 자리표시(영어 이름 없음) — 괄호 안을 읽는다.
  - 약한 곳: 일본 고유 이름 일부(与ろゐ屋 · 一蘭 Ichi Ran), 중국어 여러 소리 글자 일부(上行) · 번체 낱말 나누기, 태국어 숨은 모음(กรุงเทพมหานคร).
- 도구(사용자 폴더에 설치 — **`-I` 없이 돌린다**): pypinyin · pykakasi · fugashi · unidic-lite · pythainlp. 주간 점검 작업은 pdnom 사용자로 돌아 그대로 쓴다.

## 공공 장소 숨김 목록 — 삭제요청 → 우팡M 승인 → 앱에서 빠짐 (2026-12-19)
> 대표님 「사용자가(실제 장소를 등록한 사람) 근처에 공공DB로 받은 장소가 있으면 그걸 삭제요청하면, 우팡앱 내에서 API 요청할 때 해당 값을 보이지 않도록」 → 「응 해」
- 정본: `server/public_hide.py`(머리 설명). 표 `public_hidden(source, source_id …)` — 처음 숨길 때 만든다. 출처 4개: `tour`(관광공사 contentid) · `store`(상가업소번호 — 앱 번호 `st_…` 도 받음) · `facility`(`public_facilities.id`) · `world`(Overture `ov_id`).
- **번호로 막고 이름으로 막지 않는다** — 같은 이름의 다른 지점(GS25 · 공중화장실)까지 사라지거나, 이름이 바뀌면 되살아나기 때문. 원본이 갱신돼도(관광공사는 매번 · 가게는 분기 · 해외는 매달) 번호가 같아 다시 안 나온다. 가게 · 해외는 그 표의 `hidden` 칸도 같이 켠다(갱신이 안 덮는다).
- 받기: 앱 `/fix_upload` 에 `remove_request` + `source` · `source_id`(+ 이름 · 좌표 · 사유)가 오면 `fix_requests` 에 `target_id 0` 으로 적는다(칸 `source` · `source_id` 는 첫 요청 때 더함).
- 승인: 우팡M 「장소 → 삭제 요청」의 공공 장소 줄 → 「앱에서 숨기기」(`POST /admin/api/fix-requests/<id>/hide` — 같은 장소의 대기 요청을 함께 승인) · 「요청 거절」. 되살리기: 같은 칸 맨 아래 「숨긴 공공 장소」(`/admin/api/public-hidden` · `/unhide`).
- 빼는 곳: 관광공사 프록시 목록(`/proxy/locationBasedList` · `/proxy/stay/…` — 캐시는 원본 그대로 두고 내보낼 때 뺌) · `/api/stores/near` · `/stay` · `/api/nearby-facilities`(응답에 `id` 추가) · 지도 `/api/map/places`. 읽기는 60초 캐시, 숨기거나 되살리면 바로 비운다. 표를 못 읽으면 빈 목록(몽땅 숨기는 쪽으로 실패하지 않게).
- 같은 이름 30m 안 겹침 규칙(가게)은 그대로 — 단 **사장님 확인 가게(`owner_user`)는 그 규칙으로 숨기지 않는다**.
- **앱은 다음 버전부터** 출처 · 번호를 보낸다(1.2.99 까지는 관광공사 contentid 를 우팡 장소 번호로 보내고, 가게 · 공공교통 · 해외는 번호 -1 이라 삭제요청이 막힌다).
  앱 쪽(12-19 만듦): `RemoveRequest.TryPublic` 이 상세의 `DoubleTap3D.InfoSource`(TourPlaceData · StoreData · WorldData · FacilityData — 공공교통은 `FacilityInfo.Configure` 가 넣고 `FacilityData.id` 를 받는다)로 출처를 고르고 `target_id 0` + `source` · `source_id` · `name` · `latitude` · `longitude` 를 싣는다. 번호가 없으면(옛 캐시의 공공교통 0) 보내지 않고 안내.
- **삭제 사유(B안, 12-19 대표님 「삭제요청 B안으로 해줘」)** — 남의 장소 · 공공 장소의 삭제 요청 창에 「이름 · 출처」 한 줄 + 사유 칸 넷(`문을 닫았어요` · `위치가 달라요` · `제 장소와 겹쳐요` · `기타` — 한 번 더 누르면 풀림) + 자세한 내용(200자 · 키보드 위 입력줄) + 「적지 않아도 요청할 수 있어요 | 0/200」. `description` = `칸 — 글` · 칸만 · 글만 · 빈 값(예전 고정 영어 문구는 없앰).
  내 장소 「지우기」 · 정보 수정의 「수정을 취소할까요?」(복제본 — `R0926RemoveReason.Strip`)에는 없다. 칸 · 연결 `Redesign0926ApplyRemoveReason`(v204) · 동작 `R0926RemoveReason`. 우팡M 은 앞의 칸 이름을 분홍 꼬리표로(`admin_app.html` `REMOVE_WHY` · `whyHtml` — 칸 이름을 바꾸면 두 곳을 같이). 플레이 시험 `removereason`(시부야 · 운영 서버로 보내지 않음).

---

## 카테고리 분류
```
⚠️ 모든 공공데이터 색상: NULL (DB에서 color 컬럼 비워둠, 앱 기본색 white로 처리)
⚠️ 공공데이터 카테고리는 publicData 토글로 필터링 (TourAPI와 동일)
⚠️ 공공화장실(toilet)만 별도 카테고리 토글 (보라색)

[publicData 토글 — 공공데이터]
gov        - 시청, 군청, 구청, 경찰서, 소방서, 읍면동 행정복지센터
edu        - 대학교, 도서관, 교육청, 교육지원청
park       - 산 정상(고도 필수), 강/호수, 국립공원, 해수욕장, 공원
utility    - 농협, 우체국
landmark   - 역사 유적지, 다리, 지역 특화 명소, 온천
medical    - 보건소, 종합병원, 보건지소
culture    - 박물관, 미술관, 문화예술회관
sport      - 종합운동장, 체육관
religious  - 주요 사찰, 성당/성지, 향교/서원 (역사적 건축물)
welfare    - 종합사회복지관, 노인복지관, 장애인복지관

[별도 카테고리 토글]
toilet     - 공공화장실 (보라색, CategoryFilterState.Toilet)

[기존 카테고리 토글 — 사용자 데이터]
shop       - 샵/매장 (파란색)
food       - 음식점 (주황색)
cafe       - 카페 (핑크색)

[기존 별도 토글]
hub(터미널) - 고속도로 휴게소는 terminal 토글에 포함 (이미 추가 완료)
```

---

## 이미지 파일 규칙 (필수)
```
⚠️ 중요: 폴더 내에는 아래 파일명만 허용. 다른 파일은 저장하지 않는다.

허용 파일명:
   main.jpg      ← 로고 또는 대표 이미지 (필수, 최소 1장)
   sub_01.jpg     ← 보조 사진 1 (선택)
   sub_02.jpg     ← 보조 사진 2 (선택)
   sub_03.jpg     ← 보조 사진 3 (선택)
   sub_04.jpg     ← 보조 사진 4 (선택, 최대)

규칙:
- 최소 1장(main.jpg), 최대 5장(main + sub 4장)
- 원본 파일명(logo.png, visual_1.jpg 등)으로 저장 금지
- 다운로드 후 반드시 main.jpg / sub_XX.jpg로 변환하여 저장
- 불필요한 원본 파일은 삭제

main.jpg 1:1 비율 규칙:
- main.jpg는 반드시 가로세로 1:1 비율이어야 함
- 최종 저장 크기: 444x444px (JPEG, quality=95)

방법 1: 고해상도 로고/사진이 있는 경우
  from PIL import Image
  logo = Image.open('원본.png')
  size = max(logo.size)
  canvas = Image.new('RGB', (size, size), (255, 255, 255))
  canvas.paste(logo, ((size-logo.width)//2, (size-logo.height)//2))
  canvas = canvas.resize((444, 444), Image.LANCZOS)
  canvas.save('main.jpg', 'JPEG', quality=95)

방법 2: 로고가 저해상도(250px 미만)인 경우 → 상급기관 심볼마크 SVG 활용
  ⚠️ 저해상도 로고를 확대하면 픽셀화 발생 → SVG 벡터 활용 필수
  1. 나무위키/공식사이트에서 상급기관 SVG 로고 검색
  2. SVG에서 심볼 path만 추출 (fill 색상으로 구분: #e6280f, #004799, #0f9e33 등)
  3. 심볼만 포함하는 새 SVG 생성 (흰색 배경, 적절한 viewBox)
  4. Chrome Headless로 800x800 PNG 렌더링:
     chrome --headless --disable-gpu --screenshot=output.png --window-size=800,800 render.html
  5. Pillow로 444x444 JPEG 변환:
     img = Image.open('output.png').convert('RGB')
     img = img.resize((444, 444), Image.LANCZOS)
     img.save('main.jpg', 'JPEG', quality=95)
  6. 임시 파일(svg, html, png) 정리

방법 3: 로고를 구할 수 없는 경우
  → sub 사진(건물/내부) 중 대표적인 것을 1:1 중앙 크롭하여 main.jpg로 사용
  from PIL import Image
  img = Image.open('sub_01.jpg')
  w, h = img.size
  size = min(w, h)
  left, top = (w - size) // 2, (h - size) // 2
  cropped = img.crop((left, top, left + size, top + size))
  cropped = cropped.resize((444, 444), Image.LANCZOS)
  cropped.save('main.jpg', 'JPEG', quality=95)
```

### 공공데이터 이미지 자동 생성 규칙 (필수)
```
⚠️ 중요: 공공데이터 INSERT 시 이미지를 반드시 함께 생성해야 함
   main_photo, folder, sub_photos가 비어있으면 앱에서 오브젝트 생성 실패

카테고리별 이미지 생성 전략:
┌─────────────┬──────────────────────────────────────────────┐
│ 카테고리    │ 이미지 생성 방법                             │
├─────────────┼──────────────────────────────────────────────┤
│ 주요 거점   │ 공식 사이트에서 로고/사진 수집               │
│ (landmark,  │ → main.jpg (444x444) + sub_01~04.jpg         │
│  culture,   │                                              │
│  religious) │                                              │
├─────────────┼──────────────────────────────────────────────┤
│ 일반 공공   │ 카테고리별 심볼 아이콘 자동 생성 (Pillow)    │
│ (gov, edu,  │ → main.jpg = sub_01.jpg (동일 파일)          │
│  medical,   │ 실제 사진 구할 수 없는 경우 심볼로 대체      │
│  sport,     │                                              │
│  welfare,   │                                              │
│  utility)   │                                              │
├─────────────┼──────────────────────────────────────────────┤
│ toilet      │ SVG 심볼 아이콘 직접 생성                    │
│ (공공화장실)│ → _shared_toilet/ 공용 폴더 1개 사용         │
│             │ → 모든 화장실이 동일 폴더/파일 공유          │
│             │ → 각 폴더에 파일 복제 불필요                 │
└─────────────┴──────────────────────────────────────────────┘

sub 사진 규칙:
- 주요 거점(박물관, 종합운동장, 랜드마크 등): 실제 사진 sub_01~04 수집
- 일반 공공(행정복지센터, 보건소 등): main.jpg를 sub_01.jpg로 복제 (동일 파일)
- 화장실: 절대 실사 sub 없음 → main.jpg = sub_01.jpg 동일 SVG 아이콘

카테고리별 심볼 아이콘 색상:
- gov:       (45, 85, 130)  — 파란 계열 (관공서)
- medical:   (40, 110, 80)  — 녹색 계열 (보건)
- edu:       (55, 90, 140)  — 파란 계열 (교육)
- sport:     (50, 120, 90)  — 녹색 계열 (체육)
- religious: (100, 75, 55)  — 갈색 계열 (전통)
- landmark:  (70, 130, 180) — 하늘색 계열 (명소)
- toilet:    (88, 55, 140)  — 보라색 계열 (화장실)

생성 스크립트: server/generate_public_icons.py
실행: python server/generate_public_icons.py
```

---

## 출처 추적 (username 필드)
```
⚠️ 중요: username 필드에 이미지 출처를 기록한다. 'admin' 사용 금지.

출처 표기 규칙:
- 공식 홈페이지: 도메인 대문자 (예: YESAN.GO.KR, CNE.GO.KR)
- Wikimedia Commons: WIKIMEDIA
- 공공누리: GONURI
- 공공데이터포털: DATA.GO.KR
- 직접 촬영: WOOPANG (자체 촬영)

DB INSERT 시:
   username = '{출처}'    ← 'admin' 대신 실제 이미지 출처 기록
```

---

## DB INSERT 절차
```
1. 장소 정보 수집
   - 이름, 주소, 좌표(위도/경도/고도), 카테고리
   - 공식 홈페이지에서 로고/건물사진 다운로드

2. 이미지 저장 구조 (필수)
   uploads/
   └── {YYYYMMDD}_{장소명}/
       ├── main.jpg      ← 로고 또는 대표 이미지 (1:1 비율 필수)
       ├── sub_01.jpg     ← 내부/외관 사진 1
       └── sub_02.jpg     ← 내부/외관 사진 2
   ※ 위 파일 외 다른 파일 저장 금지

3. DB INSERT 양식
   INSERT INTO locations (
       username, name, latitude, longitude, altitude,
       pet_friendly, separate_restroom, instagram_id,
       color, category, status, folder, main_photo, sub_photos,
       model_type, model_scale, created_at
   ) VALUES (
       '{출처}', '{이름}', {위도}, {경도}, {고도},
       {pet_friendly}, {separate_restroom}, '',
       '{색상}', '{카테고리}', 'approved',
       'uploads/{폴더명}', 'uploads/{폴더명}/main.jpg',
       '["uploads/{폴더명}/sub_01.jpg","uploads/{폴더명}/sub_02.jpg"]',
       'cube', 1.0, CURRENT_TIMESTAMP
   )

4. 색상 규칙
   gov (시청/군청/구청/경찰서/소방서/행정복지센터): color='blue'
   toilet (공공화장실): color='purple'
   나머지 (edu/park/medical/culture/sport/utility/landmark/religious/welfare): color=NULL
   ※ color='white' 사용 금지 → NULL로 설정

5. 토글 규칙 (pet_friendly / separate_restroom)
   ⚠️ 중요: DB INSERT 시 반드시 적용

   separate_restroom (화장실분리):
   - 한국 공공기관 전체: true (gov/medical/edu/culture/sport/welfare/utility)
   - 일본 공공기관: false (기본값, 화장실 분리가 보편적이지 않음)
   - 공원/산/해수욕장: false (별도 공중화장실 등록으로 대체)

   pet_friendly (애견동반):
   - 반려견 놀이터/전용 공간: true
   - 한강공원/근린공원/체육공원/산책로/숲길: true (일반적으로 가능)
   - 공원이지만 반려견 금지인 곳: false (예: 신주쿠교엔)
   - 국립공원/자연휴양림: true (외부 산책로 가능)
   - 공공기관(gov/medical/edu 등): false

6. 지하철/기차역/터미널 등록 규칙
   ⚠️ 지하철역, 기차역, 터미널은 locations가 아닌 public_facilities 테이블에 관리
   - public_facilities 테이블 (type: subway/train/terminal/airport)
   - SubwayManager, TrainStationManager, TerminalManager가 이 테이블에서 데이터 조회
   - 해당 데이터는 각 매니저의 카테고리 토글로 표시/숨김 제어

   locations 테이블에는 역 자체를 INSERT하지 않음 (중복 방지)
   단, public_facilities 테이블의 기존 데이터는 적극 업데이트:
   - DB 추가 작업 중 해당 지역 역/터미널 정보가 확인되면 public_facilities UPDATE
   - 좌표 보정, 주소 수정, 노선 정보(extra_info) 갱신 등
   - 신설역 추가, 폐역 삭제 반영
   - 기존 main_photo는 수정 금지 (sub 사진 추가는 가능)
   - 역 근처 공중화장실은 locations 테이블에 toilet 카테고리로 등록 가능
```

---

## 이미지 소스 우선순위
```
1순위: 해당 기관 공식 홈페이지 (go.kr 등) - 공공기관 로고/배너
2순위: 공공누리 1유형 (출처 표기만으로 상업적 이용 가능)
3순위: 공공데이터포털 (data.go.kr)
4순위: Wikimedia Commons CC0 / Public Domain
⚠️ 주의: 저작권 미확인 이미지 사용 금지
⚠️ 주의: 서비스 전 반드시 라이선스 재확인
```

---

## 삭제 시 FK 순서 (필수)
```
DELETE 순서 (반드시 이 순서대로):
1. comment_likes  (WHERE comment_id IN (SELECT id FROM comments WHERE location_id = %s))
2. comments       (WHERE location_id = %s)
3. location_likes (WHERE location_id = %s)
4. fix_requests   (WHERE target_id = %s)
5. locations_fix  (WHERE target_id = %s)
6. locations      (WHERE id = %s)
```

---

## 고도(altitude) 처리 — 필독 (2026-07-28 정립)

### 왜 중요한가
앱은 고도를 **MSL(해발) 기준**으로 사용한다. iOS는 WGS84 타원체 고도를 주므로
[GeoidHelper.cs](../../Assets/Scripts/Location/GeoidHelper.cs)가 지역별 오프셋(한국 ~30m)을 더해
Android(MSL)와 기준을 통일한다. 최종적으로 이 값이 그대로
`CustomARGeospatialCreatorAnchor.SetCoordinatesAndCreateAnchor()` → `anchorManager.AddAnchor(lat, lon, alt, ...)`로 전달된다.

⚠️ **ARCore의 지형 자동 안착 기능(`ResolveAnchorOnTerrain` / `ResolveAnchorOnRooftop`)은 이 프로젝트에서 사용하지 않는다.**
따라서 **altitude 값이 곧 오브젝트가 떠 있는 절대 높이**이며, 자동 보정은 일어나지 않는다.
`altitude=0`은 "지면"이 아니라 **"해발 0m = 바닷물 높이"** 를 의미하므로,
내륙(지면 해발 30~50m)에서는 오브젝트가 **땅속에 묻힌다.**

### 고도 입력 규칙 (신규 INSERT 시 필수)
```
❌ 금지: altitude = 0  으로 넣고 넘어가기
✅ 필수: INSERT 전에 좌표로 표고를 조회해서 채울 것
```
표고 조회는 **Open-Elevation**(오픈소스·무료·인증키 불필요) 사용:
```python
# 여러 좌표 일괄 조회 (POST, 배치 100건 권장)
import json, urllib.request
payload = json.dumps({"locations": [{"latitude": lat, "longitude": lon}, ...]}).encode()
req = urllib.request.Request("https://api.open-elevation.com/api/v1/lookup",
                             data=payload, headers={"Content-Type": "application/json"})
res = json.loads(urllib.request.urlopen(req, timeout=90).read())
elevations = [r["elevation"] for r in res["results"]]   # MSL 기준 — 앱 기준과 일치
```
- 반환값이 이미 **해발(MSL)** 이라 앱 기준과 그대로 맞는다. 별도 변환 불필요.
- ⚠️ **런타임(앱)에서 호출 금지.** 공개 서버는 rate limit이 있고, 스폰마다 네트워크 왕복이
  생겨 화면 끊김이 악화된다. 반드시 **INSERT 시점에 DB에 채워 넣는 방식**으로 처리한다.

### ⚠️ 공공데이터 vs 사용자 업로드 구분 (일괄 작업 시 생명줄)
고도 일괄 갱신 같은 대량 UPDATE는 **반드시 공공데이터만** 대상으로 한다.
사용자 업로드분은 앱에서 등록할 때 **폰 GPS 실측 고도**가 들어가 있어 이미 정상이며,
덮어쓰면 오히려 망가진다.

| 구분 | category | username | 건수(2026-07 기준) |
|------|----------|----------|--------------------|
| **공공데이터** | `gov` `edu` `park` `utility` `landmark` `culture` `religious` `medical` `welfare` `sport` `toilet` | 기관 도메인 (`GOV.KR`, `EDU.GO.KR`, `SEOUL.GO.KR` 등) | 32,710 |
| **사용자 업로드** | `food` `cafe` `shop` 또는 **빈 문자열 `''`** | 계정명(`pdnom`, `sigorpd`) 또는 **장소명 그대로**(`우팡이쉼터`, `홍대정문` 등) | 101 |

두 기준(category / username)이 서로 교차 오염 없이 일치함을 검증 완료.
**`category = ANY(공공 11종)` 조건만으로 안전하게 분리된다.**

```sql
-- 안전한 대상 선택
WHERE category = ANY(ARRAY['gov','edu','park','utility','landmark','culture',
                           'religious','medical','welfare','sport','toilet'])
```

⚠️ 지하철·기차역·터미널·공항은 **`public_facilities` 테이블**로 완전히 분리되어 있어
사용자 데이터가 섞일 여지가 없다 (고도도 대부분 이미 입력됨).

### 일괄 갱신 절차 (대량 작업 시)
1. **백업 먼저.** `CREATE TABLE locations_altitude_backup_YYYYMMDD AS SELECT id, altitude, ... FROM locations;`
   (2026-07-28 백업본: `locations_altitude_backup_20260728`, 32,811건)
2. 대상 조회 → Open-Elevation 배치 호출 → **체크포인트 JSON에 중간 저장**
   (수만 건이면 수십 분 소요. 중단돼도 이어서 실행 가능하게 할 것)
3. 체크포인트 기준으로 UPDATE → 건수·분포 검증
4. 실기기 확인

#### ✅ 2026-07-28 실제 수행 기록
| 항목 | 결과 |
|------|------|
| 백업 | `locations_altitude_backup_20260728` (32,811건 전체) |
| 조회 | Open-Elevation 27,164건 전부 성공 (배치 100건, 504 오류 2회는 재시도로 복구) |
| 제외 | 음수 표고 58건(데이터 오류) |
| **UPDATE** | **27,106건 실행 → 실제 변경 26,733건** (나머지 373건은 해안·수면이라 조회값도 0m) |
| 검증 | 사용자 업로드 변경 **0건** / 기존 수기값 덮어쓰기 **0건** / 1950m 초과 이상치 **0건** |

갱신 후 카테고리별 평균 고도 — 지형과 부합함을 확인:
`park 176.6m` · `religious 183.3m`(산중 사찰) · `landmark 89.9m` ·
`sport 77.5m` · `culture 67.9m` · `medical 67.5m` · `edu 60.8m` · `gov 56.8m` · `utility 57.2m`

원복이 필요하면:
```sql
UPDATE locations l SET altitude = b.altitude
FROM locations_altitude_backup_20260728 b WHERE l.id = b.id;
```

### 기존 수기 입력값은 덮어쓰지 말 것
2026-07 이전 작업분 중 gov(90%)·medical(59%)·toilet(100%)·public_facilities는
**사람이 장소별로 추정해 넣은 값**이 이미 있다(5, 20, 40, 140, 200처럼 딱 떨어지는 숫자가 특징).
100건 표본 비교 결과 API와 중앙값 +4m 차이로 대체로 일치하지만, **15%는 50m 이상 벌어진다.**
차이가 큰 쪽은 대개 수기값이 더 정확하므로(예: 예당호 출렁다리 수기 40m vs API 135m),
**`altitude = 0 OR altitude IS NULL` 인 행만 채우고 기존 값은 보존한다.**

---

## 좌표 정밀도 보정 — 카카오 로컬 API (2026-07-29 정립)

### 문제
`locations` 좌표 중 **5,136건이 소수점 3자리 이하**로 뭉개져 있었다(2자리=약 1.1km 오차).
게다가 단순 반올림이 아니라 **읍·면 중심부 좌표를 대충 넣은 경우**가 많아 실제 오차가
7km를 넘기도 했다(예: `예산군 대흥면 행정복지센터` 7.3km). 고도를 고쳐도 오브젝트가
엉뚱한 곳에 뜨므로 별도 보정이 필요하다.

### 도구 선택 — 카카오 로컬 API 한 개로 통일
⚠️ `locations` 테이블에 **주소 컬럼이 없다.** 이름과 부정확한 좌표뿐이므로
"주소→좌표" 지오코더(VWorld 등)로는 해결 불가. **"이름으로 장소 검색"** 이 필요하다.

| 후보 | 결과 |
|------|------|
| Nominatim(OSM) | ❌ 한국 기관명 5건 전부 검색 실패 |
| Overpass(OSM) | ❌ 반경 검색 타임아웃 |
| **카카오 로컬 API** | ✅ 채택 — 장소검색·주소변환 둘 다 제공 |

```
키:    .env 의 KAKAO_REST_API_KEY (developers.kakao.com > 앱 > 앱 키 > REST API 키)
헤더:  Authorization: KakaoAK {키}
장소:  GET https://dapi.kakao.com/v2/local/search/keyword.json?query={이름}
주소:  GET https://dapi.kakao.com/v2/local/search/address.json?query={주소}
```
⚠️ **앱에서 [카카오맵] > [사용 설정] ON 필수.** 안 켜면 `disabled OPEN_MAP_AND_LOCAL service` 오류.
⚠️ **Windows 셸에서 curl 로 한글 쿼리 금지** — CP949로 깨져 0건 반환. Python `urllib`로 UTF-8 인코딩할 것.

### ⚠️ 매칭 규칙 — 그냥 1등 결과를 쓰면 안 된다
카카오 키워드 검색은 **유사어 매칭**이라 비슷하지만 다른 장소를 돌려준다. 실측 사례:

| 우리 이름 | 카카오 1등 | 판정 |
|---|---|---|
| 인천**가정중**학교 | 가정**여자중**학교 | ❌ |
| 구의**3동**행정복지센터 | 구의**2동**주민센터 | ❌ |
| **군포** 보건지소 | **군포시**보건소 | ❌ (지소≠보건소) |
| 영동고등학교 | 영동고등학교 | ❌ **163km 떨어진 동명 학교** |

그대로 반영하면 지금보다 나빠진다. **3중 검증**을 반드시 걸 것:

1. **이름 정규화 일치** — 공백 제거 + `행정복지센터|주민센터|면사무소|동사무소|읍사무소` 동의어 치환 후
   완전일치 또는 한쪽이 다른쪽으로 끝남(`서울서초중학교` ⊃ `서초중학교` 같은 접두 지역명 흡수)
2. **시·군·구 교차검증** — 이름에 `예산군` 등 지역 토큰이 있으면 카카오 결과 주소에도 있어야 함
   (동명이인 방어의 핵심)
3. **거리 상한** — 지역 토큰이 **없으면 5km**, 있으면 30km까지 허용
   (지역 검증이 통과했으면 원좌표가 많이 틀렸어도 안전)

동급 후보가 여럿이면 **채택하지 않고 보류**한다. 틀린 값을 넣느니 그대로 두는 게 낫다.

### ✅ 2026-07-29 수행 기록
| 항목 | 결과 |
|------|------|
| 백업 | `locations_coord_backup_20260729` (32,811건 전체) |
| 1차 패스 | 5,136건 조회 → 채택 2,725건(53%) / 미매칭 2,393 / 모호 18 |
| **1차 적용** | **2,725건 UPDATE** (이동 중앙값 1,137m, 최대 4,992m) |
| 검증 | 비공공(사용자) 좌표 변경 **0건** |
| 2차 패스 | 1차 미매칭 중 시·군·구 단서 보유 1,371건 재시도 → 채택 480건(35%) |
| **2차 적용** | **480건 UPDATE** (이동 중앙값 9,013m — 원좌표가 군 중심부로 뭉뚱그려져 있던 케이스) |
| **최종** | 저정밀 좌표 **5,136건 → 1,931건** (3,205건 보정 완료) |

⚠️ **2차 패스가 필요했던 이유**: 1차의 5km 거리제한이 정답을 버리고 있었다.
`예산군 대흥면 행정복지센터`는 카카오가 정확히 찾았는데도 원좌표가 7.3km 틀려 있어 제외됐다.
군 단위 일괄 등록분은 **면사무소 전체에 군청 좌표를 넣은 것으로 보이는 패턴**이 있어,
시·군·구가 교차검증되면 거리제한을 풀어야 한다.

원복:
```sql
UPDATE locations l SET latitude=b.latitude, longitude=b.longitude
FROM locations_coord_backup_20260729 b WHERE l.id=b.id;
```

### ✅ 중복 등록 정리 (2026-07-29 완료)
같은 장소가 이름만 다르게 두 번 등록돼 있었다(이름 정규화 동일 + 5km 이내 기준 **397쌍**).
서로 다른 시기·출처(`POLICE.GO.KR`/`GOV.KR`/`WIKIMEDIA`)로 넣으며 생긴 것으로,
AR에서 같은 건물에 오브젝트가 2개 떴다.
- `종로경찰서`(878) ↔ `서울종로경찰서`(1855) — 208m
- `예산경찰서`(257) ↔ `충남 예산경찰서`(9985) — 10m
- `대흥면행정복지센터`(671) ↔ `예산군 대흥면 행정복지센터`(4163) — 좌표보정 후 5m로 겹침

**처리 원칙** — 유지할 쪽 선정 순서: ①좌표 정밀도 높음 ②사진 있음 ③고도 있음 ④id 작음(선등록).
⚠️ **삭제 전 반드시 사용자 활동 확인.** 댓글·좋아요가 붙은 행은 삭제 목록에서 제외할 것
(2026-07-29 작업분은 댓글·좋아요 0건이라 전량 삭제 가능했음).
백업 `locations_dup_deleted_20260729`(397건, 전체 컬럼) → 삭제는 위 "삭제 시 FK 순서" 준수.

---

## 공중화장실 데이터 (2026-07-29 구축)

### 원본 — API 없음, CSV 수동 다운로드만 가능
[전국공중화장실표준데이터](https://www.data.go.kr/data/15012892/standard.do) (행정안전부)
- **OpenAPI 미제공.** CSV 파일 배포만 하며, 인증키 자체가 필요 없다.
- ⚠️ **2025년 2월부터 위도·경도 컬럼이 제거**됐다. 주소만 있으므로 지오코딩 필수.
- 다운로드: data.go.kr 로그인 → 데이터셋 페이지 → 다운로드 버튼 클릭
  (`file.localdata.go.kr` 로 이동. **주소창 직접 입력은 403** — Referer 검사)
- **자동화는 권하지 않음.** `data-download-url` 속성 + JS 세션 기반이라 직접 URL 후보들이 모두
  302/500으로 막힌다. 억지로 세션을 흉내 낼 수는 있으나 사이트 개편 시 조용히 깨진다.
  화장실 위치는 자주 바뀌지 않으므로 **6개월~1년에 한 번 수동 다운로드**로 충분하다.

원본 규모: 53,547건 / 34개 컬럼 / **CP949 인코딩**(UTF-8 아님, 읽을 때 지정 필수).
주소는 100% 존재(도로명 48,171 + 지번 38,848, 최소 하나는 전부 보유).

### 구축 절차
1. CSV에서 대상 지역 필터 → `소재지도로명주소`(없으면 `소재지지번주소`)
2. **카카오 주소검색**(`search/address.json`)으로 좌표 변환
3. **Open-Elevation**으로 고도 조회 (음수는 0으로 클램프)
4. 기존 toilet 행과 **50m 이내 + 이름 유사** 이면 중복으로 스킵
5. INSERT — 아래 고정값 사용

```python
username='DATA.GO.KR', color='purple', category='toilet', status='approved',
folder='uploads/_shared_toilet',                       # 공용 폴더 (아이콘 1개 공유)
main_photo='uploads/_shared_toilet/main.jpg',
sub_photos='["uploads/_shared_toilet/sub_01.jpg"]',
model_type='cube', model_scale=1.0,
pet_friendly=False, separate_restroom=False,
id=MAX(id)+1                                            # 시퀀스 없음 — 명시 필수
```

### ✅ 수행 기록 (2026-07-29 전국 완료)
| 범위 | CSV 대상 | 좌표변환 성공 | INSERT |
|------|---------|--------------|--------|
| 예산군 | 84 | 84 (100%) | 84 |
| 충청남도 | 2,640 | 2,395 (91%) | 2,395 |
| **전국 나머지** | 50,754 | 49,478 (97.5%) | 49,477 |
| **누적 toilet** | | | **51,994건** |

- 전국 지오코딩 소요 **약 95분** (건당 ~0.11s). 카카오 API 한도 초과나 429는 발생하지 않음.
- 실패 1,276건(2.5%)은 주소가 불완전하거나(`신방쉼터A 화장실` 등) 카카오가 못 찾은 경우 — 스킵.
- 검증: 한반도 범위 밖 좌표 **0건**(기존 해외 화장실 8건은 의도된 데이터), 고도 이상치 0건,
  전량 `color=purple`/`model=cube` 일관, 사용자 업로드 101건 무변경.

⚠️ **DB 구성이 바뀌었다** — 전체 84,370건 중 화장실이 **62%**. 앱은 반경 내 가까운 순으로
16~20개만 스폰하므로 성능 문제는 없으나, **도심에서는 화면 오브젝트 상당수가 화장실**이 된다.
부담되면 ①toilet 토글 기본 꺼짐 ②지역별 솎아내기로 조정할 것.
이번 작업분만 되돌리려면 `WHERE category='toilet' AND username='DATA.GO.KR'` (51,959건).

#### 대량 작업 시 스크립트 요건 (5만 건 규모에서 실증)
- **체크포인트 필수** — 1,000건마다 JSON 저장, 재실행 시 이어서. 95분 작업이 중단돼도 손실 0.
- **429 백오프** — HTTPError 429면 20초 대기 후 재시도.
- **중복검사는 격자 인덱스로** — 5만 × 2.5천 전수 비교는 너무 느리다.
  좌표를 소수점 3자리로 반올림해 셀 키를 만들고 인접 9칸만 비교할 것.
- **INSERT는 2,000건마다 커밋** — 한 번에 몰면 트랜잭션이 길어진다.

### ⚠️ Windows 실행 함정
- **CSV는 CP949** — `open(path, encoding='cp949')`. UTF-8로 읽으면 깨진다.
- **cmd.exe에서 `set VAR=%CD% && cmd` 금지** — `%CD%`와 `&&` 사이 공백까지 값에 포함되어
  경로가 `scratchpad \file` 처럼 깨진다. 스크립트는 `Path(__file__).parent` 로 자기 위치를
  스스로 찾게 만들고, 실행 플래그는 `--go` 같은 인자로 받을 것.
- **한글 쿼리를 curl로 보내지 말 것** — CP949로 깨져 API가 0건을 반환한다. Python `urllib` 사용.

