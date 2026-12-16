# Abyss UI — 종인 담당 UI

## 실행과 적용

고정 맵 확인은 **Assets/Scenes/DungeonScene.unity**, 랜덤 던전 확인은 **Assets/Scenes/DungeonTest.unity**에서 합니다. 메인 메뉴의 시작 버튼은 Inspector의 Game Scene Name에 지정된 씬을 엽니다.
화면 하단 중앙에 HP·마나 바와 1~9 핫바가 있습니다. 양옆의 단축 버튼은 창 열기, 턴 넘기기, 게임 메뉴에 사용하며 커서를 올리면 툴팁이 표시됩니다.
별도 UI 데모 씬은 제거했습니다. 실제 플레이 씬에는 가짜 경험치·아이템·스킬을 넣지 않습니다. 빌드 씬 목록은 변경하지 않았습니다.
재사용 프리팹은 `Assets/Prefabs/AbyssHUD.prefab`입니다. 실제 플레이 씬에는 프리팹 하나와 EventSystem/InputSystemUIInputModule을 배치하세요. EventSystem은 씬에 하나만 두세요.
Hierarchy 또는 AbyssHUD 프리팹에서 Canvas/Image/Text로 색상·위치·스프라이트를 수정합니다. 고정 창은 프리팹에 저장되어 있습니다. 에디터 생성·테마 도구는 기존 수동 편집을 덮어쓸 수 있으므로 일반 외형 수정에 무작정 실행하지 마세요.

## 조작

- I 인벤토리, J 퀘스트, C 스탯, K 스킬. 단축 버튼으로도 열고 닫습니다. 별도 O 장비창은 없습니다.
- 같은 키 또는 닫기 버튼으로 해당 창을 닫고, Esc로 열린 일반 창들을 닫습니다.
- 스탯과 인벤토리는 함께 열립니다. 인벤토리와 스킬은 서로 교체되며 스탯은 유지됩니다.
- 퀘스트는 기존 창을 유지한 채 맨 앞으로 열리고 배경을 어둡게 합니다. 블러는 사용하지 않습니다.
- SPACE 또는 Skip Turn 버튼은 기존 플레이어의 턴 넘기기 기능을 호출합니다.
- 핫바는 **9칸 모두 빈 상태**로 시작합니다. 빈 칸 클릭 또는 숫자키를 누르면 스킬 선택창이 열립니다.
- 목록에서 스킬을 선택하면 해당 칸에 아이콘과 이름이 표시됩니다.
- 채워진 칸은 숫자키 1~9 또는 좌클릭으로 사용 요청을 전달합니다.
- **우클릭으로 교체**, 선택창의 **CLEAR SLOT**으로 해제합니다.
- 같은 스킬을 여러 칸에 넣어도 쿨타임 표시는 스킬 ID 기준으로 공유됩니다.
- 배정은 현재 실행 동안 유지됩니다. 저장/로드는 포함하지 않습니다. 스킬은 스킬창(K)에서 핫바로 드래그해서도 등록합니다.
- Esc: 탐험 중 자동 이동하고 있으면 이동을 멈추고 "Stop"을 알립니다. 멈춘 상태에서 다시 누르면 게임 메뉴가 열립니다.

## 전투 정보 표시

모두 기존 게임 데이터(UnitStats, EnemyController, TurnManager)를 읽기만 합니다.

