# 인벤토리 아이템

- ItemData: 이름·아이콘·설명·종류·중첩 한도. 장비 수치는 기존 EquipmentItemData 참조.
- PlayerInventory: Player 프리팹의 보유 슬롯. Add는 못 넣은 수량, Remove는 제거한 수량을 반환.
- InventoryTestItems: Player 프리팹의 테스트 지급 컴포넌트. 새 플레이어마다 한 번 지급한다. 끄면 지급하지 않는다.
- InventoryUIBridge: AbyssHUD의 UnitStatsUIBridge.Bound를 통해 생성된 플레이어를 연결한다.
- InventorySlotView: 30개 슬롯의 툴팁, 드래그, 장비 더블클릭. 클릭 상세 정보는 기존 HUD 기능을 사용한다.
- InventoryActions: Player의 기존 UnitStats, EquipmentManager, TurnManager를 호출한다.
- ItemContextMenu: 장비는 EQUIP / DISCARD / CANCEL, 소비템은 USE / DISCARD / CANCEL. 쓸 수 없는 메뉴는 비활성화된다. 핫바 등록은 드래그를 사용한다.
- ItemHotbar: 등록할 칸 클릭 또는 숫자키 1~9, ESC 취소. 등록 후 클릭/숫자키로 사용한다.

테스트 목록: 포션 12개(최대 묶음 99개), 검 2개(각각 한 칸), 퀘스트 열쇠 1개.
추가 장비 확인용으로 Basic Ring, Iron Helmet, Leather Armor, Leather Boots를 한 개씩 지급한다. 수치는 초기 확인용이며 Equipment 에셋에서 조정한다.
Project의 Assets/GameData/Items에서 에셋을 수정하고, Player 프리팹의 Inventory Test Items 목록에서 지급량을 변경한다.
새 아이템은 Create > AbyssRPG > Inventory Item으로 만든다.

툴팁 외형은 AbyssHUD 프리팹의 Item Tooltip에서 수정한다. 기존 UI 스프라이트를 재사용한다.
포션은 20 HP 회복. 최대 체력이면 소비하지 않는다. 이동/행동 중, 적 턴, 사망 상태에서는 사용/장착할 수 없다.
음식(Food 폴더)은 즉시 회복하지 않는다. 먹은 턴은 세지 않고, 그다음 행동이 끝난 턴부터 나눠 회복한다. 고기와 계란은 HP, 과일은 MP를 회복한다. ItemData의 Recovery Total Hp / Mp는 총량, Recovery Turns는 턴 수다. HP와 MP는 따로 세며 같은 자원의 새 음식만 남은 회복을 덮어쓴다. 해당 자원이 가득 차 있으면 소비하지 않는다. Player 프리팹의 Player Food Recovery가 처리하고, 남은 회복은 HP/MP 바의 Forecast 이미지에 흐리게 표시된다. 색은 AbyssHUD 프리팹의 HP/Forecast, Mana/Forecast의 Image Color에서 바꾼다.
사용·장착에 성공한 경우에만 한 턴을 소비한다. 등록은 턴을 소비하지 않는다.
장비를 교체하면 새 장비가 있던 슬롯에 이전 장비를 돌려준다. Player의 Inventory Actions > Equipment Items에 반환용 아이템 에셋을 등록해야 한다.
장착/교체 후 인벤토리창은 유지된다. 인벤토리만 열린 상태에서는 이동 가능하며, UI 위의 마우스 클릭은 월드로 전달하지 않는다. 다른 창의 이동 차단과 이동 중 장착 제한은 유지한다.
목록에 이전 장비가 없으면 손실을 막기 위해 교체를 거부한다. 기존 검·창·방패는 등록돼 있다.
장비칸은 캐릭터 왼쪽에 Helmet / Body / Pants / Boots, 오른쪽에 Ring / Ring2 / Necklace / Bag, 아래에 Weapon / OffHand 순서다. 기존 enum 값 0~5를 유지하고 새 부위는 뒤에 추가했다.
반지는 어느 반지칸에도 드래그할 수 있다. 더블클릭/우클릭 장착은 빈 칸을 먼저 채우고, 두 칸이 차 있으면 첫 번째 칸을 교체한다. 두 칸의 능력치는 각각 합산한다.
확인용 바지·목걸이·가방을 한 개씩 추가하고 반지는 두 개 지급한다. 가방 장착은 현재 인벤토리 크기를 늘리지 않는다. 바지는 기존 갑옷 심볼을 재사용하며 툴팁으로 부위를 확인한다.
EquipmentSlotView는 실제 장착 아이콘을 밝게, 빈 칸의 안내 아이콘은 흐리게 표시한다. 맞는 칸으로 드래그하면 장착하며, 장착된 칸 더블클릭은 한 턴을 사용해 가방으로 돌려준다. 가방이 가득 차면 해제하지 않는다.
InventoryUIBridge가 EquipmentChanged를 구독해 갱신한다. 장비 10칸의 방어력·명중·치명타·회피·관통 보너스는 CharacterStatCalculator에 합산한다. 블록 가능 조건은 기존 무기/보조 규칙을 유지한다.
인벤토리는 중앙 정렬된 가로 6×세로 5의 정사각형 30칸이며 PlayerInventory 용량도 30칸이다. 바깥 창은 전체 높이를 유지하고 장비칸의 고정 이름은 숨긴다. 수량은 아이템 그림 오른쪽 아래 가까이에 작은 숫자로 표시하며 x 접두사는 붙이지 않는다. 1개일 때는 숫자를 숨기고, 아이템 정보창에는 수량을 표시하지 않는다. 빈 장비칸에는 정보창이 뜨지 않는다.
편집은 INVENTORY [I] > Inventory Viewport > Inventory Layout 아래 Equipment Content / Inventory Content에서 한다. 제목과 슬롯은 각 Content와 함께 움직인다. 스크롤과 마스크는 사용하지 않는다. InventoryLayoutFit은 사용 가능한 창 크기에 맞춰 내부 전체를 균등 축소하며 큰 창에서는 원래 크기를 유지한다. 위치는 덮어쓰지 않는다. 여백은 Inventory Viewport의 RectTransform에서 조절한다.
아이템 툴팁은 ItemTooltipText에서 실제 아이템/장비 데이터를 읽어 이름·부위·능력치·설명 순서로 구성한다. 가운데 정렬과 여백은 Item Tooltip 프리팹 설정이며 높이는 문장 길이에 맞춘다.
핫바에는 소비 아이템을 등록하며, 소진 시 아이콘을 흐리게 하고 x0을 표시한다. 동일 아이템을 다시 얻으면 그대로 사용할 수 있다.
같은 아이템 칸으로 드래그하면 최대 묶음까지 합치며, 초과분은 원래 칸에 남는다. 빈 칸은 이동, 다른 아이템은 자리 교환한다.
소비 아이템을 핫바로 드래그하면 바로 등록한다. 가방 수량과 턴은 소비하지 않는다. 장비 더블클릭은 EQUIP과 같은 장착/교체 기능을 호출한다.
드래그 도중 창을 닫거나 유효하지 않은 곳에 놓으면 아이템은 원래 칸에 남는다.
월드에 버리기·줍기·저장은 아직 연결하지 않았다. 씬 재시작 시 보유 목록과 핫바 등록은 초기화된다.
DISCARD는 선택한 인벤토리 칸의 묶음을 삭제하고 한 턴을 소비한다. 바닥 오브젝트를 만들지 않는다. 퀘스트 아이템은 버릴 수 없으며 CANCEL은 메뉴만 닫는다.
shelve 24의 데이터/중첩 구조를 참고했으며 shelve 전체를 적용하지 않았다.

