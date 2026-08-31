# 🏛️ Project Architecture & Coding Conventions

**Project Name:** Project: Block Hunt - Escapee Robots (탈주 로봇과 회수 요원)  
**Engine & Environment:** Unity 6 (6000.3.22f1), URP (Universal Render Pipeline), New Input System  

---

## 📁 1. 폴더 구조 규칙 (Folder Structure)

모든 에셋 및 스크립트는 반드시 아래 넘버링 폴더 규칙을 엄수합니다:

```text
Assets/
├── 01.Scenes/               # 게임 씬 (MainGame, PrototypeScene 등)
├── 02.Scripts/              # C# 스크립트 모음
│   ├── Core/                # GameManager, BatteryManager, StateMachine 등
│   ├── Seeker/              # SeekerController, ShockBlaster, SeekerSensor 등
│   ├── Hider/               # HiderController, PropMorpher, LockMode 등
│   ├── Props/               # PropObject, IProp 등
│   ├── Audio/               # SoundHintModule, AudioManager 등
│   ├── UI/                  # SeekerHUD, HiderHUD, DirectionIndicatorUI 등
│   └── EditorTools/         # PropSetupTool, PrototypeMapBuilder 등 에디터 도구
├── 03.Images/               # UI 스프라이트, 텍스처, 아이콘
├── 04.Materials/            # URP 머티리얼 및 셰이더
├── 05.Prefabs/              # 플레이어, 사물(Props), UI 프리팹
├── 06.Audio/                # 사운드 이펙트(SFX), 앰비언트 사운드
├── 07.Animations/           # 애니메이션 클립 & 컨트롤러
└── 08.Settings/             # Input Actions, URP 렌더러 설정
```

---

## 🏷️ 2. 네임스페이스 및 코딩 컨벤션

### 네임스페이스 규칙
모든 C# 스크립트는 `SHIC` 최상위 네임스페이스를 사용하며 기능별 하위 네임스페이스를 적용합니다:
* `SHIC.Core` : 게임 상태(`GameState`), 매니저(`GameManager`, `BatteryManager`)
* `SHIC.Props` : 사물 인터페이스(`IProp`), 사물 컴포넌트(`PropObject`)
* `SHIC.Hider` : 도망자 컨트롤러(`HiderController`), 변신 모듈(`PropMorpher`)
* `SHIC.Seeker` : 술래 컨트롤러(`SeekerController`), 전기총(`ShockBlaster`)
* `SHIC.Audio` : 사운드 힌트(`SoundHintModule`), 오디오 매니저
* `SHIC.UI` : 각종 HUD 및 인디케이터 UI 스크립트
* `SHIC.EditorTools` : 유니티 에디터 확장 도구 (※ `UnityEditor.Editor`와의 충돌 방지를 위해 `EditorTools` 사용)

### 코딩 스타일 가이드
1. **이벤트 기반 느슨한 결합 (Decoupling):**
   * 타 모듈의 함수를 직접 하드코딩으로 호출하기보다 `public event Action<...>`을 선언하여 상태 변화를 전파합니다.
2. **입력 시스템 (Input System):**
   * Unity 6 New Input System(`UnityEngine.InputSystem`)을 사용합니다.
   * `Keyboard.current`, `Mouse.current` 및 터치 조작 확장이 용이하도록 작성합니다.
3. **네트워크 확장 준비:**
   * 시각적 요소(Visual / Mesh)와 논리적 연산(Physics / Controller)을 분리하여 향후 `NetworkBehaviour` 이식이 쉽도록 구조를 유지합니다.

---

## ⚡ 3. 주요 모듈 및 이벤트 규약 (API Specifications)

### 1. `BatteryManager` (`SHIC.Core`)
* `AddBattery(float amount)`: 도망자 회수 성공 시 배터리/시간 충전 (+30s)
* `ReduceBattery(float amount)`: 일반 사물 오사 시 배터리/시간 차감 (-10s)
* `OnBatteryChanged(float current, float max, float normalized)`: 배터리 변경 이벤트
* `OnCriticalStateChanged(bool isCritical)`: 저전력(20% 이하) 진입/해제 이벤트

### 2. `IProp` & `PropObject` (`SHIC.Props`)
* `IProp.GetMesh()`, `GetMaterials()`, `GetSourceCollider()`, `GetCenterOffset()`
* 맵에 배치된 모든 의태 대상 오브젝트는 `PropObject` 컴포넌트를 보유함.

### 3. `SoundHintModule` (`SHIC.Audio`)
* `OnSoundEmittedGlobal(Vector3 worldPos, Transform emitter)`: 도망자 고장음 발생 시 전역 브로드캐스트. 술래 UI 인디케이터가 이를 수신하여 방향 표시.