- 게임 오버: AbyssHUD 맨 위 오브젝트의 `GameOverScreen`이 플레이어가 죽으면 `Game Over` 창을 켭니다. RETRY는 지금 씬을 다시 불러오고, LOAD GAME은 Esc 메뉴의 불러오기 창(같은 창)을 열고, MAIN MENU는 메인 메뉴로 갑니다. 저장 기능이 아직 없어서 슬롯은 모두 EMPTY로 보입니다. 창 모양은 AbyssHUD 프리팹의 `Game Over`에서 고칩니다.
- 적 선택 표시: 적 위에 마우스를 올리면 발밑에 주황색, 전투 중 내 턴에 바로 공격할 수 있는(장착 무기 사거리 안, 대각선·모서리 포함. 사거리 2면 5×5) 적은 빨간색 선택 표시가 생깁니다. 공격 가능한 적에 마우스를 올리면 빨간색이 그대로 보입니다. AbyssHUD 맨 위 오브젝트의 `TargetMarkers`가 `Assets/Prefabs/TargetMarker.prefab`을 게임 세계(Sorting Layer World, Order 3)에 띄우므로 바닥 위, 유닛 그림 아래에 보입니다. 모양은 목적지 표시와 같은 TileSelector 머티리얼이고, 색은 TargetMarkers > Hover Color / Attackable Color에서 고칩니다.
- 체력 낮음 경고: `LowHealthWarning`이 플레이어 체력이 Threshold(기본 30%) 이하일 때 HP 바를 깜빡이고 `Low Health Vignette`로 화면 가장자리를 붉게 물들입니다. 가장자리 색·진하기는 `Low Health Vignette`의 Image Color에서 고칩니다. 그림은 `Assets/Art/AbyssDungeon/UI/LowHealthVignette.png`(흰색이라 Color로 물들일 수 있음)입니다.
- 조작 안내: Esc 메뉴를 열면 왼쪽 `Controls` 창에 조작법이 보입니다. Game Menu > Controls > Actions / Keys 글자에서 내용을 고칩니다.
- 전투/턴 표시: `TurnStatusDisplay`가 전투 중에만 왼쪽 위 `Status` 글자에 YOUR TURN / ENEMY TURN을 표시하고, 전투 시작·끝을 알림창에 띄웁니다. 문구는 Inspector에서 바꿉니다.
- 적 정보: `EnemyInfoTooltip`이 **왼쪽 Alt를 누르고 있는 동안** 마우스를 올린 적의 이름과 체력을 마우스 옆 `Enemy Info` 창에 보여줍니다. 평소에는 마우스 주변을 가리지 않도록 숨깁니다. 키는 Hold Key에서 바꿉니다(오른쪽 Alt는 한국어 키보드의 한/영 키라서 쓰지 않음). 어떤 적인지는 `Tactical Overlay`의 결과(Target)를 씁니다.
- 데미지 숫자: 유닛 프리팹의 `UnitDamageText`가 UnitStats의 DamageTaken / HealthRestored 값으로 `-8`(빨강) / `+5`(초록)를 띄웁니다. 남은 HP보다 큰 공격도 계산된 데미지를 그대로 보여주고, 능력치·장비로 최대 HP가 다시 계산될 때는 숫자가 뜨지 않습니다. Log To Console을 켜면 표시한 숫자를 Console에 남깁니다(`ATTACK RESULT: Damage=` 로그와 비교용). 플레이어와 해골 5종에 붙어 있습니다.
- 적 발견: 해골 프리팹의 `EnemyAlertIcon`이 적이 플레이어를 발견하는 순간 `!`(노랑)를 띄웁니다.
- 맞을 때 번쩍: 유닛 프리팹의 `UnitHitFlash`가 DamageTaken이 오는 순간 유닛 그림을 Flash Color(기본 빨강)로 물들였다가 원래 색으로 돌립니다. SpriteRenderer Color에 곱하는 방식이라 완전한 흰색 번쩍임은 전용 셰이더가 있어야 합니다.
- 두 숫자/글자는 `Assets/Prefabs/FloatingText.prefab`을 복사해서 띄웁니다. 글꼴·크기·그림자는 이 프리팹의 Label에서, 오르는 거리·시간은 FloatingText 컴포넌트에서 고칩니다. 나타나는 높이는 각 유닛의 Height이며, 유닛을 선택하면 Scene 뷰에 점으로 보입니다.
- 체력바 높이: 적 프리팹의 UnitHealthBar 아래 **Fit Height To Head** 버튼을 누르면 그림을 분석해서 Height를 맞춰 줍니다.

## 스탯창 (C)

`STATS [C]` 창의 `StatsWindow`가 표시하고, AbyssHUD 맨 위의 `UnitStatsUIBridge`가 플레이어와 연결합니다(Inspector > Unit Stats UI Bridge > Stats Window). 값은 기존 데이터에서 읽기만 합니다.

