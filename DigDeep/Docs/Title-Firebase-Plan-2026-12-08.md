# 타이틀 UI 및 Firebase 후속 계획 — 2026-12-08

## 사용자 확정 범위
- 이번에는 타이틀 UI를 먼저 제작하고 로그인 연결은 다음 작업에서 한다.
- 타이틀은 전용 배경 이미지가 먼저 보이고 게임 로고가 튀어나오는 애니메이션을 사용한다.
- 다음 서버 저장은 최고 기록만이 아니라 성장 데이터 전체를 대상으로 한다.
- 빌드·배포·푸시는 이번 범위에 포함하지 않는다. 기존 공개 버전과 빌드 진입 씬은 유지한다.

## 10강 PPT 분석
원본: C:/Users/USER/Downloads/네트워크프로그래밍_10강.pptx (32장).
- 2·31장: 과제는 게스트 로그인, 재접속 후 같은 손님 번호, 최고 점수 RTDB 저장, Cloudflare 배포 주소, Firebase 데이터 탭 캡처다. 계정 로그인이나 전체 성장 서버 저장은 과제 예제보다 넓은 디그딥 추가 범위다.
- 6~9·21~24장: UnityWebRequest REST로 익명 가입한다. uid/idToken을 세션에서 공유하고 refreshToken을 PlayerPrefs에 저장한다. 화면에는 손님+uid 앞6자만 표시한다. Google 로그인은 개념 설명이며 이번 실습 구현 범위에 없다.
- 13·23장: 새 접속에서 버튼을 눌러 로그인한다. 자동 로그인은 강의 범위에서 제외한다. 로그아웃은 세션만 비우고 refreshToken을 남겨 다시 같은 손님으로 들어간다.
- 10~16·25~28장: scores/{uid}에 name/score를 기록한다. 공개 읽기와 본인 쓰기 규칙을 사용한다. 서버 최고값을 읽어 낮은 값으로 덮어쓰지 않는다. 요청 중 중복 저장을 막고 실패해도 게임은 계속한다.
- 29~31장: 새로고침 후 같은 uid, 별도 시크릿 창에서 다른 uid, 실제 서버 저장과 배포본을 확인한다.

## 현재 코드와의 차이
- AdStats에 REST 익명 가입·refreshToken 보존·토큰 재발급이 이미 있다. 구매와 광고가 이 계정을 공유한다.
- 현재는 게임 시작 시 백그라운드 자동 인증이다. 새 타이틀의 수동 버튼과 연결할 때 이중 인증 없이 공통 서비스로 분리해야 한다.
- 현재 성장 저장은 ProgressData v9 로컬이고 서버는 광고/구매/시간용이다. 최고 기록용 scores 경로와 전체 성장용 비공개 저장 경로는 아직 없다.
- GameManager가 채굴 씬마다 AdStats를 생성한다. 후속 작업에서는 씬 이동에도 유지되는 계정 서비스, 인증 후 데이터 로드, 채굴 진입 순서를 정리한다.
- WebScenes()가 DigDeep을 선두로 고정한다. 후속 로그인 완료 시 EditorBuildSettings와 빌드 메서드를 함께 바꿔 타이틀부터 시작시켜야 한다.
- 강의 예제의 일시적인 통신 실패에도 refreshToken을 지우는 처리는 그대로 사용하지 않는다. 연결 실패와 영구 무효 토큰을 구분해 기존 게스트 및 구매 기록 연결을 보존한다.
- scores 규칙은 기존 adstats/wallets/purchases/clocks 규칙에 병합한다. 강의의 빈 새 프로젝트용 규칙으로 전체를 교체하지 않는다.
- 단순 GET→PUT 비교의 동시 쓰기 및 busy 중 최신 기록 누락을 막기 위해 기존 ETag 방식과 최신 대기 저장을 재사용한다.

## 다음 작업의 전체 성장 서버 저장
확정된 범위는 돈·광물·에너지·소유 곡괭이/장비·강화·최고 깊이·검·스크롤·선택 아이템·현재 적·구역 처치·도감·보상·토템·튜토리얼 등 기존 성장 정보다. 기존 구매/광고 진행·호환 기록도 보존한다. 기존 규칙의 현재 채굴 땅·위치·현재 판 내구도는 재접속 시 새 판 상태로 유지한다.