## 오브 · 책 (2026-11-25)
- 오브(AssetCatalog/Orbs 49종): 반지 장신구 → 마법사 보조무기. 장비 칸이 OffHand(보조)로 바뀌었고 상점에서는 마법사 분류로 판다. 수치는 그대로다.
- 책(AssetCatalog/Grimoire 49종): 보조무기 → 소비 아이템(최대 9개 묶음). 읽으면 한 턴을 쓰고, 쓸 수 없으면(초기화할 스킬 없음) 소비하지 않는다.
  - 줄(R)마다 효과가 정해져 있다: R0 힘의 책(STR 추가 +1), R1 민첩의 책(AGI 추가 +1), R2 체력의 책(VIT 추가 +1), R3 지혜의 책(WIS 추가 +1), R4 통찰의 책(PER 추가 +1), R5 깨달음의 책(Skill Point +1), R6 망각의 책(스킬 초기화). 칸(C, 재질 그림)은 효과와 상관없다.
  - 능력치 책은 기본 능력치가 아니라 장비 보너스처럼 '추가 능력치'로 더한다(CharacterAttributes.AddBookBonus → EquipmentManager.GetAttributeBonus). 장비 착용 조건·마일스톤에는 세지 않고, 스탯창의 +N(장비 추가 수치)에 합쳐 보인다. 상한 없음. 저장 파일의 bookBonuses에 남는다. 스킬 초기화는 시작 스킬을 뺀 배운 스킬을 모두 잊고 그 비용만큼 Skill Point를 돌려준다(PlayerSkills.ResetLearnedSkills).
  - 효과는 ItemData의 Book 항목(Raises Attribute, Book Attribute, Book Attribute Amount, Book Skill Points, Resets Skills)에서 바꾼다. 상점(TownGeneralStore)은 R0C0~R6C6 일곱 권을 공용으로 판다: 능력치 300, 깨달음 500, 망각 150.