- 능력치 STR / AGI / VIT / WIS / PER와 남은 포인트(POINTS): CharacterAttributes
- 레벨, 경험치 바(XP), Skill Point: PlayerProgression. 최대 레벨 25에서는 `XP MAX`
- 아래 칸의 HP·MP·공격력·명중·회피·치명타·방어·막기·사거리·장비 이름: UnitStats, CharacterStatCalculator, EquipmentManager, PlayerController.GetAttackRange()
- 체력·마나·능력치·장비·경험치 변경 이벤트가 올 때만 갱신합니다. 창이 닫혀 있으면 열 때 한 번 갱신합니다.
- 하단 핫바의 HP/MP 바는 그대로입니다. 레벨업하면 알림창에 `Level Up!`이 뜹니다.

능력치 포인트 배분:

- `+`는 임시로만 올립니다(예: 11 → 12, 초록색). 실제 능력치는 그대로입니다.
- `-`는 이번에 임시로 올린 만큼만 되돌립니다. 이미 확정한 포인트는 내릴 수 없습니다.
- `APPLY`를 누르면 남은 포인트와 상한(30)을 다시 확인한 뒤 CharacterAttributes.TrySpendPoint로 확정합니다. 임시 배분이 없으면 APPLY는 꺼져 있습니다.
- APPLY 없이 창을 닫으면 임시 배분은 취소됩니다.
- 아래 계산된 스탯은 APPLY 뒤에 바뀝니다.

Inspector에서 고칠 수 있는 것: STATS [C] > StatsWindow의 Rows(각 줄의 능력치·글자·버튼), Points Value, Apply Button, Pending Color(임시 값 색), Level Text, Xp Fill, Xp Text, Skill Points Text, Details Left / Right. 배치와 모양은 STATS [C] 아래의 `Minus 0~4`, `Plus 0~4`, `Apply`, `Identity Level`, `XP Bar`, `Details Frame`, `Details Left/Right` 오브젝트에서 고칩니다. 줄 이름(STR 등)은 StatsWindow가 Rows의 Attribute로 채웁니다.

## 스킬창 (K)

ABILITIES 창(`SKILLS [K]`)의 `SkillTreeWindow`가 클래스 탭과 스킬 노드를, HUD 맨 위의 `SkillUIBridge`가 플레이어와 핫바를 연결합니다. 습득 상태와 사용 검증은 Player 프리팹의 `PlayerSkills`(게임 로직)가 맡습니다.

- 탭(WARRIOR / MAGE / ARCHER / ROGUE)은 보이는 스킬만 바꿉니다. 캐릭터 클래스는 아직 없고, 탭이 클래스를 바꾸지 않습니다. 어느 탭의 스킬이든 조건만 맞으면 배웁니다.
- 노드 테두리: 회색 = 잠김, 노랑 = 지금 배울 수 있음, 보라 = 배움, 흰 테두리 = 선택한 노드. 선은 선행 스킬에서 다음 스킬로 이어집니다.
- 노드를 클릭하면 위쪽(Header Artwork)에 이름, 상태, 필요 레벨·포인트·선행 스킬이 나옵니다. **LEARN**은 조건(레벨, 선행 스킬, Skill Point)을 다시 확인한 뒤 PlayerProgression의 Skill Point를 차감합니다. 이미 배운 스킬은 차감하지 않습니다. 노드를 **더블클릭**해도 같은 검사로 바로 배웁니다(이미 배운 스킬은 아무 일도 없음).
- 커서를 올리면 인벤토리와 같은 툴팁(`Item Tooltip`, 가운데 정렬)에 피해·사거리·MP·재사용 대기·설명이 나옵니다. 공격 피해는 `무기 피해 x 120%`처럼 배율로만 보여주고, 능력치·치명타·방어가 적용된다고 안내합니다. 수치가 확정되지 않은 스킬에는 TEST DATA가 표시됩니다.
- 배운 **사용형** 스킬은 노드를 핫바 칸으로 드래그해서 등록합니다. 배우지 않은 스킬과 패시브는 등록되지 않고, 핫바가 아닌 곳에 놓으면 아무것도 바뀌지 않습니다. 빈 핫바 칸 클릭(선택창)에도 배운 사용형 스킬만 나옵니다. 아이템 등록(인벤토리 드래그 / ASSIGN)은 그대로입니다.
- 핫바 아이콘: 파란색 = MP 부족, 반투명 = 지금 사용 불가(이동 중, 적 턴, 효과 미연결 등), 어두운 덮개와 숫자 = 남은 재사용 대기 턴. 색은 HUD 맨 위 SkillUIBridge > Hotbar icon colors에서 고칩니다.
- 사용: 숫자키 1~9 → `AbyssHUD.skillRequested` → `SkillUIBridge` → `PlayerSkills.TryUse`. 배움·사용형·효과 연결·내 턴·재사용 대기·MP를 확인하고, **성공했을 때만** MP 차감 → 효과 → 턴 종료 → 재사용 대기 시작 순서로 처리합니다. UI는 MP나 턴을 바꾸지 않습니다.
- 재사용 대기는 TurnManager의 `PlayerTurnEnded` 이벤트로 내 턴이 끝날 때마다 1씩 줄어듭니다(탐험 중 한 칸 이동도 한 턴).

