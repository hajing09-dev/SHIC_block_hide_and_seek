# 📌 Real-time Task Board (실시간 작업 관리 현황판)

> **[협업 규칙]** 각 AI(또는 작업자)는 작업을 **실제 시작하는 시점에 본인이 직접** 해당 항목을 `[IN_PROGRESS: 작업자이름]`으로 변경하고 `Active File Locks`에 파일 경로를 등록합니다. 작업 완료 후에는 즉시 `[DONE]`으로 전환하고 락을 해제합니다. 상대방의 락을 임의로 미리 걸지 않습니다.

---

## 🎯 전체 마일스톤 현황

- [x] **Phase 0: 프로젝트 환경 및 표준 폴더 구성**
- [x] **Phase 1: 싱글 프로토타입 코어 메커닉 (FSM, 배터리, 변신, 사격)**
- [x] **Phase 2: 1-PC 단일 테스트 스위트 (역할 전환 F1/F2, 사물 위장 더미 봇)**
- [ ] **Phase 3: 오디오/소리 방향 레이더 UI 및 URP 포스트프로세싱 글리치**
- [x] **Phase 4: 모바일 온스크린 터치 컨트롤 (가상 조이스틱 & 액션 버튼)**
- [x] **Phase 5: 에셋 스토어(PixelDrift Metro) 연동 및 맵 변환 자동화**
- [ ] **Phase 6: Netcode for GameObjects 멀티플레이 네트워크 레이어**

---

## 📋 세부 작업 항목 (Task Items)

| Task ID | 작업 내용 | 담당자 | 상태 | 관련 파일 |
| :--- | :--- | :--- | :--- | :--- |
| **TSK-001** | 코어 FSM & 배터리 타이머 매니저 | Antigravity | `[DONE]` | `Assets/02.Scripts/Core/` |
| **TSK-002** | 사물 변신(PropMorpher) & 고정 모드 | Antigravity | `[DONE]` | `Assets/02.Scripts/Hider/` |
| **TSK-003** | 술래 사격(ShockBlaster) & 과열 시스템 | Antigravity | `[DONE]` | `Assets/02.Scripts/Seeker/` |
| **TSK-004** | 사물 일괄 등록 툴 & 원클릭 룸 빌더 | Antigravity | `[DONE]` | `Assets/02.Scripts/EditorTools/` |
| **TSK-005** | 1-PC 역할 전환 컨트롤러 (`F1` 도망자 / `F2` 술래) | Codex | `[DONE]` | `Assets/02.Scripts/Core/RoleSwitchManager.cs` |
| **TSK-006** | 사물 위장 더미 로봇 스폰 시스템 (`F3` 더미 봇) | Codex | `[DONE]` | `Assets/02.Scripts/Hider/HiderDummy.cs` |
| **TSK-007** | 소리 발생 방향 레이더/나침반 UI 인디케이터 | Codex | `[DONE]` | `Assets/02.Scripts/UI/SoundRadarUI.cs` |
| **TSK-008** | 모바일 가상 조이스틱 및 온스크린 버튼 UI | Codex | `[DONE]` | `Assets/02.Scripts/UI/MobileTouchControls.cs` |
| **TSK-009** | 에셋 스토어 복합 메쉬(자식 메쉬 여러개) Prop 대응 확장 | 미정 | `[TODO]` | `Assets/02.Scripts/Props/CompoundPropObject.cs` |
| **TSK-010** | 인게임 HUD Canvas 및 EventSystem 자동 생성기 | Codex | `[DONE]` | `Assets/02.Scripts/Editor/PrototypeUIBuilder.cs` |
| **TSK-011** | 2-Track 하이브리드 변신 (`R` 무작위 쿨타임 + `E` 라운드 2회 한정 타겟 복제) & HUD 토큰 UI | Antigravity | `[DONE]` | `Assets/02.Scripts/Hider/PropMorpher.cs`, `HiderHUD.cs` |
| **TSK-012** | 위장 로봇 시각 단서 모듈 (`RobotClueModule.cs` - 미세 LED 깜빡임 + 주기적 미세 떨림/Twitch) | Antigravity | `[DONE]` | `Assets/02.Scripts/Hider/RobotClueModule.cs` |
| **TSK-013** | 밸런스 설정 데이터화 (`BalanceConfig.cs` - 기획서 수치 ScriptableObject 분리) | Codex | `[DONE]` | `Assets/02.Scripts/Core/BalanceConfig.cs` |
| **TSK-014** | 사이버펑크 도시(Cyber City) 맵 세팅 및 소품 일괄 Prop 변환기 (`CyberCityMapSetupTool.cs`) | Antigravity | `[DONE]` | `Assets/02.Scripts/Editor/CyberCityMapSetupTool.cs` |
| **TSK-015** | 도망자 디버그 모드(`F4`), 미세 떨림 카메라 분리, 변신 사물 피벗 정렬 및 사물 기준 히트박스 시각화/동적 적응 | Antigravity | `[DONE]` | `PropMorpher.cs`, `HiderController.cs`, `RobotClueModule.cs`, `HitboxVisualizer.cs`, `HiderHUD.cs` |
| **TSK-016** | Static Batching 메쉬 병합(`Combined Mesh`) 우회, 순수 원본 에셋 메쉬 캐싱 및 사물 외형-히트박스-카메라 1:1 완벽 동기화 | Antigravity | `[DONE]` | `PropObject.cs`, `CyberCityMapSetupTool.cs`, `PropMorpher.cs` |

---

## 🔒 현재 활성 작업 락 (Active File Locks)

*현재 잠금된 파일이 없습니다. 새로운 작업을 시작할 수 있습니다.*

