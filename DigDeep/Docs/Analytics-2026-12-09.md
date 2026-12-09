# 기록 수집과 지표 확인 (2026-12-09)

## 사용자 확정 범위

14강의 제공 DummyAnalytics 모듈을 바탕으로 접속·채굴·광고·보상·시험 결제·지출·튜토리얼·검 강화·사냥·보스·토템 이벤트를 수집한다. 게임 보상과 가격·난이도를 변경하지 않는다. 사용자는 제작 후 WebGL 빌드, Cloudflare 최신 배포, `[Feat] 기록 수집 및 지표 확인 기능 추가` 제목의 커밋·푸시를 요청했다.

## 사용 방법

1. 공개 게임 https://digdeep-game.sangbeen0912.workers.dev/ 에서 게스트 로그인 후 플레이한다.
2. Firebase 콘솔 → Realtime Database → 데이터 → `events` 노드 → JSON 내보내기. 전체 데이터베이스 내보내기도 지원한다. 일반 게임 계정은 다른 사람의 이벤트를 읽을 수 없다.
3. https://digdeep-game.sangbeen0912.workers.dev/analytics/ 에서 내보낸 JSON을 선택한다. 기록 구분과 한국 시간 기준 시작·종료일을 선택한다.
4. 로컬에서는 Tools/Analytics/지표 보기.html을 같은 폴더의 metrics.js와 함께 연다. 분석 중 네트워크 요청은 없고, 선택한 파일은 브라우저 안에서만 계산한다.
5. Tools/Analytics/sample_digdeep.json은 합성 예제다. ‘개발·테스트’를 선택한다. 원래 강의 샘플 sample_events.json은 ‘강의 예시·구형 기록’을 선택한다. 실제 이용자나 매출 자료가 아니다.

## 모듈과 이벤트

Assets/DigDeep/Scripts/DummyAnalytics.cs는 제공 모듈의 Init/Log 호출과 events/{uid} JSON 구조를 유지하며 내구성 있는 전송을 추가한 수정본이다. 원본 코드·설명·규칙·HTML은 Tools/Analytics/Provided에 보존했다. 코드 원본은 Unity 중복 컴파일을 막기 위해 .cs.txt로 보존한다.

TitleLoginController에서 인증과 성장 복원을 마친 뒤 초기화한다. 동일 사용자로 다시 Init해도 접속 이벤트를 늘리지 않으며, 로그아웃은 세션만 종료한다. 이후 로그인은 새 세션을 만들고 미전송 기록을 이어서 보낸다. first는 해당 계정·브라우저·환경에서 추적 기능을 처음 시작했는지에 대한 값이다. 게임 설치일이나 계정 생성일은 아니다.

| 이벤트 | 발생 기준 | 주요 값 |
|---|---|---|
| session_start | 로그인·성장 복원 완료, 접속당1회 | first |
| game_start | Ready에서 Dig!!로 실제 전환 | run |
| game_over | 결과 진입, 판당1회 | score=이번 판 M, reason=exhausted/regroup, run |
| reward_offer | 결과에서 보상 선택이 실제 가능해진 첫 시점 | source=ad/pass, run |
| reward_select | 가능한 보상 버튼을 실제 선택 | source, run |
| ad_show | DummyAds.Displayed 실제 노출 알림 | kind=interstitial/rewarded, run |
| ad_reward | 보상 광고 완료 후 광물 추가 지급 성공 | reward=minerals_1_5, run |
| reward_claim | 광물 보너스 지급 성공 | source=ad/pass, run |
| purchase | 구매 결과 처리 시점 | product, state, transaction, amount, currency=KRW, is_test_purchase=true |
| coin_spend | 성공한 곡괭이 구매/강화·스크롤 구매·검 강화 | amount, where, 선택적으로 item |
| tutorial_step | 새 튜토리얼 단계 완료·로컬 저장 성공 | area=controls/menus/switch, step |
| forge_enhance | 강화 결과 저장 성공 | before, after, outcome, energy_tenths, protected |
| hunt_enter | 해금된 구역 선택·저장 성공 | stage |
| hunt_result | 공격 결과 저장 성공 | stage, monster, success, sword_level, boss |
| boss_kill | 보스 처치 저장 성공 | stage, monster |
| totem_claim | 도감 최초 보상으로 토템 실제 수령 | totem, monster |

구매는 UI 갱신 알림 Changed에 연결하지 않는다. 취소·시험 실패에도 상품 정보와 거래 식별자를 남긴다. 대기→성공은 같은 거래의 서로 다른 상태이며 성공/대기는 로컬 중복 기록 방지 목록을 사용한다. 기존 구매 이력 복원을 새로운 구매로 세지 않는다. 마지막 네트워크 응답을 받기 전에 탭을 닫아 결과 콜백 자체가 실행되지 않은 구매는 추적 이벤트가 누락될 수 있다. 서버 영수증과 비교하는 운영용 결제 감사 시스템은 아니다.

## 전송과 분리