### 지금 실제로 동작하는 효과

- `SelfHeal`(Heal): HP 회복(UnitStats.Heal). 대상 선택이 필요 없어서 연결했습니다.
- `WeaponAttack`, `MagicAttack`, `None`: 스킬용 대상 선택 시스템과 마법 피해 계산식이 없어서 **연결하지 않았습니다.** 사용하면 "effect is not connected yet"을 알리고 MP·턴·재사용 대기를 쓰지 않습니다. 패시브도 효과가 연결되지 않았습니다.

### Inspector에서 고치는 곳

- 스킬 수치: `Assets/Data/Skills/<클래스>/<스킬>.asset` (UISkillData). 이름, 아이콘, 설명, 클래스, 사용형/패시브, 필요 레벨, Skill Point, Prerequisites(선행 스킬), Effect, Power(배율 % 또는 회복량), Range(0 = 무기 사거리), Mana Cost, Cooldown Turns, Is Test Data.
- 노드 배치: AbyssHUD 프리팹 > `SKILLS [K]` > `Skill Tree Frame` > `Warrior Tree` 등 > `Node ...`를 옮깁니다. 어떤 스킬인지는 노드의 SkillNodeView > Skill. 선은 자동으로 따라갑니다. 다른 탭을 편집할 때는 해당 `... Tree`를 잠시 켭니다(실행하면 SkillTreeWindow가 다시 정리).
- 새 스킬 추가: 스킬 에셋을 만들고 → 노드 하나를 복제해 Skill을 바꾸고 → `SKILLS [K]` > SkillTreeWindow > Nodes와 그 탭의 `Lines` > SkillTreeLines > Nodes에 넣습니다.
- 아이콘은 `Assets/Art/AbyssDungeon/Skills_Icons(32x32)`, 패시브는 `Buff_Debuff_Icons(32x32)`를 씁니다.

### 아직 없는 것

- 저장/불러오기: 저장 시스템이 없어서 배운 스킬과 핫바 등록은 씬을 다시 불러오거나 재시도하면 처음 상태가 됩니다.
- 캐릭터 클래스, 스킬 대상 선택(적 클릭·범위), 마법 피해 계산, 패시브 효과, 마비·화상 등 상태 이상.
- 전체 스킬 목록과 수치는 기획 전 **테스트 데이터**입니다. 예전 `Assets/Data/UISkills`의 sample.* 9개는 Validate UI 검사용으로 남겨 두었습니다.

## 퀘스트창 (J)

JOURNAL 창(`QUESTS [J]`)의 `QuestWindow`가 표시를, HUD 맨 위의 `QuestUIBridge`가 플레이어 연결을, Player 프리팹의 `PlayerQuests`가 진행 관리를 맡습니다. 여는 방식(J, 닫기 버튼, 가운데 맨 앞, 어두운 배경, 인벤토리·스탯창 유지)은 기존 AbyssHUD 그대로입니다.

