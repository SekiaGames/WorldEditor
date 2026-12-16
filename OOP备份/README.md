﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿# OOP备份

存放**尚未实体化**的 War3 逻辑（普通 class 形状）的当前快照，用于评估迁移工作量。已放回 Launcher 的：Entity/Component/Event、enum、static class（扩展方法）、struct、不可变数据常量（`[StaticField]` readonly）。本目录不再收录 enum 与 static class。

文件 2 个、总行数 77 行（仅 .cs，按行计数）。其中普通类 3 个（含多类文件）；文件数只在“整个类被删掉”时才下降，类内行为外迁只影响行数。

## 最大的 12 个文件

- `Packages/Model/Share/War3Unit/Command/War3BuildQueryMessages.cs` — 42 行
- `Packages/Model/Share/War3Unit/Command/War3PathMessages.cs` — 35 行

无。


## 按区域统计

### 运行时技能装配（Simulation/Configuration）（0 个，0 行）


### 视图层（ModelView/Client/GameView）（0 个，0 行）


### 路径镜像（Src/Core/Pathing）（0 个，0 行）


### 世界门面（Src/Core/World.cs）（0 个，0 行）


### Jass 引擎门面（JassEconomy）（0 个，0 行）


### 技能与 Buff（Src/Skills）（0 个，0 行）


### 能力（Src/Abilities）（0 个，0 行）

### 单位（UnitLegacy 分片）（0 个，0 行）


### 资源（Src/Resources）（0 个，0 行）


### 订单族（Src/Orders）（0 个，0 行）

### 其它（2 个，77 行）

- `Packages/Model/Share/War3Unit/Command/War3BuildQueryMessages.cs` — 42 行
- `Packages/Model/Share/War3Unit/Command/War3PathMessages.cs` — 35 行

## 边界与未完成项

- 协议消息（`War3BuildQueryMessages.cs`、`War3PathMessages.cs`）中的 `C2M_War3BuildQuery`、`M2C_War3BuildQuery`、`M2C_War3UnitPath` 是 MemoryPack/ET `MessageObject` 协议 DTO，`ProtoMessageAnalyzer` 强制 `partial class` 且继承 `MessageObject`，明确作为 Share 协议边界保留并继续计入快照，不属于战斗/经济规则；其余未纳入本快照的普通类审计与边界见 `War3Sim的oop残余.md`。
- NativeMirror 普通类已清零：`CAbility` 改为 `Entity` 并由 `EntityRef<CAbility>` 持有，`AbilityOwnerContext`/`NativeAgentContext` 改为 struct。
- 非协议普通类边界已清零：`EventContext` 已改为 `Entity`（保留池化与显式字段快照），`MpqArchive` 已改为 `Entity`（委托访问器收进 struct）；当前仅保留 3 个协议 `MessageObject` DTO 普通类。
- `Ability` / `ObjectDataAbility` 已改为接口契约，不再计入普通类快照；`AbilityAspect` 直接实现 `ObjectDataAbility`，持有未挂接状态与 `AbilityRuntimeKind`，Buff 通过 `IsBuffKind` 区分，`Runtime*Ability` 普通类与 `AbilityAspect.Runtime` 直连均已移除。`COrder` 已改为接口并由 `OrderEntity : Entity` 实现。