- 필수 필드: name, session, time, event_id, seq, environment, version. 매개변수는 최상위 필드이며 기존 강의 HTML에서도 기본 이벤트를 읽을 수 있다.
- FirebaseSession.Request를 사용해 최신 인증과 토큰 갱신을 공유한다. 분석 기록에는 토큰·이메일·이름이나 전체 성장 payload를 넣지 않는다.
- 일반 릴리스는 production, 에디터 또는 Development Build는 development다. 일반 플레이 화면은 기본적으로 production만 집계한다. 정식 릴리스 자체의 브라우저 동작 검사는 production으로 기록되므로 테스트 기간/계정을 구분해서 해석해야 한다.
- 계정·DB 호스트·환경별 PlayerPrefs outbox에 먼저 저장한다. 인증 정보는 outbox에 넣지 않는다. 검사는 .Verification 키만 사용한다.
- event_id를 고정한 PUT과 추가 전용 규칙을 사용한다. 응답 유실 후 GET으로 같은 이벤트가 이미 있는지 확인해 중복 추가를 막는다. 실패하면5초 뒤 재시도하고 성공 후 다음 이벤트는0.2초 간격으로 처리한다.
- 같은 세션의 seq는 수신 시각이 뒤섞인 경우 진행 순서 계산에 사용한다. time은 Firebase 서버 수신 시각이며 오프라인 행동의 실제 발생 시각을 뜻하지 않는다.
- 미전송 큐는512건이다. 큐가 가득 차거나 로컬 저장이 실패하면 새 분석 이벤트를 기록하지 않고 경고한다. 게임 플레이와 재화 지급은 계속된다. 탭 종료 시의 실행 자체는 보장할 수 없다.
- rules에는 events만 추가하여 기존 clocks/wallets/purchases/adstats/players/scores를 유지했다. 본인 읽기와 신규 이벤트 추가만 허용하며 수정·삭제, 임의 시각·다른 계정 접근을 거절한다. 콘솔 소유자의 관리 권한은 별개다.

## 지표 정의

- DAU는 해당 한국 날짜에 이벤트가 있는 고유 UID, 세션은 session_start의 고유 UID/세션 수다.
- 재방문은 선택 기간에2일 이상 활동한 사용자 비율이다. D1/D7 리텐션이 아니다.
- 채굴 종료 수와 시작 수를 단순히 나눠 이탈률로 단정하지 않는다. 재정비도 정상 종료이며 진행 중인 판·탭 종료·전송 누락이 있을 수 있다.
- 보상 선택률은 reward_offer가 있는 고유 UID/run 중 reward_select가 있는 판의 비율이다. 보상 지급 판 수는 reward_claim으로 별도 표시한다. 쿨타임과 대상 광물 없음 등으로 선택할 수 없었던 판은 분모에서 제외한다.
- 광고 완료율은 ad_reward/ad_show(kind=rewarded)다. 광고 생략 상품은 reward_claim(source=pass)로만 집계한다.
- 시험 구매 전환율은 Success 고유 사용자/전체 사용자다. 시험 구매 금액은 거래 번호별 Success를 한 번만 합산하고 실제 매출로 표시하지 않는다. 금액 정보가 없는 강의 예시는 임의 가격으로 추정하지 않는다.
- 성장 퍼널은 접속→채굴→강화→보스 순서를 지킨 고유 사용자만 센다. 광고→구매 퍼널은 별도 경로다. 광고를 보지 않고 구매한 사용자는 전체 구매 전환율에는 포함되고 광고 경로에는 포함되지 않는다.
- 날짜는 Asia/Seoul 고정(UTC+9), 분모가0이면 —로 표시한다. JSON은 DOM textContent로 표시해 파일에 포함된 HTML이 실행되지 않는다.

## 검증·배포

- AnalyticsChecks25개: 최초/동일/재로그인 세션, outbox 복원, 응답 유실, 로그아웃 전송 차단, 구매 중복 방지, 채굴 시작/재정비/소진, 취소/실패, 강화 저장 실패와 실제 지출, 보스·토템1회.
- 지표 계산22개: 한국 자정, 환경/기간 필터, 순서가 잘못된 퍼널 제외, 재전송 순서, 광고 생략 분리, 대기/실패와 중복 거래 금액 제외, 형식 오류, UID 경로 우선, 강의 원본 샘플 호환.
- Firebase 실서버16개: 별도 손님의 추가·읽기, 수정/삭제 거절, 응답 유실 재조회, 전체/타 계정 접근 거절, 형식·시각·환경 검증, 기존 시각/구매 접근 유지.
- 기존 구매36·채굴55·대장간193·화산389 및 광고 시나리오 회귀 통과. -digdeep-revision-test로 일반 성장·계정을 분리했다.
- WebGL 빌드·CloudflareBuildHook 자동 배포 성공. 공개 게임에서 별도 새 손님으로 로그인→채굴 시작→탭 채굴→재정비→준비 복귀를 확인했고 이벤트5건의 서버 전송 완료 로그를 확인했다.
- 공개 지표 화면에서 예제27건을 불러와 사용자2명·세션3개·평균10M·재방문50%·보상 광고 완료100%·광고 생략1회 결과를 확인했다. 390×844 모바일 표시와 가로 넘침 없음을 확인했다. 예제 수치는 실제 실적이 아니다.
- Logs/AnalyticsChecks.log, Logs/AnalyticsServerChecks.json, Logs/AnalyticsWebBuild.log, Builds/CloudflareDeployment.json을 참고한다. 빌드마다 /analytics/에 화면·계산 스크립트·합성 예제를 함께 복사하며 실제 이벤트 JSON은 공개 배포하지 않는다.