- 왼쪽: ACTIVE / COMPLETED 탭과 목록. 선택한 줄은 배경·테두리·글자가 밝아집니다. 목록이 비면 "No active quests." 같은 안내가 나옵니다. 오른쪽 숫자는 끝낸 목표 수(예: 1/2), 완료 퀘스트는 CLAIM / CLAIMED입니다.
- 오른쪽: 이름과 설명, OBJECTIVES(체크 칸 + 문장 + 진행도), REWARDS와 **CLAIM REWARD** 버튼. 보상을 받으면 버튼 대신 REWARD CLAIMED가 보이고 퀘스트는 COMPLETED 목록에 남습니다.
- 진행도가 바뀔 때만(PlayerQuests.Changed) 창을 다시 그립니다. 목록 줄과 목표 줄은 프리팹의 `Entry Template` / `Objective Template`(비활성)을 필요한 만큼 복제합니다.

진행 규칙 (PlayerQuests):

- 적 처치: 적 프리팹의 `EnemyQuestId`가 UnitStats.Died(실제 사망)일 때만 Enemy Id를 알립니다. 지금은 슬라임 5종(Enemy Id: `slime`)에만 붙어 있습니다.
- 아이템 수집: 가방이 바뀔 때마다 지금 가진 수량으로 다시 셉니다. 완료 전에는 쓰거나 버리면 줄어들고, 완료 후에는 되돌아가지 않습니다.
- 목적지 도달: 플레이어 칸이 `QuestDestination`의 Cells 범위에 들어오면 한 번 채워집니다. 다시 들어와도 더 오르지 않습니다.
- 진행도는 필요 수량을 넘지 않고, 모든 목표를 채우면 한 번만 완료됩니다.
- 보상: CLAIM REWARD에서 한 번만 지급합니다. XP는 PlayerProgression.AddExperience, 아이템은 PlayerInventory.Add. 아이템 보상은 `PlayerInventory.CanAdd`로 자리를 먼저 확인하고, 자리가 없으면 지급하지 않고 이유를 보여줍니다. 골드는 게임에 없어서 지원하지 않습니다. 최대 레벨(25)에서는 XP가 더해지지 않습니다(기존 PlayerProgression 규칙).

Inspector에서 고치는 곳:

- 퀘스트: `Assets/GameData/Quests/*.asset` (Create > AbyssRPG > Quest). Quest Id, Display Name, Description, Objectives(Type, Target Id, Item, Required Amount, Description), Experience, Items.
- 적 ID: 적 프리팹 맨 위의 `EnemyQuestId` > Enemy Id. 다른 적을 목표로 쓰려면 그 프리팹에 이 컴포넌트를 붙입니다(Stats는 붙이는 순간 자동 연결).
- 목적지: DungeonScene의 `Quest Destination (Test Exit)` > Destination Id, Cells(왼쪽 아래 칸 X·Y와 칸 수). 선택하면 Scene 뷰에 초록 사각형이 보입니다.
- 테스트 퀘스트 자동 지급: Player 프리팹의 `QuestTestGiver` > Quests. 체크를 끄면 지급하지 않습니다.

테스트 퀘스트 `Dungeon Recon`(DungeonRecon.asset): 슬라임 3마리 처치 + 출구(exit) 도달, 보상 100 XP. DungeonScene에서 시험합니다(슬라임이 배치되고, 출구 구역은 오른쪽 아래 방 x 14~16, y -9~-8). DungeonTest는 해골만 나오고 맵이 매번 바뀌어서 이 퀘스트를 끝낼 수 없습니다.

아직 없는 것: 저장/불러오기(씬 재진입·재시도 때 퀘스트 진행은 처음부터), 고블린 생성(Gob1~5는 던전에 나오지 않음), 실제 던전 출구(DungeonExit 미연결), 퀘스트를 주는 NPC, 목록 스크롤.

## 보스 체력바 · 버프/디버프 아이콘

