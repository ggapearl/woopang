# AGENTS.md — 이 저장소를 처음 여는 AI 에이전트용 (2026-11-23)

WOOPANG(우팡) — Unity 6 AR 소셜 앱 + `server/`(Flask) 서버 + 휴대폰 웹앱(`apps/`). 운영자는 한국어 사용자(대표님)이고 **설명·보고는 모두 한글**로 한다.

1. **루트 `CLAUDE.md` 를 먼저 읽는다**(짧다). 어느 AI 든 규칙은 이 파일이 기준이다 — 파일 이름이 CLAUDE 일 뿐 Claude 전용이 아니다.
2. 할 일이 정해지면 **`docs/claude/INDEX.md`** 에서 그 일의 문서 **하나만** 더 읽는다(작업 → 문서 표). 나머지 문서는 읽지 않는다.
3. 절대 어기지 말 것: 시크릿(`.env`) 실값을 코드·문서·커밋에 쓰지 않는다 · 프로세스는 포트 PID 단위로만 죽인다 · 기존에 잘 되는 코드는 삭제 전에 먼저 제안한다 · 커밋·푸시는 요청받았을 때만 · `server/voice` 는 비공개 저장소라 공개 저장소에 올리지 않는다.
4. 폴더 한눈에: `Assets/`(Unity) · `server/`(서버, git 미추적) · `apps/`(iOS·안드로이드 포장지·휴대폰 웹) · `docs/claude/`(작업별 상세 문서) · `docs/archive/`(옛 문서 — 읽지 않음).
5. `.claude/rules/*.md`, `.claude/agents/*.md` 는 Claude Code 전용 장치다. 다른 에이전트는 무시해도 되지만, 안의 내용(해당 폴더를 만질 때 읽을 문서)은 `docs/claude/INDEX.md` 와 같다.
