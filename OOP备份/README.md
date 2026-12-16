﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿# OOP备份

存放**尚未实体化**的 War3 逻辑（普通 class 形状）的当前快照，用于评估迁移工作量。已放回 Launcher 的：Entity/Component/Event、enum、static class（扩展方法）、struct、不可变数据常量（`[StaticField]` readonly）。本目录不再收录 enum 与 static class。

文件 0 个、总行数 0 行（仅 .cs，按行计数）。其中普通类 0 个（含多类文件）；文件数只在“整个类被删掉”时才下降，类内行为外迁只影响行数。

## 最大的 12 个文件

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

### 其它（0 个，0 行）

## 保留层（不计入快照）

- ET 协议消息：`War3BuildQueryMessages.cs`（`C2M_War3BuildQuery` / `M2C_War3BuildQuery`）与 `War3PathMessages.cs`（`M2C_War3UnitPath` / `War3UnitPathInfo`）必须继承 `MessageObject` 以通过 `ProtoMessageAnalyzer`，属于网络协议 DTO 保留项。
- 原生订单镜像：`COrder.Execution.cs` 中的 `COrder` / `COrderPoint` / `COrderTarget` 声明保留原生订单布局与继承形状，订单数据与执行行为已迁入 `COrderState` / `COrderDataSystem` / `COrderTargetDataSystem` 等系统；按订单镜像保留项处理。
- 能力装配类型边界：`Ability.cs`、`ObjectDataAbility.cs`、`ObjectDataBuff.cs` 仅保留类型身份、构造函数与 `ref` 英雄属性/接口属性；能力状态与行为已迁入 `AbilityUnattachedState`、`AbilityAspect`、`AbilityFacadeSystem`、`ObjectDataAbilityFacadeSystem`、`ObjectDataBuffFacadeSystem` 与工厂系统。由于 ET 分析器 `ET0111` 禁止普通/组件成员直接持有 Entity 类型、`ET0003` 禁止 Runtime 能力类继承 Entity 子类，且全量类型引用超过 6,900 处、类型判断超过 500 处，这三个类型作为能力装配边界保留，不再作为待消除普通类统计。