- 보스 체력바: AbyssHUD 프리팹의 `Boss Health`(`BossHealthDisplay`)가 화면 가운데 위에 보스 이름, `현재 HP / 최대 HP` 숫자, 큰 체력바를 보여 줍니다. 보스(EnemyController.IsBoss: Gob5, DragonBoss, LizardChief 등)가 처음 시야에 들어오면 나타나고, 죽으면 빈 바를 잠깐 보여 준 뒤 사라집니다. 전투가 끝나고 보스가 시야 밖이면 숨깁니다. 맞으면 깎인 부분이 밝은 색으로 잠깐 남았다가 따라 줄어들고, 체력 30% 이하에서 바 색이 바뀝니다. 보스가 둘이면 아래로 쌓입니다(Max Bosses).
- 보스 이름: Boss Health > Boss Names에서 프리팹 이름별로 바꿉니다(없으면 `LizardChief` → `Lizard Chief`처럼 띄어 씁니다). 한국어는 `Localization/Korean/ko_ui.txt`.
- 보스 버프/디버프: 체력바 바로 아래 가운데에 네모 아이콘으로 보여 줍니다. 보스가 지금 보일 때만 표시합니다.
- 플레이어 버프/디버프: `Player Status Icons`(`PlayerStatusIcons`)가 핫바 왼쪽 위(HP 바 바로 위)에 왼쪽부터 나란히 보여 줍니다. 원래 있던 아드레날린·회피·흡혈 글자 줄(`PlayerBuffDisplay`)은 아이콘과 겹쳐서 컴포넌트를 꺼 두었습니다(AbyssHUD 맨 위 오브젝트에서 다시 켤 수 있음).
- 체술 회피는 쓴 직후 '준비 중'(다음 내 턴부터 적용)이라 아이콘을 흐리게 그리고, 실제로 적용되면 선명해집니다.
- 보스가 죽으면(오브젝트가 바로 삭제돼도) 빈 바와 `DEFEATED`를 Death Hold(기본 2초) 동안 보여 준 뒤 흐려집니다.
- 아이콘 모양: 테두리 초록 = 버프, 빨강 = 디버프. **왼쪽 아래 숫자 = 남은 턴**(턴 수가 없는 상태는 숫자 없음). 마우스를 올리면 이름·효과·남은 턴이 작은 창에 뜹니다.
- 값은 모두 실제 상태 컴포넌트에서 읽기만 합니다(`UnitStatusReader`). UI는 턴을 세거나 상태를 바꾸지 않습니다.
  - 디버프: 화상(BattlefieldFire), 빙결(FrozenStatus), 기절(StunnedStatus), 속박(RootedStatus), 독(SkillPoisonStatus), 중독(적 독 구름 EnemyPoisonTracker·독 함정 AbyssSpikeTrapGrid), 표식·약점 노출(SkillTargetStatus), 방어 파괴(ArmorBreakStatus), 균형 상실(AthleticsOffBalance), 허덕임(EnemyMemory.StaggerTurnsRemaining), 회복 불가(WarriorBuffStatus)
  - 적·보스 버프: 돌 피부(StoneSkinStatus), 방어 자세(EnemyMemory.IsGuarding), 분노(BossRageSettings, HP 기준 이하), 무적(화염 폭격 중), 기 모으는 중(예고 공격 준비)
  - 플레이어 버프: 질주·고통 극복·마지막 저력 회피(AthleticsRuntime), 아드레날린·철벽(WarriorBuffStatus), 피의 갈망(WarriorLifestealStatus), 회피 걸음(RogueEvasionStatus), 회피(AthleticsEvasionStatus), 재생·집중(PlayerTimedBuffStatus), 음식 회복(PlayerFoodRecovery)
- 새 상태를 만들면 `UnitStatusReader.Collect`에 한 줄, `UnitStatusId`에 이름 하나를 더하고 `Assets/GameData/StatusIconLibrary.asset`에 아이콘을 넣습니다. 아이콘이 없으면 이름 첫 글자를 그립니다.
- Inspector에서 고치는 곳: 위치는 각 오브젝트의 RectTransform, 크기·색·시간은 Boss Health / Player Status Icons 컴포넌트, 아이콘 그림은 StatusIconLibrary.asset. 막대·칸 오브젝트는 실행 중에 만들어집니다.
- 기존 코드 변경: `StoneSkinStatus.TurnsLeft`, `AbyssSpikeTrapGrid.PoisonRoundsLeft` 읽기 전용 값만 추가했습니다(동작 변경 없음).

## 기존 코드 변경 범위

