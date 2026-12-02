# 项目长期约定

## 协作方式（用户明确要求，务必遵守）

- Agent用人类语言回复客户，不要机械套话。
- 用可验证的数据定位问题（读文件、加日志、跑工具），不要靠猜。
- 不记录历史变更，不记录坑，不做回退兼容。
- 不在代码中写注释，方法/变量名要能直接表现功能特征。
    新增/改写代码不写注释，原样复制保留客户端内容。
- 执行代码修改前先汇报本轮修改的任务目标，阶段性进展（阶段1/2/3...）。

## 参考资源

- 客户端侧-用于作为权威参考：/test/Open-Warcraft3
    主要目的是通过挖掘客户端源码，更好的在Extract工程转换Godot资源，更好的在Wiki工程用Godot版资源还原效果。
    如果效果不对，就需要深挖本工程的数据加载，Extract工程从数据层面和本工程对齐。
- HiveWE版本地图编辑器-参考地图编辑：/test/HiveWE
- ET框架，使用Unity做的ECS网络游戏框架实现：/test/ET
- SekiaWorld，基于ET框架的Godot实现：/test/SekiaWorld
- test目录：用于存放参考项目或临时资源

## 项目目标

- 制作一款基于Godot的War3编辑器Editor和启动器Launcher
- 每个项目都有独立的Git管理
- Extract工程：将暴雪资源解压为Godot资源，封装为extract.pck
    1. 尽可能的将资源拆的细碎，便于灵活组装。
    2. 导出内容：shader、glb模型、.tscn、贴图、材质、动画、动画库、状态机、粒子特效
    3. 暂时代管生成.gmap地图文件的任务，文件中也需要将暴雪资源转换为Godot资源。
- Editor工程：是地图编辑器，依赖于extract.pck
    可以打开.gmap文件进行编辑、保存
    单位/可破坏物/技能/效果编辑界面能提供文本形式资源预览的功能。
- Launcher工程：是Godot启动器，是客户端侧的”Godot+对战“删减版。
    1. 加载.gmap地图文件运行游戏。
    gmap地图文件有问题时需要修改Extract工程，重新导出gmap地图文件。
    2. 与Extract工程的配合
    自身不持有美术资源，依赖于extract.pck。
    所有配置类的数据都通过Extract工程导出C#文件读取。
    遇到美术资源/配置数据问题时需要修改Extract工程的导出代码后重新导出pck。
    3. 与客户端侧的配合
    逻辑应与客户端侧趋同，尽量用一样的文件名、类名、方法名、逻辑，仅在”Godot+对战“相关表现出差异。
        加载流程，既先做什么后做什么应一致。
        UI、动作、特效、相机参数等画面表现应与客户端侧一致。
        对战逻辑与客户端侧表现一致，不接入电脑玩家只支持纯手动操作。
    4. 每次提交前都要先检查改动内容是否否和工程的定义、参照客户端侧没有原创内容、文件与客户端侧一一对应。
    5. 注意，客户端侧同路径存在同名代码文件时，要根据代码与客户端侧内容对比写首行注释：
            //重构情况：原样复制
            //重构情况：同名同路径修改
    6. 一阶段重构目标(已完成)：Godot层只负责渲染表现，Sim层负责逻辑，将代码中的逻辑与表现拆分出来。
        Godot层：
            渲染数据（包括UI）、Godot对象 → GameCore
        Sim层：
            客户端侧剥离掉渲染之后的内容和Sim层应该等价。
            客户端有对应，原样复制或者剥离掉渲染。 → Sim/ClientSrc
            客户端Jass经济转C# → Sim/JassEconomy
                客户端Jass目录：GameCore/L3_Simulation/Simulation/Jass
            客户端无对应的自有逻辑，属于Launcher的东西 → Sim/Local
            宿主适配 → Sim/Adapters
            客户端功能删减：无RPG/电脑玩家AI，界面仅保留地图选择/地图加载/游戏/游戏结算。
                准确的说，全流程内容范围是客户端打开test/map_w3x目录下的官方对战地图能体验到的内容。
                Launcher要做到等价，就是打开test/map_gmap目录下对应的gmap地图，获得一致的表现。
            Sim层可以单独执行无渲染窗口的游戏。
        其他规则：
            单一数据源：一个类型只有一个定义处，一个数值只有一个计算处；Godot 需要同形状数据时引用 Sim 类型，不复制。
            Sim/Probe：针对性测试代码，用完了没必要留着的话就删除。
            Sim/Runner：Sim层启动入口
        
        Godot渲染分离方案：用组合方式读取。1:1 实体用 SimulationId → UnitSceneComponent 注册表；
                                    全局系统用单个 FogOfWarRenderer/WeatherRenderer 消费 Sim 状态；
                                    瞬态效果用事件触发。
            坐标换算放在边界：渲染器把世界坐标转成地图坐标再查 Sim 雾；不要用继承覆盖查询方法。
            所以迷雾的正确形态是：Sim.FogOfWar（唯一判定）+ FogOfWarRenderer（只画它给出的掩码）。
    7. Bug修复相关
        先定位Bug，找到与客户端直接的实现差异，向客户端靠齐。
        与美术资源相关的问题要先修改Extract工程代码重新导出。
    8. 功能测试
        增加测试用途的gmap和秘籍
    9. 二阶段重构目标：对Launcher进行ECS改造，参考ET框架和SekiaWorld   
        状态同步
        表格数据直接读C#
        Godot原生UI

## 执行脚本
    extract.command 用于打包extract.pck
    RunEditor.command 运行Editor
    RunLauncher.command 运行Launcher