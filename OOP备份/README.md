# OOP备份

存放**尚未实体化**的 War3 逻辑（普通 class 形状）的当前快照，用于评估迁移工作量。已放回 Launcher 的：Entity/Component/Event、enum、static class（扩展方法）、struct、不可变数据常量（`[StaticField]` readonly）。本目录不再收录 enum 与 static class。

同步时间：2026-12-13（Round 348）；文件 354 个、总行数 45,614 行（按 wc -l）。
其中普通类 547 个（119 个文件含多个类）；文件数只在“整个类被删掉”时才下降，类内行为外迁只影响行数。

## 最大的 12 个文件

- `Packages/ModelView/Client/GameView/UI/GameHudScreen.cs` — 1,228 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Move/MovementExecution.cs` — 1,214 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.cs` — 1,142 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Smoke.cs` — 1,062 行
- `Packages/ModelView/Client/GameView/Camera/War3Camera.cs` — 1,004 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Presentation.cs` — 970 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Ui.cs` — 968 行
- `Packages/Model/Share/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/War3ObjectData.cs` — 955 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/PathCursor.cs` — 686 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Search/SearchEngine.cs` — 681 行
- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 620 行
- `Packages/Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs` — 613 行

## 按区域统计

### 运行时技能装配（Simulation/Configuration）（187 个，16,070 行）

- `Packages/Model/Share/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/War3ObjectData.cs` — 955 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTierThreeUnitAbilities.cs` — 593 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHumanOrcUltimates.cs` — 444 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarlockStateSkills.cs` — 327 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicSummonAndArmorAbilities.cs` — 309 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSystemSkills.cs` — 354 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUndeadHeroAbilities.cs` — 249 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDestroyerAbilities.cs` — 215 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrainAbility.cs` — 243 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAlternateFormAbility.cs` — 181 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHexAbility.cs` — 179 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustSwarmAbility.cs` — 211 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeteorRainAbility.cs` — 108 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRestorationAbilities.cs` — 163 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionSwarmAbility.cs` — 109 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCloudOfFogAbility.cs` — 101 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeImmolationAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeIncinerateAbility.cs` — 164 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMonsoonAbility.cs` — 145 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeShadowStrikeAbility.cs` — 155 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoarAbility.cs` — 109 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellBookAbility.cs` — 164 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMilitiaAbility.cs` — 162 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMirrorImageAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVenomSpearAbility.cs` — 159 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeArmyTemplateAbilities.cs` — 137 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemIllusionAbility.cs` — 100 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSleepAbility.cs` — 107 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentImmolationAbility.cs` — 82 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePurgeAbility.cs` — 119 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicLeashAbility.cs` — 124 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEnsnareAbility.cs` — 115 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBashAbility.cs` — 150 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBloodlustAbility.cs` — 144 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicHeroAbilities.cs` — 108 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThunderClapAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAnimateDeadAbility.cs` — 119 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostNovaAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonArrowsAbility.cs` — 118 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGrabTreeAbility.cs` — 93 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeatCargoAbilities.cs` — 122 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoDamageAbility.cs` — 127 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixFireAbility.cs` — 123 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFaerieFireAbility.cs` — 103 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealAbility.cs` — 104 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInnerFireAbility.cs` — 111 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldAbility.cs` — 120 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDoomAbility.cs` — 105 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTownPortalAbility.cs` — 105 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenHazeAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineOverlayRestoration.cs` — 125 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStampedeAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTranquilityAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBreathOfFireAbility.cs` — 110 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChemicalRageAbility.cs` — 87 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEngineeringUpgradeAbility.cs` — 97 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeResurrectionAbility.cs` — 109 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRainOfFireAbility.cs` — 104 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlackArrowAbility.cs` — 112 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeElementalFuryAbility.cs` — 80 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRegenerationAbility.cs` — 103 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaFlareAbility.cs` — 97 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSilenceAbility.cs` — 86 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDivineShieldAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenBrawlerAbility.cs` — 84 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSoulBurnAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMetamorphosisAbility.cs` — 70 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeColdArrowsAbility.cs` — 106 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStarfallAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCoupleAbility.cs` — 95 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFeedbackAbility.cs` — 102 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNightElfHeroAbilities.cs` — 79 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCommandAuraAbility.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRootAbility.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAncestralSpiritAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRestoreAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDevourAbility.cs` — 80 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAcidBombAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBattleRoarAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClusterRocketsAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaShieldAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingSprayAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarStompAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFireBoltAbility.cs` — 76 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStasisTrapAbility.cs` — 82 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoboGoblinAbility.cs` — 87 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDarkSummoningAbility.cs` — 56 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTimedLifeAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaSpawnSplit.cs` — 83 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeForkedLightningAbility.cs` — 42 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePocketFactoryAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAntiMagicShellAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentinelAbility.cs` — 81 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneAbility.cs` — 59 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemOrbAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttributeModSkillAbility.cs` — 78 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeKaboomAbility.cs` — 54 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePolymorphAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeReincarnationAbility.cs` — 77 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefendAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlamingArrowsAbility.cs` — 75 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCleavingAttackAbility.cs` — 74 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCharmAbility.cs` — 45 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLiquidFireAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTrueSightAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWanderAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLightningShieldAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingWardAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHowlOfTerrorAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInfernoAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaMonsterAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRepairAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackModAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/ItemOrders.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlightGrowthAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCrippleAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEatTreeAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlameStrikeAbility.cs` — 54 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlizzardBuffs.cs` — 55 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhaseShiftAbility.cs` — 45 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCannibalizeAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeParasiteAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStandDownAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionBeetlesAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostBreathAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCurseAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineDepletion.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRevengeAbility.cs` — 18 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWindWalkAbility.cs` — 55 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTransmuteAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrenzyAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWardAbility.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpikedCarapaceAbility.cs` — 31 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoAbility.cs` — 47 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNeutralRegenAbility.cs` — 50 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldRuneAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaRegenerationAuraAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentryWardAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDemolishAbility.cs` — 45 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLifeRegenerationAuraAbility.cs` — 45 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnholyAuraAbility.cs` — 45 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBanishAbility.cs` — 44 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemHealAreaAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBrillianceAuraAbility.cs` — 42 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldDeathAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibilityAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMoonGlaiveAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnsummonAbility.cs` — 34 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEntanglingRootsAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBurningOilAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDecoupleAbility.cs` — 22 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRaiseDeadAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHideAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAuraAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/LocustOrders.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDeathSpawnAbility.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemPlaceMineAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldAbility.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemChangeTimeOfDayAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentInvisibilityAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThornsAuraAbility.cs` — 27 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonAttackAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentAttributeAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlareAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackBonusAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefenseBonusAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostAttackAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveDefenseAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackSpeedBonusAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneBuffTemplateAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeExhumeAbility.cs` — 18 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStunBuffTemplateAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChaosAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEtherealAbility.cs` — 13 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHardenedSkinAbility.cs` — 12 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePillageAbility.cs` — 12 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustAbility.cs` — 10 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGhostAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibleGhostAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicImmunityAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStaticNameAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvulnerableAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxLifeBonusAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxManaBonusAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveFallbackAbility.cs` — 6 行

### 视图层（ModelView/Client/GameView）（54 个，13,892 行）

- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Lifecycle.cs` — 217 行
- `Packages/ModelView/Client/GameView/UI/GameHudScreen.cs` — 1228 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Smoke.cs` — 1062 行
- `Packages/ModelView/Client/GameView/Camera/War3Camera.cs` — 1004 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Presentation.cs` — 970 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Ui.cs` — 968 行
- `Packages/ModelView/Client/GameView/Rendering/War3LoadingScreenRenderer.cs` — 551 行
- `Packages/ModelView/Client/GameView/UI/MapSelectionScreen.cs` — 509 行
- `Packages/ModelView/Client/GameView/UI/AllianceDialogFrame.cs` — 493 行
- `Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs` — 470 行
- `Packages/ModelView/Client/GameView/Input/War3CommandInteractionComponent.cs` — 448 行
- `Packages/ModelView/Client/GameView/UI/QuestDialogFrame.cs` — 388 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Commands.cs` — 373 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Players.cs` — 361 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/SceneUnits.cs` — 340 行
- `Packages/ModelView/Client/GameView/UI/ChatFrame.cs` — 294 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EconomyBridge.cs` — 267 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Environment.cs` — 237 行
- `Packages/ModelView/Client/GameView/Configuration/War3UnitType.cs` — 197 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/ShopBuyer.cs` — 192 行
- `Packages/ModelView/Client/GameView/Environment/MapWorldBuilder.cs` — 189 行
- `Packages/ModelView/Client/GameView/UI/MeleeHudController.cs` — 190 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Input.cs` — 188 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/QuickCast.cs` — 187 行
- `Packages/ModelView/Client/GameView/UI/GlueModelLayer.cs` — 179 行
- `Packages/ModelView/Client/GameView/UI/RaceSelectionDialogFrame.cs` — 163 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Production.cs` — 151 行
- `Packages/ModelView/Client/GameView/Presentation/FloatingTexts.cs` — 141 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3AudioPortBridge.cs` — 137 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraFollowTrack.cs` — 134 行
- `Packages/ModelView/Client/GameView/Environment/TreeState.cs` — 133 行
- `Packages/ModelView/Client/GameView/Environment/War3TerrainConfig.cs` — 132 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Rally.cs` — 125 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Floats.cs` — 118 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Animation.cs` — 115 行
- `Packages/ModelView/Client/GameView/GameUserSettings.cs` — 113 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraBridge.cs` — 101 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/ItemsBridge.cs` — 88 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EffectsBridge.cs` — 81 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/WorldEffectBridge.cs` — 81 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameEventBridge.cs` — 80 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/AudioBridge.cs` — 77 行
- `Packages/ModelView/Client/GameView/UI/War3UiTextureResolver.cs` — 69 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/NoticeBridge.cs` — 60 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/UnitAuthorityBridge.cs` — 59 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Melee.cs` — 40 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Coordinates.cs` — 40 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.PathPlayback.cs` — 37 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraFollow.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/InteractionsBridge.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/TerrainBridge.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Cheats.cs` — 20 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/AbilitiesBridge.cs` — 13 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EconomyAdapters.cs` — 13 行

### 路径镜像（Src/Core/Pathing）（38 个，8,871 行）

- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Group/CPrCluster.cs` — 312 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Move/CLrPath.cs` — 423 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Move/MovementExecution.cs` — 1214 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.cs` — 1142 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Group/MovementGroup.cs` — 217 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/PathCursor.cs` — 686 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Search/SearchEngine.cs` — 681 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Group/MovementRequest.cs` — 480 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/Pyramid.cs` — 611 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Search/CLrPathingSys.cs` — 522 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeAgentSpatialQuery.cs` — 273 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/NativeRelationClock.cs` — 241 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/UnitMotion.cs` — 216 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Contact/PathingWorkScheduler.cs` — 214 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/IpseTypes.cs` — 201 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Contact/CPathingFootprint.cs` — 204 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.ProducerPlacement.cs` — 175 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.NativePresenceProbe.cs` — 171 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/NativeFineSlotCursor.cs` — 123 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.LocalCollision.cs` — 111 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeRng.cs` — 87 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbility.Availability.cs` — 75 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/CTaskPoint.cs` — 75 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Unit/CUnit.cs` — 72 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.cs` — 69 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Events.cs` — 60 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Wake.cs` — 58 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CBaseMap.cs` — 53 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Unit/CAgent.cs` — 45 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Availability.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeScriptRandom.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Initialize.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/TaskLinkage.cs` — 29 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.DataHeader.cs` — 28 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.GuardReview.cs` — 23 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Search/CLrPathingAcc.Transport.cs` — 20 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/CTaskAction.cs` — 18 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/CTask.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Sim/CantPathAcquisitionContext.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CSplashData.cs` — 15 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/Occupancy.cs` — 15 行

### 世界门面（Src/Core/World.cs）（1 个，620 行）

- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 620 行

### Jass 引擎门面（JassEconomy）（3 个，809 行）

- `Packages/Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs` — 613 行
- `Packages/Model/Server/War3Sim/JassEconomy/JassGameNatives.Harvest.cs` — 141 行
- `Packages/Model/Server/War3Sim/JassEconomy/JassGameNatives.cs` — 55 行

### 技能与 Buff（Src/Skills）（26 个，1,368 行）

- `Packages/Model/Server/War3Sim/Src/Skills/Hero.cs` — 427 行
- `Packages/Model/Server/War3Sim/Src/Skills/CampaignAndAuraSkills.cs` — 228 行
- `Packages/Model/Server/War3Sim/Src/Skills/ChainLightning.cs` — 63 行
- `Packages/Model/Server/War3Sim/Src/Skills/Blink.cs` — 28 行
- `Packages/Model/Server/War3Sim/Src/Skills/HolyLight.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAuraBuff.cs` — 59 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAuraBuff.cs` — 55 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWindCasterBuff.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraAbility.cs` — 55 行
- `Packages/Model/Server/War3Sim/Src/Skills/Avatar.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWind.cs` — 41 行
- `Packages/Model/Server/War3Sim/Src/Skills/AvatarBuff.cs` — 21 行
- `Packages/Model/Server/War3Sim/Src/Skills/ThunderBolt.cs` — 42 行
- `Packages/Model/Server/War3Sim/Src/Skills/Immolation.cs` — 41 行
- `Packages/Model/Server/War3Sim/Src/Skills/StunBuff.cs` — 36 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraBuff.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Skills/ThunderClap.cs` — 34 行
- `Packages/Model/Server/War3Sim/Src/Skills/Charm.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Skills/Silence.cs` — 15 行
- `Packages/Model/Server/War3Sim/Src/Skills/Bloodlust.cs` — 13 行
- `Packages/Model/Server/War3Sim/Src/Skills/CriticalStrike.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAura.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/SlowBuff.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/Berserk.cs` — 17 行
- `Packages/Model/Server/War3Sim/Src/Skills/Evasion.cs` — 15 行
- `Packages/Model/Server/War3Sim/Src/Skills/BloodlustBuff.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAura.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/SilenceBuff.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/VampiricOrb.cs` — 11 行