아래는 구현 전 설계안이며 이번에 연결하지 않았다.
- players/{uid}/progress를 본인만 읽고 쓰도록 하고 버전·리비전·서버 저장 시각을 함께 관리한다. refreshToken/idToken은 성장 JSON이나 공개 점수에 넣지 않는다.
- 기존 로컬 성장은 처음 한 번 같은 기존 게스트 UID로 이전한다. 서버 기록이 있으면 복원/충돌 기준에 따라 선택한다. 돈이나 광물은 두 저장의 최대값·합계로 임의 병합하지 않는다.
- 매 타격마다 HTTP 요청을 보내지 않고 변경을 모아 저장한다. 거래·강화·보상·판 종료 등 중요한 지점은 빠르게 반영하고 오프라인 대기 저장은 로컬에 남겨 다음 접속에서 재시도한다.
- 타이틀에서 인증 → 성장 불러오기 → 기존 채굴 대기 화면 순서다. 처음 접속과 기존 기록 복원을 구분한다.
- 전체 데이터 초기화와 미전송 데이터 충돌, 서버 성장 초기화, 영구 구매 기록 보존을 함께 처리해야 한다.
- 과제의 score는 최고 깊이(M)를 사용하는 안을 권장한다. 전체 성장과 분리해 공개할 정보만 scores에 둔다. 다른 성장 값은 공개하지 않는다.
- 게스트는 같은 브라우저의 갱신 토큰으로 계정을 유지한다. 서버에 저장해도 다른 기기의 같은 사람 인증 수단이 생기는 것은 아니다. 기기 간 복구는 별도 계정 연결이 필요하다.

공식 참고: https://firebase.google.com/docs/reference/rest/auth , https://firebase.google.com/docs/database/security .

## 이번 타이틀 UI
- 씬: Assets/DigDeep/Scenes/Title.unity . Unity에서 이 씬을 열고 Play하면 연출을 확인한다.
- 코드: TitleScreen.cs, 편집기 생성/검사: TitleScreenSetup.cs . 메뉴 DigDeep/Preview title UI (no login or build).
- 배경 0~0.16초, 로고 0.2~0.88초(0.52→1.12→0.98→1배), 로그인 영역 0.87~1.2초. 배율은 마지막에 1로 고정된다. Time.unscaledTime을 사용하며 움직임을 계속 반복하지 않는다.
- 새 광산 배경과 편집 가능한 DIGDEEP 로고, 부제, 게스트 로그인 버튼, 상태 영역, 버전 표기다. 기존 JournalUi 공방 색과 NeoDunggeunmoPro 글꼴을 공유한다.
- 상태 UI는 Preview/Ready/SigningIn/LoadingProgress/Error를 준비했다. Preview는 실제 인증을 호출하지 않는다. 후속 서비스가 GuestLoginRequested를 구독하고 Ready로 전환해야 버튼이 작동한다.
- 입력 모듈은 유니티 Input System UI를 사용한다. 인증·광고·결제·성장 저장 컴포넌트는 타이틀에 붙이지 않았다.
- 배경은 TitleBackground.png 한 장이다. 가져오기 최대1024, Point, mipmap 없음, Read/Write 꺼짐, 불필요한 알파 없음. 애니메이션은 CanvasGroup과 로고 Transform을 바꿔 처리한다.
- 검사14개 통과: 이미지/글꼴 참조, 실제 인증 미호출, 배경 우선, 로고 확대/정착, 연타 차단, 상태별 글자 높이, 오류 후 재시도 상태, Safe Area, 기존 빌드 씬 유지. 390×844·360×800·1366×900·844×390 캡처를 확인했다.
- 결과: Logs/TitleUI/03-title-ready.png, Logs/TitleUI/Title-Intro.gif, Logs/TitleUI/checks.txt . 생성 GIF는 유니티에서 렌더한 연출 프레임을 합친 미리보기다.

## 이미지 제작 기록
기본 내장 image_gen 모드를 사용했다. 원본은 .codex/generated_images/01a0fba2-e26d-7db3-bdc9-7bbee901e59a/exec-b08c64e3-fbfd-4b43-9f52-dcbd461d0e0b.png, 프로젝트 적용본은 Assets/DigDeep/Art/TitleBackground.png다. 기존 아트를 덮어쓰거나 교체하지 않았다.

최종 생성 프롬프트:
> Use case: stylized-concept. Asset type: portrait background illustration for the mobile pixel-art mining game DIGDEEP, approximately 9:16 vertical composition. Create ONLY the background artwork, absolutely no text, no letters, no logo, no buttons, no interface, no watermarks. A charming compact indie pixel-art underground mine interior made from clearly readable square gray stone blocks and sparse embedded angular ore chunks, a wooden mine entrance/support frame and two warm amber lanterns. Deep dark teal/charcoal shadow in the center, earth and gray stone at the edges; restrained cream, amber and teal accents matching an indie workshop journal UI. Main recognizable mine illustration occupies the middle portion (roughly 35% to 68% of height), looking into a short stone mining tunnel with a few simple blocky steps going downward. Leave the TOP THIRD calm dark teal with very little texture so a large animated game logo can be layered over it later. Leave the BOTTOM QUARTER calm dark teal with very little texture for an actual login button to be layered by Unity. Clear chunky pixels, crisp geometric edges, coherent pixel scale, warm adventurous mood, professional game background, tidy composition, no character, no equipment floating in foreground, no busy particles, no smooth photorealistic rendering. Art should feel welcoming and simple like a small pixel mining game, rather than a realistic cavern.
