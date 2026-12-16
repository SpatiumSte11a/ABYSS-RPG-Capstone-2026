# ABYSS RPG

**2D Top-Down Turn-Based Dungeon RPG**

2026학년도 2학기 인하대학교 컴퓨터공학과 종합설계 (Capstone Design)

**3분반 7팀 — WHO IS .JSON?**

<img width="1672" height="941" alt="image" src="https://github.com/user-attachments/assets/7431a8ef-9edb-4b4d-9ecf-a93f398bd93c" />

## 1. 프로젝트 소개 (Project Introduction)

ABYSS RPG는 Unity 엔진을 기반으로 개발한 2D 탑다운 턴제 던전 RPG입니다.

플레이어는 서로 다른 특성과 전투 방식을 가진 캐릭터를 선택하여 던전을 탐험하고, 다양한 몬스터와 보스를 상대하며 성장할 수 있습니다.

절차적 던전 생성, 전략적인 턴제 전투, 몬스터 AI, 스킬 트리, 장비 및 성장 시스템을 결합하여 매번 새로운 탐험 경험을 제공하는 것을 목표로 개발하였습니다.

<img width="760" height="540" alt="fireball" src="https://github.com/user-attachments/assets/493cb13e-32fc-48f7-8d12-744c55cb74b0" />

## 2. 프로젝트 개요 (Project Overview)

| 항목 | 내용 |
|---|---|
| 프로젝트명 | ABYSS RPG |
| 소속 | 인하대학교 컴퓨터공학과 |
| 교과목 | 종합설계 (Capstone Design) |
| 학기 | 2026학년도 2학기 |
| 팀 | 3분반 7팀 — WHO IS .JSON? |
| 지도교수 | 손민석 교수님 |
| 멘토 | 이선우 멘토님 |
| 장르 | 2D Turn-Based Dungeon RPG |
| 게임 엔진 | Unity |
| 개발 언어 | C# |
| 형상 관리 | Git / GitHub |

## 3. 개발 목표 (Development Goals)

- 절차적 던전 생성을 통한 다양한 탐험 환경 구현
- 플레이어의 선택과 전략을 중심으로 한 턴제 전투 시스템 개발
- 몬스터의 상황 판단 및 행동 패턴을 고려한 AI 구현
- 캐릭터별 특성과 스킬을 활용한 다양한 플레이 스타일 제공
- 시야, 장애물, 지형을 활용한 전략적 전투 환경 구현
- 독립적으로 개발된 게임 시스템의 통합 및 안정성 확보

## 4. 주요 게임 시스템 (Core Game Systems)

### 4.1 캐릭터 및 클래스 시스템 (Character & Class System)

플레이어는 네 가지 클래스를 선택할 수 있으며, 각 클래스는 고유한 특성, 능력치, 스킬 및 전투 방식을 가지고 있습니다.

| 클래스 | 캐릭터 | 특징 |
|---|---|---|
| Warrior | Aldric | 근접 전투 및 높은 생존력 |
| Assassin | Raven | 기동성과 치명타 중심의 전투 |
| Archer | Gareth | 원거리 공격 및 거리 조절 |
| Mage | Elias | 마법 공격 및 범위 제어 |

<img width="640" height="360" alt="1" src="https://github.com/user-attachments/assets/6fb2d5fa-e51a-433a-8286-da4fe0d92f9d" />

### 4.2 절차적 던전 생성 (Procedural Dungeon Generation)

방과 복도를 기반으로 던전의 구조를 생성하며, 다양한 방 프리셋과 분기 구조를 활용하여 탐험의 다양성을 제공합니다.

- 방 및 복도 생성
- 메인 경로 및 분기 경로 구성
- 몬스터, 아이템 및 오브젝트 배치
- 테마별 던전 환경
- 보스 방 및 층 이동 시스템

<img width="640" height="360" alt="3" src="https://github.com/user-attachments/assets/dc1ee3bf-c7de-43ea-97a7-faaf8aa0dd10" />

### 4.3 턴제 전투 시스템 (Turn-Based Combat System)

플레이어와 몬스터의 행동을 턴 단위로 처리하며, 이동, 공격, 스킬 사용 및 위치 선정에 따라 전투 결과가 달라집니다.

- 근접, 원거리 및 마법 공격
- 명중, 회피, 치명타 및 방어 판정
- 물리 방어력 및 마법 저항력
- 상태 이상 및 지속 피해
- 스킬 재사용 대기시간 및 마나 관리
- 몬스터별 특수 공격 및 보스 패턴

<img width="640" height="360" alt="2" src="https://github.com/user-attachments/assets/8210a86f-8fa1-4ce7-9cab-d5d631eece7d" />

### 4.4 몬스터 인공지능 (Monster AI)

몬스터는 플레이어의 위치, 시야, 거리 및 전투 상황을 고려하여 행동합니다.

FSM(Finite State Machine)과 행동 우선순위 및 점수 기반 판단 방식을 활용하여 다양한 행동 패턴을 구현하였습니다.

- 순찰 및 탐색
- 플레이어 감지 및 추적
- 공격 위치 선정
- 포위 및 거리 조절
- 후퇴 및 방어
- 몬스터별 특수 행동

### 4.5 시야 및 전장의 안개 (Fog of War & Line of Sight)

Fog of War와 Line of Sight 시스템을 활용하여 플레이어의 시야 범위와 장애물에 따른 가시성을 처리합니다.

벽과 장애물을 고려한 시야 판정을 통해 던전 탐험과 전투에서 위치 선정의 중요성을 높였습니다.

### 4.6 성장 및 스킬 트리 (Progression & Skill Tree)

플레이어는 전투와 탐험을 통해 경험치를 획득하고, 레벨 상승에 따라 캐릭터의 능력치와 스킬을 강화할 수 있습니다.