### 能力（Src/Abilities）（18 个，1,883 行）

- `Packages/Model/Server/War3Sim/Src/Abilities/Ability.cs` — 474 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ConstructionProgress.cs` — 378 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttackTargetExecution.cs` — 346 行
- `Packages/Model/Server/War3Sim/Src/Abilities/Buff.cs` — 130 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataBuff.cs` — 66 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.cs` — 102 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilitySleepAlways.cs` — 68 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.Target.cs` — 62 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.PointAttack.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Abilities/AbilityDisplayBuff.cs` — 31 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityGoldMineBase.cs` — 31 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.GuardReturn.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.TargetOrder.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityWarp.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityRally.cs` — 20 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.PointRequests.cs` — 14 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.TargetRequests.cs` — 13 行

### 单位（UnitLegacy 分片）（11 个，730 行）

- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Facade.cs` — 171 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.JassCompatibility.cs` — 119 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.TypeFields.cs` — 102 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Lifecycle.cs` — 68 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Animation.cs` — 65 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Combat.cs` — 64 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Orders.cs` — 44 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Yield.cs` — 39 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.RuntimeFields.cs` — 28 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.InfoPanelName.cs` — 18 行
- `Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Items.cs` — 12 行

### 资源（Src/Resources）（2 个，659 行）

- `Packages/Model/Server/War3Sim/Src/Resources/War3ResourceManager.cs` — 585 行
- `Packages/Model/Server/War3Sim/Src/Resources/War3ArchiveLease.cs` — 74 行

### 订单族（Src/Orders）（9 个，501 行）

- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Execution.cs` — 70 行
- `Packages/Model/Server/War3Sim/Src/Orders/CastOrder.cs` — 79 行
- `Packages/Model/Server/War3Sim/Src/Orders/BuildOrder.cs` — 119 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Shapes.cs` — 87 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.cs` — 52 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrderTarget.Execution.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Data.cs` — 27 行
- `Packages/Model/Server/War3Sim/Src/Orders/InjuryFleeOrder.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Orders/RootAngleOrder.cs` — 13 行

### 其它（5 个，211 行）

- `Packages/ModelView/UI/Module/GameHud/CommandEntry.cs` — 55 行
- `Packages/Model/Share/War3Sim/Adapters/JassGameNativesCompat.cs` — 47 行
- `Packages/Model/Share/War3Unit/Command/War3BuildQueryMessages.cs` — 42 行
- `Packages/Model/Share/War3Unit/Command/War3PathMessages.cs` — 35 行
- `Packages/Model/Share/War3Sim/Src/Components/CargoHold.cs` — 32 行