화면 UI는 Assets/Scripts/UI, 월드 표시는 Assets/Scripts/World, 유닛 효과는 Assets/Scripts/Gameplay, 편집기·검증 코드는 Assets/Scripts/Editor에 있습니다. UI 아트는 Assets/Art/AbyssDungeon/UI, 메인 메뉴용 아트는 Assets/Art/MainMenu에 있습니다. 예시 스킬 데이터는 Assets/Data/UISkills, 프리팹은 Assets/Prefabs에 있습니다.
PlayerController는 두 가지 UI 상태를 구분해서 읽습니다. `HasOpenWindow`는 창이 열린 동안 새 플레이어 입력을 막습니다. `BlocksGameplayInput`은 UI 위의 마우스 클릭이 이동·공격·경로 변경으로 전달되지 않게 합니다. 이 값을 Update 전체의 조기 종료 조건으로 쓰면 핫바 위에서 자동 이동이 멈추므로, 마우스 처리에만 사용하세요. 커서만 UI 위에 있으면 키보드 입력과 남은 경로 이동은 계속됩니다. UI가 게임 시간이나 턴 진행을 정지시키지는 않습니다.
창 열기 제한은 UI의 `CanOpenWindow()`에서 기존 `IsActing`과 `HasQueuedMovement`를 읽어 처리합니다. 이동·공격 애니메이션 중이거나 남은 이동 경로가 있으면 창을 열지 않습니다. 읽기 전용 상태 확인이며 경로를 취소하거나 플레이어 상태를 변경하지 않습니다.
DungeonScene에는 UI 프리팹과 EventSystem을 추가했습니다. UnitStats, TurnManager, 게임 데이터, 패키지 설정은 수정하지 않습니다. PlayerController에서는 공격 사거리 계산을 `GetAttackRange()`로 뽑아내 공격과 TacticalOverlay가 함께 쓰게 했습니다(계산 내용과 공격 판정은 같음). main 병합/체크인은 수행하지 않습니다.

이동 연출에는 의도적으로 PlayerController와 EnemyController의 UnitHop 진행률 전달 및 SmoothStep 보간이 포함되어 있습니다. 이동 시간과 목적지는 유지하고 출발·도착을 부드럽게 합니다. UnitHop을 꺼도 SmoothStep 이동은 유지됩니다.

## 팀원과 연결

기존 메서드·직렬화 필드 이름은 유지합니다. UI를 연결하기 위해 UnitStats, TurnManager, EntitySpawner를 수정할 필요는 없습니다. UnitStatsUIBridge는 플레이어 생성 후 자동 연결하며, 명시적으로 연결할 때는 `bridge.Bind(player.GetComponent<UnitStats>())`를 사용합니다. 이동 경로는 Player 프리팹의 PathVisualizer가 월드 공간에 표시합니다. 적 체력은 UnitHealthBar, 적 대상 판정은 TacticalOverlay, 실제 타깃 테두리는 TargetMarkers가 담당합니다. 경로와 목적지 설정은 TACTICAL_UI.md를 참고하세요.