- 레벨 및 경험치 시스템
- 능력치 투자
- 클래스별 스킬 트리
- 액티브 및 패시브 스킬
- 캐릭터 육성 및 전투 방식 선택

<img width="720" height="406" alt="Skill_Tree_PowerPoint" src="https://github.com/user-attachments/assets/c95eb428-d122-480d-800d-d901b698149e" />

<img width="2980" height="3842" alt="ABYSS_SkillTrees_KR_3x2_HQ" src="https://github.com/user-attachments/assets/affd5c44-8f18-4dd3-b3b2-ee2711daa3e7" />

### 4.7 아이템 및 장비 시스템 (Item & Equipment System)

다양한 아이템과 장비를 획득하고 활용하여 캐릭터를 성장시킬 수 있습니다.

- 무기 및 방어구
- 소비 아이템 및 포션
- 인벤토리 및 장비 관리
- 아이템 등급 및 추가 능력치
- 장비 강화 및 재련
- 골드 및 상점 시스템

### 4.8 NPC 및 퀘스트 시스템 (NPC & Quest System)

NPC와의 상호작용을 통해 게임 세계에 대한 정보를 얻고, 퀘스트를 수행하여 보상을 획득할 수 있습니다.

- NPC 대화 시스템
- 퀘스트 수락 및 완료
- 퀘스트 보상
- 상점 및 마을 시스템
- 튜토리얼 및 게임 진행 안내

## 5. 던전 환경 (Dungeon Environments)

ABYSS RPG는 서로 다른 테마와 몬스터를 가진 다섯 가지 던전 환경을 제공합니다.

| 던전 | 주요 몬스터 |
|---|---|
| Slime Forest | Slimes |
| Goblin Dungeon | Goblins |
| Skeleton Dungeon | Skeletons |
| Golem Dungeon | Golems |
| Desert Dungeon | Desert Monsters & Dragon |

각 던전은 고유한 환경, 몬스터 구성 및 보스 전투를 통해 서로 다른 전투 경험을 제공합니다.

## 6. 기술 스택 (Technology Stack)

- **Game Engine:** Unity
- **Programming Language:** C#
- **Graphics:** 2D Pixel Art, Sprite, Tilemap
- **Dungeon Generation:** Procedural Generation, Room Presets
- **Artificial Intelligence:** FSM, Priority-based Decision Making, Action Scoring
- **Visibility:** Fog of War, Line of Sight
- **Version Control:** Git, GitHub

## 7. 팀원 및 담당 역할 (Development Team)

| 팀원 | 주요 담당 역할 |
|---|---|
| 박데니스 | 플레이어 이동, 전투 시스템, 게임 시스템 통합 및 밸런싱 |
| 허종인 | 사용자 인터페이스, 스킬 트리 및 캐릭터 성장 시스템 |
| 조형우 | 절차적 던전 생성 및 몬스터 인공지능 |
| 윤태훈 | NPC, 퀘스트, 튜토리얼, 사운드 및 홍보 영상 |

각 팀원은 담당 시스템의 개발뿐만 아니라 기능 통합, 테스트, 오류 수정 및 게임 완성도 향상 과정에 공동으로 참여하였습니다.

## 8. 게임 실행 및 다운로드 (Play & Download)

ABYSS RPG는 아래 itch.io 페이지에서 확인할 수 있습니다.

**Official Game Page**

https://spatiumstella.itch.io/abyss-rpg

### 지원 플랫폼 (Supported Platforms)

- Windows
- macOS
- WebGL
- iOS

플랫폼별 빌드 및 실행 가능 여부는 배포 페이지를 참고해 주세요.

## 9. 프로젝트 실행 방법 (How to Run)

1. 저장소의 프로젝트 파일을 다운로드합니다.
2. Unity Hub를 실행합니다.
3. 프로젝트 폴더를 Unity Hub에 추가합니다.
4. 프로젝트에 해당하는 Unity Editor 버전을 설치합니다.
5. 필요한 패키지 및 에셋을 불러옵니다.
6. Unity Editor에서 프로젝트를 실행합니다.

일부 외부 에셋은 라이선스 조건에 따라 별도로 설치해야 할 수 있습니다.

## 10. 감사의 말 (Acknowledgements)

프로젝트 개발 과정에서 지도와 조언을 제공해 주신 손민석 교수님과 이선우 멘토님께 감사드립니다.

또한 게임 테스트에 참여하고 다양한 의견을 제공해 주신 모든 분께 감사드립니다.

## 11. Copyright & License

**Copyright © 2026 WHO IS .JSON? All Rights Reserved.**

> [!WARNING]
> 본 프로젝트는 인하대학교 종합설계 과제 제출 및 평가를 목적으로 공개되었습니다.
>
> 관련 법령 및 GitHub 이용약관에서 허용하는 경우를 제외하고, 저작권자의 사전 서면 허가 없이 자체 개발 소스 코드 및 자체 제작 콘텐츠의 복제, 수정, 재배포 및 재사용을 금지합니다.
>
> 외부 에셋 및 라이브러리에는 각 저작권자의 라이선스가 적용됩니다.

> [!WARNING]
> This repository is publicly accessible for academic submission and evaluation at Inha University.
>
> Unauthorized copying, modification, redistribution, and reuse of original source code and content are prohibited, subject to applicable law and GitHub's Terms of Service.
>
> Third-party assets and libraries are subject to their respective licenses.

자세한 저작권 및 이용 조건은 [LICENSE](LICENSE)를 참고해 주세요.

For full copyright and licensing terms, see [LICENSE](LICENSE).

---

**ABYSS RPG — WHO IS .JSON?**

Inha University · Capstone Design · 2026

**Thank you for playing!**
