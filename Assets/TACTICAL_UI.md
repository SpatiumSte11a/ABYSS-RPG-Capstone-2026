# 월드 이동 경로 · 적 체력 · 타깃 표시

## 이동 경로

- Player 프리팹의 `PathVisualizer`가 `SpriteRenderer` 점들을 풀링하여 월드 공간에 표시합니다. LineRenderer 방식은 사용하지 않습니다.
- 실제 플레이어 위치 → 이동 중인 CurrentCell → QueuedPath 순서로 표시합니다.
- 이동 중에는 기존 경로 큐를 읽고, 마우스 미리보기는 `PlayerController.GetMovementPreview()`를 호출해 기존 경로 계산을 재사용합니다.
- 지나온 점은 사라지고, 경로가 바뀌면 갱신됩니다. 이동이 끝나면 예약 경로 표시를 지우고 현재 커서의 미리보기로 돌아갑니다.
- 전투 미리보기는 먼 타일을 가리켜도 경로의 첫 칸만 표시합니다. 실제 클릭 시에도 그 한 칸만 이동합니다. 점은 Combat Opacity로 연하게 표시합니다.
- `DestinationHighlight`는 목적지 테두리와 벽 위 빨간 표시를, `PathTileHighlight`는 예약된 이동 경로의 중간 타일 표시를 담당합니다.
- Sorting Layer는 World, Order는 2입니다. 캐릭터와 안개보다 아래에 표시됩니다.
- Canvas 방식의 경로 그리기는 사용하지 않습니다. `GridOverlayGraphic`에는 적 선택에 필요한 참조 검색과 마우스 타일 계산이 남아 있습니다.
- 경로 점 하나의 모양은 `Assets/Prefabs/PathDot.prefab`입니다. 그림·그리는 순서(Sorting Layer World, Order 2)·머티리얼은 이 프리팹에서 고칩니다.
- 점 크기·간격·색·전투 중 투명도는 Player 프리팹 맨 위 오브젝트 > PathVisualizer의 Size, Spacing, Color, Combat Opacity에서 고칩니다. 색은 코드가 매번 덮어쓰므로 프리팹의 Color는 바꿔도 반영되지 않습니다.

## 적 체력

- 각 해골 프리팹의 `UnitHealthBar` 컴포넌트가 게임 시작 시 체력바 프리팹을 머리 위에 띄웁니다. 플레이어에는 붙이지 않습니다.
- 새 적에 붙일 때: 적 프리팹 맨 위 오브젝트에 `UnitHealthBar`를 추가하고, Bar Prefab에 `Assets/Prefabs/UnitHealthBar.prefab`을 넣고 Height를 정합니다. Stats는 붙이는 순간 자동으로 연결됩니다.
- 높이(Height): 적 프리팹을 열고 맨 위 오브젝트를 선택하면 Scene 뷰에 노란 상자로 체력바 위치가 보입니다. UnitHealthBar 아래 **Fit Height To Head** 버튼을 누르면 그림 시트의 모든 프레임 중 머리가 가장 높은 곳 + 2픽셀로 자동으로 맞춥니다. 결과는 Height 칸에 저장되고 Ctrl+Z로 되돌릴 수 있습니다.
- 모양: `UnitHealthBar.prefab` 하나만 고치면 모든 적에 반영됩니다. `Frame`(테두리)과 `Fill`(채움)의 Sprite Renderer > Size로 크기를 바꿉니다. 프리팹에 보이는 Fill 길이가 체력 100%입니다. 프리팹 맨 위의 `HealthBarView`가 Fill을 줄입니다.
- 그림은 `Assets/Art/AbyssDungeon/UI/HealthBar`의 `HealthBarFrame.png`(9-슬라이스 테두리 1픽셀)와 `HealthBarFill.png`(왼쪽 기준점)입니다.
- 적이 안개 속에 있으면 적과 함께 숨겨집니다. `UnitHealthBar` 컴포넌트를 끄면 체력바도 숨겨집니다.

## 타깃

- AbyssHUD 프리팹의 `Tactical Overlay`가 마우스를 올린 적(`Target`)과 전투 중 내 턴에 공격할 수 있는 적(`Attackable`)을 찾습니다. 공격 가능 범위는 실제 공격과 같은 `PlayerController.GetAttackRange()`와 `CombatSystem.IsInAttackRange()`(대각선·모서리 포함한 정사각형)를 쓰므로 무기를 바꾸면 바로 따라갑니다. 시야(안개), 적 생존, 내 턴·행동 가능 조건은 그대로입니다. 화면에는 직접 그리지 않습니다.
- `TargetMarkers`가 그 적들의 발밑(월드 공간, 유닛 그림 아래)에 `TargetMarker.prefab`을 띄웁니다. 마우스를 올린 적은 주황(Hover Color), 공격 가능한 적은 빨강(Attackable Color)입니다.
- 적 정보 툴팁(EnemyInfoTooltip)도 같은 `Target`을 씁니다.
- GridOverlayGraphic은 마우스 칸 계산과 안개 확인에 사용되므로 유지합니다.
- 게임 경로 계산 검사는 `Abyss UI > Validate Tactical Path`로 실행합니다.
