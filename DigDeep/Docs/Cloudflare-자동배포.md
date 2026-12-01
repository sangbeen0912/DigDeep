# 디그딥 Cloudflare 자동 배포

공개 게임: https://digdeep-game.sangbeen0912.workers.dev/

GitHub 저장소: https://github.com/sangbeen0912/DigDeep

QR: Builds/DigDeep-Cloudflare-QR.png. QR 생성 후 디코딩하여 공개 주소와의 일치를 확인했다.

## 빌드만 하면 최신 버전 반영

이 프로젝트에서 WebGL 빌드가 성공하면 CloudflareBuildHook의 후처리가 공식 Wrangler 도구로 Cloudflare Workers Static Assets에 배포한다. Git 커밋·푸시나 대시보드의 파일 수동 업로드가 필요하지 않다. Cloudflare Pages의 Git 연동 방식과는 다르며, 빌드를 시작하는 PC가 업로드까지 자동 처리한다.

1. Unity의 DigDeep > Build mobile web 또는 일반 WebGL Build를 실행한다.
2. 빌드 전 Gzip·Decompression Fallback·해시 파일명을 설정하여 Cloudflare의 파일당25MiB 제한을 맞춘다.
3. 빌드가 성공한 뒤 출력 폴더를 자동 업로드한다. 출력 위치를 바꾼 일반 WebGL 빌드도 보고서의 실제 위치를 사용한다.
4. Console의 DIGDEEP_WEB_BUILD_AND_AUTOMATIC_CLOUDFLARE_DEPLOY_SUCCESS를 확인한다. 같은 주소와 QR로 최신 버전을 연다.

기본 자동 배포 결과는 Builds/CloudflareDeployment.json과 Builds/CloudflareDeployment/deploy.log에 기록한다. 생성한 인증·설정은 게임 파일이나 저장소에 넣지 않는다. 자격 증명은 사용자가 승인한 Wrangler의 개인 프로필에 보관한다. 빌드/배포가 실패하면 성공으로 표시하지 않고 기존 공개 버전을 유지한다.

## 새 PC에서 준비할 것

- 프로젝트에 맞는 Unity6000.3.23f1과 Web Build Support, Python3, Node.js와 pnpm이 필요하다.
- Wrangler 버전은4.170.0으로 고정한다. 최초 한 번 `pnpm dlx wrangler@4.170.0 login --scopes account:read user:read workers_scripts:write`로 소유 계정에 로그인한다.
- Python과 pnpm을 찾지 못하면 DIGDEEP_PYTHON / DIGDEEP_PNPM 환경 변수로 실행 파일 경로를 지정한다. 이 PC에서는 이미 연결을 마쳤다.
- 토큰이 만료되거나 연결을 취소했다면 다시 로그인해야 한다. 결제나 별도 도메인은 설정하지 않았다.

## 저장과 주소 변경

Cloudflare는 웹 빌드 파일을 제공한다. 플레이어의 돈·장비·검·도감 기록은 기존처럼 브라우저에 자동 저장하며 서버 계정 동기화 기능은 아니다. 재배포해도 같은 Cloudflare 주소에서는 성장 기록을 유지한다.

기존 GitHub Pages와 새 Cloudflare 주소는 서로 다른 사이트이므로 저장을 자동으로 옮기지 않는다. 기존 사이트의 기록을 삭제하거나 초기화하지 않았다. 이전 QR은 기존 GitHub Pages로 연결되므로 이번부터 새 Cloudflare QR을 사용한다.

## 확인 기록

- 실제 유니티 빌드 후 별도 수동 업로드 명령 없이 자동 배포 성공: Logs/CloudflareVerifiedBuild-2026-12-02.log.
- 공개 release.json과 Builds/CloudflareDeployment.json 비교, 공개 PC/모바일 터치 에뮬레이션 검증: Builds/CloudflareVerification/Forge-2026-12-02/.
- 실제 휴대폰 실기기 검사는 별도다. 발표 자료의 모바일 캡처는 터치 에뮬레이션이다.

저장소에서 받을 QR: [Cloudflare QR](Images/DigDeep-Cloudflare-QR.png). 배포 시 로더 URL에 릴리스 식별자를 추가하고 게임 파일은 재검증하도록 제공하여 실패 응답이나 오래된 로더의 캐시 재사용을 방지한다.

웹 화면과 release.json을 같은 Worker 버전으로 제공한다. 압축된 Unity 파일은 올바른 Gzip 및 JavaScript/Wasm 형식으로 전달하며 중복 압축하지 않는다. 원본 빌드와 공개 파일의 압축 해제 내용을 비교해 일치를 확인했다. 이 처리는 다음 빌드에도 자동 적용된다.

최종 공개 검증: 최신 release.json 일치, PC와 모바일 터치 에뮬레이션의 채굴·스크롤 구매·강화·지도·보스·토템·새 최초 보상·재접속 저장을 통과했다. JavaScript 예외0개, 게임 파일 HTTP 오류0개다. 발표 자료의 표지와 마지막 장 QR도 실제 렌더 이미지에서 판독해 주소 일치를 확인했다.
