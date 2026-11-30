# SEEK.exe

**사물로 변신해 도시 곳곳에 숨고, 술래의 배터리가 다 닳을 때까지 살아남는 멀티플레이 숨바꼭질.**

2026 SHIC 동아리 발표회 부스에서 시연하기 위해 만든 Unity 게임입니다. 2~4명이 함께 플레이하며 방장 1명이 술래를, 나머지가 도망자 로봇을 맡습니다. 방장은 PC에서 방을 열고, 참가자는 설치 없이 Web 빌드를 브라우저로 열어 참가 코드를 입력할 수 있습니다.

![SEEK.exe 도시 맵](Assets/03.Images/Resources/SeekUI/CityBackdrop.jpg)

## 플레이 방법

1. 방장이 방을 만들고 참가 코드를 공유합니다. 모든 참가자가 준비하면 방장이 게임을 시작합니다.
2. **도망자**는 준비 시간 30초 동안 숨을 곳을 찾습니다. 무작위로 사물로 변신하거나, 조준한 사물을 라운드당 두 번 정밀 복제할 수 있습니다. 고정하면 공중에서도 그 자리에 멈추고 사물처럼 충돌합니다.
3. **술래**는 준비 시간이 끝난 뒤 1인칭으로 탐색합니다. 모든 로봇을 회수하면 승리합니다. 도시 맵 기본값은 배터리 180초이며, 로봇을 회수하면 25초를 얻고 일반 사물을 쏘면 7초를 잃습니다.
4. 배터리가 다 닳거나 탐색 제한 시간 5분이 끝날 때 도망자가 남아 있으면 도망자 팀이 승리합니다. 결과 화면에서 방장이 대기실로 돌아가 다시 시작할 수 있습니다.

| 동작 | PC | 모바일 |
| --- | --- | --- |
| 이동 / 시점 | `WASD` / 마우스 우클릭을 누른 채 드래그 | 왼쪽 조이스틱 / 오른쪽 화면 드래그 |
| 점프 | `Space` | 점프 버튼 |
| 무작위 변신 / 정밀 복제 / 고정·해제 | `R` / `E` / `Q` | 셔플 / 복제 / 자물쇠 아이콘 |
| 전기충격 / 확대 | 마우스 좌클릭 / `Z` 누르기 | 번개 아이콘 / 돋보기 아이콘 길게 누르기 |
| 게임 메뉴 | 화면 우측 상단 메뉴 버튼 | 화면 우측 상단 메뉴 버튼 |

## Unity에서 실행

1. Unity Hub에서 **Unity 6.3 LTS (6000.3.28f1)**로 프로젝트를 엽니다. Web 빌드를 만들려면 해당 에디터의 Web Build Support 모듈이 필요합니다.
2. Unity Cloud 프로젝트를 `Edit > Project Settings > Services`에서 연결합니다. 온라인 참가에는 Unity Authentication과 Relay를 사용합니다.
3. 기본 플레이 맵인 `CyberCityMultiplayer`에는 별도 도시 에셋이 필요합니다. `Assets/CyberGirl/`와 `Assets/CyberGirl.meta`는 저장소에서 제외되어 있습니다. 도시 맵을 실행하려면 팀에서 사용한 에셋을 원래 경로와 메타 파일과 함께 가져오세요. 에셋 없이 테스트하려면 `Tools > SHIC Block Hunt > Maps > Use Booth Test Arena`에서 저장소에 포함된 테스트 경기장을 선택하세요.
4. [MainMenu 씬](Assets/01.Scenes/MainMenu.unity)을 열고 Play를 누릅니다. 한 PC에서 방장과 참가자를 검증하려면 Multiplayer Play Mode의 `SEEK_2P` 구성을 선택합니다.

## 로컬 Web 빌드 테스트

Unity의 `File > Build Profiles`에서 **Web**을 선택하고 씬 목록에 `MainMenu`와 선택한 게임 씬(`CyberCityMultiplayer` 또는 `BoothGame`)이 활성화되어 있는지 확인합니다. 프로젝트 루트에 `Bulids/SEEK-Web`을 출력 폴더로 지정한 경우, Node.js로 로컬 서버를 실행할 수 있습니다.

```sh
node Tools/serve-unity-web.mjs Bulids/SEEK-Web 8080
```

- 같은 PC에서는 [localhost:8080](http://localhost:8080/)에서 Web 참가 화면을 엽니다.
- 모바일에서는 PC와 같은 네트워크에 연결한 뒤 Safari 주소창에 `http://<PC의 LAN IP>:8080/`를 입력합니다.
- Unity 에디터 또는 PC 앱에서 방을 만들고, Web 화면에서는 그 참가 코드를 입력합니다. 로컬 서버는 빌드 파일을 제공하며, 실제 게임 연결은 Unity Relay를 사용합니다. 호스트와 참가자는 같은 프로젝트 버전으로 테스트하세요.

## 구현 및 검증 현황

- **게임 흐름:** 홈 → 코드 참가·준비 → 도시 맵 → 회수·승패 → 대기실 복귀. Unity 에디터의 2인 플레이로 확인했습니다.
- **UI 및 설정:** 한국어 메뉴와 역할별 HUD, 유리 효과, 모바일 터치 아이콘, 음량·시점 감도·버튼 크기·HUD 불투명도 설정을 지원합니다. 그래픽 품질 `낮음`에서는 인게임 유리 굴절을 끕니다.
- **실기기 확인:** 2026년 11월 iPad mini Safari에서 이동과 시점 동시 터치, 공중 고정·해제와 상대 화면 동기화, 고정 중 사물 충돌을 확인했습니다. 테스트한 환경에서 그래픽 품질 `보통`은 30FPS 중후반이었습니다. 조이스틱 크기를 키운 변경은 후속 Web 빌드에서 확인할 예정입니다.
- 4인 전체 라운드와 재경기, iPhone·Android, 소품 밀집 구간 성능은 추가 검증이 필요합니다.

## 기술 및 리소스

- Unity URP · New Input System · uGUI · Netcode for GameObjects · Unity Transport · Unity Multiplayer Services / Relay
- [도시 맵 밸런스 설정](Assets/08.Settings/CyberCityBalance.asset) · [로컬 Web 테스트 서버](Tools/serve-unity-web.mjs)
- 한글 폰트는 나눔고딕을 사용합니다. [SIL Open Font License](Assets/StreamingAssets/ThirdPartyNotices/NanumGothic-OFL.txt)
