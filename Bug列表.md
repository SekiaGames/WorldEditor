

我先系统扫一遍 Launcher 的命令、UI、Sim 接口里的占位实现和 TODO 标记，再按“对战范围内需要补齐 / 范围外可保留”分类。

有，而且不止一处。我按“命令卡/UI 桩”和“Sim 宿主钩子漏接”两类查了一遍，下面是可验证的结论（都在主 `Launcher` 仓库，43 项探针覆盖不到这些）。

## 一、和复活桩同类的 UI/命令桩

**1. 夜精灵「缠绕金矿」完全没接（影响扩张）**
- 命令卡会把 Aent 映射成 `EntangleGoldMine`：[CommandCardBuilder.Abilities.cs:134](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L4_Composition/Game/UI/CommandCardBuilder.Abilities.cs#L134)，Launcher 只在白名单里认识它：[NativeCommandExecution.cs:24](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Input/NativeCommandExecution.cs#L24)。
- 但 `War3CommandInteractionComponent` 没有对应分支（客户端在 [War3CommandInteractionComponent.cs:234](file:///Volumes/Data/Work/WorldEditor/test/Open-Warcraft3/GameCore/L4_Composition/Game/Input/War3CommandInteractionComponent.cs#L234) 处理），Sim 也缺 `EntangleGoldMine` 和建造完成自动缠绕（客户端 [JassGameNatives.cs:1330](file:///Volumes/Data/Work/WorldEditor/test/Open-Warcraft3/GameCore/L3_Simulation/Simulation/Jass/JassGameNatives.cs#L1330)）。
- 后果：点按钮后点金矿没有任何订单；新造的树不会自动缠绕，小精灵无法采分矿。开局主矿由 `MeleeSetup` 直接替换成 `egol`，所以只表现为“不能扩张”。

**2. 盟友面板「共享视野」「共享单位」是纯 UI**
- 勾选只写本地掩码：[War3GameScene.Players.cs:288](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Scenes/War3GameScene/War3GameScene.Players.cs#L288)。
- `_visionMasks`/`_controlMasks` 除对话框回显外无人读取；`ShareUnitControl` 只看地图 Force 的共享控制位（[War3GameScene.Players.cs:238](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Scenes/War3GameScene/War3GameScene.Players.cs#L238)），`World.PlayerVisionSharingQuery` 从未赋值（[World.cs:215](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/Src/Core/World.cs#L215)）。
- 后果：勾选后视野、控制权都不变。

**3. 顶部栏「聊天」按钮是隐藏桩**
- FDF 聊天按钮被隐藏并禁用：[GameHudScreen.cs:302](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/UI/GameHudScreen.cs#L302)，自绘栏也把 Chat 标灰（[TopBarFrame.cs:67](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/UI/TopBarFrame.cs#L67)）。聊天功能本身可用（Enter 输入），缺的只是按钮入口，注释也过期了。

**4. 小地图营地脉冲**
- [GodotUiRenderDevice.cs:205](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/UI/GodotUiRenderDevice.cs#L205) 恒返回 false，退化成静态营地图标（只缺脉冲动画，不算功能缺失）。

## 二、Sim 宿主钩子漏接（技能/机制静默失效）

Launcher 的 `JassRuntimeHost` 只接了客户端构造函数里的一部分 World 钩子（[JassRuntimeHost.cs:28](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/JassEconomy/JassRuntimeHost.cs#L28)）。对照客户端同一段（[JassGameNatives.cs:1521](file:///Volumes/Data/Work/WorldEditor/test/Open-Warcraft3/GameCore/L3_Simulation/Simulation/Jass/JassGameNatives.cs#L1521)），以下没接，且都能在 melee 里触发：

| 缺口 | 实际后果 | 证据 |
|---|---|---|
| `CanRootAncient` | 夜精灵古树拔起后无法重新扎根（`?.Invoke != true` 直接结束订单） | [RuntimeRootAbility.cs:95](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRootAbility.cs#L95) |
| `ConsumeTreesInRange` | 丛林守护者「自然之力」`CheckCanTarget` 恒 false，技能无法施放 | [RuntimeNightElfHeroAbilities.cs:114](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNightElfHeroAbilities.cs#L114) |
| `DestroyTreesInRange` | 死亡凋零不摧毁树木 | [RuntimeClassicHeroAbilities.cs:165](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicHeroAbilities.cs#L165) |
| `TransmuteGoldAward` / `TransmuteResourceAward` | 炼金术士「点金术」照常杀怪但不给金币 | [RuntimeTransmuteAbility.cs:46](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTransmuteAbility.cs#L46) |
| `PillageResourceAward` | 兽族「掠夺」不产资源 | [RuntimePillageAbility.cs:43](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimePillageAbility.cs#L43) |
| `CreateVolcanoDestructable` / `DamageDestructablesInRange` | 火焰领主「火山」不生成火山、不破坏周围可破坏物 | [RuntimeVolcanoAbility.cs:123](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/ClientSrc/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVolcanoAbility.cs#L123) |
| `PlayerVisionSharingQuery` / `UnitVisionRefresh` / `SharedSpellsQuery` / `AllianceQuery` / `SharesExperience` | 联盟关系在单位级仍按“同队”判断，共享视野/法术/经验不随面板生效 | 客户端在构造函数统一接到 `PlayerAlliance` |
| `UnitTypeChanged` / `AbilityAdded` | 变形或换类型后科技加成/技能可用性不重算 | 客户端对应回调 |
| `ResumeHarvestRequest` | 运输船卸下工人后不自动续采 | [JassGameNatives.Harvest.cs:49](file:///Volumes/Data/Work/WorldEditor/Launcher/Sim/JassEconomy/JassGameNatives.Harvest.cs#L49) 已实现，只差挂接 |

`InventoryCapacityQuery`/`OccupiedInventorySlotsQuery` 也默认 0，但目前只被 `CMoveReq` 诊断路径使用，暂列低优先级。

## 三、注释写着“待补”但实际已实现（属于过期注释）

- `OrderImmediate` 头注“自动伐木待补”：已实现 `FindHarvestTree`。
- `Construction`/`ItemUsePlacement` 的“物品建造待补”：Godot 侧 `TryGetInventoryItemBuildRawcode` 已走通。
- `AllianceControl` 的“救援单位待补”：中立可救援单位属战役范围，melee 外。

## 四、确认不是桩

- `IsReignOfChaos => false`：[Lifecycle.cs:981](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Scenes/War3GameScene/Lifecycle.cs#L981)，TFT 客户端有意固定。
- `FogViewBridge.Update/Advance` 为空：[FogViewBridge.cs:98](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Scenes/War3GameScene/FogViewBridge.cs#L98)，迷雾实际在 Sim `World` 内推进。
- Esc 菜单存档/读档/帮助/重开被隐藏，属范围外。
- 触屏/安卓指令、AutoPickup、SelectionRecallHistory、UnitPanelGate 未搬，均为安卓专用。

## 建议修复顺序

**P0（直接破坏 melee 玩法）**：缠绕金矿（UI + Sim + 建造完成自动）、古树扎根、自然之力、点金术、掠夺。  
**P1**：共享视野/单位、死亡凋零烧树、火山。  
**P2**：`UnitTypeChanged`/`AbilityAdded`/`ResumeHarvestRequest` 等边缘刷新。

这些目前没有探针守门。我建议按 P0 一批修，每项补一个 Sim Probe（缠绕后 `egol` 归属与采金、拔起→扎根、自然之力消耗树并出兵、点金术金币增量、掠夺资源增量），再统一跑 43+5 项门禁。要我现在从 P0 开始吗？





# 特效问题 DS做起来比较棘手
英雄脚底光圈和武器上的光圈特效丢失
大法师的普通攻击特效不对