- HP: UnitStatsUIBridge가 PlayerController의 UnitStats를 찾고 HealthChanged를 구독합니다. 체력은 실제 값입니다.
- 스탯: UnitStatsUIBridge가 CharacterAttributes.AttributesChanged, EquipmentManager.EquipmentChanged, PlayerProgression.ProgressChanged/LevelChanged를 구독해 StatsWindow를 갱신합니다. 예전 `hud.SetStats(hp, attack, defense)`는 더 이상 호출하지 않습니다.
- 마나: UnitStatsUIBridge가 UnitStats.ManaChanged를 구독해 `hud.SetMana(currentMana, maxMana)`를 호출합니다. HP처럼 현재값/최대값으로 바를 갱신합니다. 최대값이 0이면 `MP -- / --`와 빈 바를 표시합니다. 실제 마나 소모·회복 로직은 UI에서 처리하지 않습니다.
- 아이템: `hud.SetInventory(InventoryDisplayItem[])`로 최대 30칸(6×5)의 표시 데이터를 전달합니다. `InventoryUIBridge`가 `PlayerInventory`의 보유 상태를 표시하고, 사용·장착·해제·버리기는 `InventoryActions`로 연결합니다. 드래그로 묶음 합치기와 핫바 등록을 지원합니다. 버리기는 선택한 묶음을 제거하며 월드에 아이템을 생성하지 않습니다.
- 스킬 목록: `hud.SetAvailableSkills(UISkillData[])`로 플레이어가 배정 가능한 스킬만 전달하세요. 이후 목록에서 사라진 스킬은 슬롯에서도 해제됩니다.
- UISkillData는 스킬 정의 데이터입니다(표시 정보 + 클래스, 습득 조건, 효과, 사거리, MP, 재사용 대기). Create > Abyss > UI > Skill Display에서 만들 수 있습니다. 스킬창 설명은 위 "스킬창 (K)"를 보세요.
- 스킬 실행: `SkillUIBridge`가 `hud.skillRequested`를 `PlayerSkills.TryUse`에 연결합니다. 새 효과는 `PlayerSkills.IsConnected`와 `TryUse`에 추가합니다. 마나·턴·해금 조건은 PlayerSkills가 최종 검증합니다.
- 쿨타임: 게임이 `hud.SetSkillCooldown(skillId, remaining, duration)`을 갱신합니다. UI는 시간을 직접 줄이지 않습니다.
- UI 창 상태: `hud.windowVisibilityChanged`와 `hud.IsWindowOpen`을 사용할 수 있습니다.

데모의 sample.* 스킬과 아이템은 **화면 확인용**이며 공격 효과/아이템 효과가 없습니다. 퀘스트·스킬창의 실제 데이터와 인벤토리 내부 장비 기능은 별도 연결 대상입니다. 스킬을 배정했다고 게임의 능력을 해금하지 않습니다.
SAVE & EXIT는 현재 메인 메뉴 복귀이며 저장하지 않습니다. LOAD GAME은 슬롯 파일 존재 여부를 확인하고 로드 요청을 남기지만 실제 게임 데이터 복원은 아직 연결되지 않았습니다.
기준 해상도 1600×900의 가로 PC 화면용입니다. UI 라벨은 영어이며 한글 적용 시 한글 글꼴을 교체하세요.

## 검증

씬을 먼저 저장한 다음 **Abyss UI > Validate UI**를 실행합니다. 편집 모드에서는 Play 모드로 진입합니다. 플레이어가 이동하지 않는 자기 턴에 실행하세요.
임시 HUD로 슬롯 배정, 1~9 키, I/J/C/K, 닫기 버튼, 스탯·인벤토리 동시 열기, 인벤토리·스킬 교체, 퀘스트 전면/어두운 배경, Esc 메뉴/Continue, 입력 차단, 쿨타임 공유, HP 이벤트, 마나·아이템 표시를 검사합니다. Inspector에서 바꿀 수 있는 위치·크기는 고정 수치로 검사하지 않습니다.
실제 턴 넘기기, 저장/불러오기, 씬 전환 및 전체 게임 플레이를 자동 검증하는 도구는 아닙니다. 이동 중 UI 위 커서, 전투 경로 표시, 게임오버 버튼은 별도로 플레이 확인하세요.
결과: Logs/abyss-ui-checks.txt.

스탯창은 DungeonScene을 열고 저장한 다음 **Abyss UI > Validate Stats Window**를 실행합니다. 프리팹·씬 참조와 씬 오버라이드를 확인하고, Play 모드에서 실제로 생성된 플레이어로 + / - / APPLY, 창 닫기 취소, 레벨업·최대 레벨, 상한 30, 포인트 부족, APPLY 반복, 장비 교체 사거리, 데미지·회복 숫자를 검사한 뒤 Play 모드를 끝냅니다. 검사 중 레벨·능력치·적 체력을 바꾸지만 Play 모드 안에서만 바뀝니다. 결과: Logs/stats-window-checks.txt.

## 아트 출처

기존 Abyss Dungeon 에셋 팩과 프로젝트의 커스텀 아이콘·로고를 함께 사용합니다. 실제 연결된 아트는 각 프리팹의 Image/SpriteRenderer 참조로 확인하세요. 같은 파일을 중복 수입하거나 기존 .meta를 새로 만들지 않습니다.
