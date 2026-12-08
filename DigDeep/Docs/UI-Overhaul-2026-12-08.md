# 전체 UI 개편 — 2026-12-08

## 적용
- 전체 화면을 작업일지와 공방 스타일로 통일했다. 정보는 밝은 종이 바탕과 짙은 글자, 이동 버튼은 어두운 공방 프레임, 실행 버튼은 황금색을 사용한다.
- 제목·버튼·수량은 NeoDunggeunmoPro, 본문은 기존 Noto Sans KR의 굵은 글씨로 구분했다. 선택·부족·사용 불가·누름 상태를 따로 표시한다.
- 채굴 HUD, Dig!!, 상점·인벤·제련, 장비 선택·재료 확인, 결과·초기화·광고, 튜토리얼, 시험 결제, 대장간·아이템·상점, 지도·전투·도감을 함께 적용했다.
- 인벤은 2열 카드로 이름·큰 이미지·수량을 분리한다. 목록은 세로 스크롤하며 에너지와 뒤로가기는 고정한다. 판매는 이름·보유 수량·개당 가격을 분리하고 수량·판매·뒤로가기를 고정한다. 미확인 광물 숨김과 발견 이력은 유지한다.
- 기존 주요 버튼 터치 범위와 튜토리얼 초점 연동을 유지했다. 메뉴 뒤로가기만 370×44로 넓히고 튜토리얼의 해당 초점도 맞췄다.
- 대장간 비용은 돈·에너지 아이콘과 숫자를 별도로 표시한다. 성공·유지·손상·파괴는 네 카드로 유지하며 지도는 몬스터 수를 노출하지 않는다.
- 수치·가격·드롭·확률·저장 형식9·구매 처리·광고 정책은 변경하지 않는다.

## 구현·리소스
- JournalUi가 색과 글꼴, JournalImage가 종이·슬롯·버튼 메시, JournalIcon이 픽셀 아이콘을 공유한다. 기본 UI 재질로 그리며 새 프레임마다 이미지나 오브젝트를 만들지 않는다.
- 큰 화면 배경과 광물·장비·몬스터·스크롤·돈·에너지 아트는 기존 것을 사용한다.
- 참조를 제거하고 사용하지 않는 MenuButtons.png, DigButton.png, ForgeFrame.png 및 메타를 삭제했다. 사용하지 않는 ForgeUiStyle도 제거했다.
- NeoDunggeunmoPro v1.020은 SIL OFL1.1로 사용한다. 원본: https://github.com/neodgm/neodgm-pro/releases/tag/v1.020 . 라이선스: Assets/DigDeep/Fonts/NeoDunggeunmoPro-OFL.txt . 제목 글꼴은 Resources/DigDeep/JournalTitle.ttf다.
- 참조 스타일: Moonlighter의 장부·상품 카드, Dave the Diver의 정보 우선순위, https://deadrevolver.itch.io/pixel-ui-hud-pack 의 절제된 픽셀 테두리. 유료 UI 에셋 이미지를 가져오지 않고 자체 메시로 구현했다.

## 검증
- JournalUiChecks는 독립 Verification 저장을 사용하며 22개 화면의 글자 높이, 2열 인벤, 스크롤, 주요 터치 영역, 비용 필드, 지도 정보 노출을 검사한다. 텍스트 높이 초과가 있으면 실패한다.
- 채굴 규칙55, 장비141, 컴퓨터102, 5라인67, 대장간 밸런스149·흐름101·연출200, 시험 결제36, UI·기록44, 새 UI9개 및 광고 시나리오를 통과했다. 기존 단일 정보 텍스트 검사는 새로 분리한 광물 비율 필드를 확인하도록 수정했다.
- 에디터: Logs/JournalUi-Regression.log, Logs/JournalUi-Regression-Remaining.log, Logs/JournalUI/ . 화면: Logs/MiningUpgrade/journal-*.png, Logs/ForgeFramework/journal-*.png .
- 웹 공개 검증: Builds/CloudflareVerification/JournalUI-2026-12-08/verification.json 및 화면. 별도 임시 브라우저 문맥에서만 합성 성장 데이터를 사용한다. 사용자 브라우저 저장은 건드리지 않는다.

## 배포·푸시
- WebGL 성공 시 기존 CloudflareBuildHook → Deploy-Cloudflare.py 자동 배포를 사용한다. 릴리스 태그: journal-ui-overhaul-2026-12-08 .
- 게임: https://digdeep-game.sangbeen0912.workers.dev/ . QR은 기존 Cloudflare QR과 같다.
- 사용자가 이번 커밋 제목을 `[Chore] UI 전체 개편`으로 승인했다. 이후 다른 작업의 푸시 이름 확인 규칙은 유지한다.

- 공개 렌더 점검에서 수량 감소 기호의 글꼴 누락을 발견해 ASCII 하이픈으로 교체하고 글리프 검사를 추가했다.

- 최종 WebGL 자동 배포: 2026-12-08 20:17 KST. 최종 공개 스모크는 Builds/CloudflareVerification/JournalUI-Final-2026-12-08/verification.json에 기록했다. 수량 +/− 후 정확히 1개 판매·변환과 재접속 저장, PC·모바일 렌더를 확인했으며 브라우저 오류·HTTP 실패는 0건이다.
