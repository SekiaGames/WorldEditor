# OOP备份

存放**尚未实体化**的 War3 逻辑（普通 class 形状）的当前快照，用于评估迁移工作量。已放回 Launcher 的：Entity/Component/Event、enum、static class（扩展方法）、struct、不可变数据常量（`[StaticField]` readonly）。本目录不再收录 enum 与 static class。

文件 352 个、总行数 36,972 行（仅 .cs，按行计数）。其中普通类 551 个（含多类文件）；文件数只在“整个类被删掉”时才下降，类内行为外迁只影响行数。

## 最大的 12 个文件

- `Packages/ModelView/Client/GameView/UI/GameHudScreen.cs` — 1,210 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Smoke.cs` — 1,073 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Presentation.cs` — 972 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Ui.cs` — 970 行
- `Packages/Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs` — 613 行
- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 590 行
- `Packages/Model/Server/War3Sim/Src/Resources/War3ResourceManager.cs` — 585 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Move/MovementExecution.cs` — 542 行
- `Packages/ModelView/Client/GameView/Rendering/War3LoadingScreenRenderer.cs` — 536 行
- `Packages/ModelView/Client/GameView/UI/MapSelectionScreen.cs` — 518 行
- `Packages/ModelView/Client/GameView/UI/AllianceDialogFrame.cs` — 497 行
- `Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs` — 489 行

## 按区域统计

### 运行时技能装配（Simulation/Configuration）（191 个，12,613 行）

- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHumanOrcUltimates.cs` — 283 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSystemSkills.cs` — 262 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarlockStateSkills.cs` — 241 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` — 234 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTierThreeUnitAbilities.cs` — 225 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicSummonAndArmorAbilities.cs` — 210 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustSwarmAbility.cs` — 210 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHexAbility.cs` — 180 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDestroyerAbilities.cs` — 164 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUndeadHeroAbilities.cs` — 158 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAlternateFormAbility.cs` — 154 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeShadowStrikeAbility.cs` — 150 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMonsoonAbility.cs` — 150 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeIncinerateAbility.cs` — 142 行
- `Packages/Model/Share/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/War3ObjectData.cs` — 139 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBashAbility.cs` — 137 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellBookAbility.cs` — 135 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVenomSpearAbility.cs` — 130 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineOverlayRestoration.cs` — 128 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeatCargoAbilities.cs` — 125 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoDamageAbility.cs` — 119 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldAbility.cs` — 117 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBloodlustAbility.cs` — 112 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCommandAuraAbility.cs` — 107 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonArrowsAbility.cs` — 104 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePurgeAbility.cs` — 102 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicLeashAbility.cs` — 101 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAnimateDeadAbility.cs` — 100 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRootAbility.cs` — 100 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeArmyTemplateAbilities.cs` — 100 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixFireAbility.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRestorationAbilities.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEnsnareAbility.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRainOfFireAbility.cs` — 98 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlackArrowAbility.cs` — 98 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInnerFireAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeColdArrowsAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCoupleAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeResurrectionAbility.cs` — 93 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoboGoblinAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaSpawnSplit.cs` — 91 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFaerieFireAbility.cs` — 91 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaFlareAbility.cs` — 90 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrainAbility.cs` — 90 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTownPortalAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBreathOfFireAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFeedbackAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStasisTrapAbility.cs` — 88 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeOrbAttackAbility.cs` — 88 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSleepAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealAbility.cs` — 84 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionSwarmAbility.cs` — 82 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoarAbility.cs` — 82 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicHeroAbilities.cs` — 80 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMilitiaAbility.cs` — 80 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGrabTreeAbility.cs` — 77 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSilenceAbility.cs` — 75 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRegenerationAbility.cs` — 74 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLiquidFireAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentImmolationAbility.cs` — 72 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeteorRainAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemIllusionAbility.cs` — 70 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingSprayAbility.cs` — 70 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEngineeringUpgradeAbility.cs` — 70 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenBrawlerAbility.cs` — 70 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttributeModSkillAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCloudOfFogAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSoulBurnAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/ItemOrders.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAncestralSpiritAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDivineShieldAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThunderClapAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDoomAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentinelAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemOrbAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRestoreAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlamingArrowsAbility.cs` — 63 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTranquilityAbility.cs` — 63 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaShieldAbility.cs` — 63 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWanderAbility.cs` — 63 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRepairAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNightElfHeroAbilities.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNeutralRegenAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePocketFactoryAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLightningShieldAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaRegenerationAuraAbility.cs` — 59 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStarfallAbility.cs` — 59 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChemicalRageAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInfernoAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCleavingAttackAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLifeRegenerationAuraAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFireBoltAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeParasiteAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlizzardBuffs.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnholyAuraAbility.cs` — 56 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEatTreeAbility.cs` — 55 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCurseAbility.cs` — 55 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDarkSummoningAbility.cs` — 54 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWindWalkAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDevourAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBrillianceAuraAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionBeetlesAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeImmolationAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeElementalFuryAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePolymorphAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingWardAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClusterRocketsAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrenzyAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackModAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCrippleAbility.cs` — 47 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostBreathAbility.cs` — 46 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBattleRoarAbility.cs` — 46 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAuraAbility.cs` — 44 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefendAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMetamorphosisAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenHazeAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostNovaAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStampedeAbility.cs` — 42 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeKaboomAbility.cs` — 42 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlameStrikeAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBanishAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlightGrowthAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineDepletion.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTimedLifeAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVolcanoAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCannibalizeAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldDeathAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAntiMagicShellAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMirrorImageAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMoonGlaiveAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemAreaBuffAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThornsAuraAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhaseShiftAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAcidBombAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStandDownAbility.cs` — 37 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBurningOilAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibilityAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackBonusAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeReincarnationAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHideAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEntanglingRootsAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRaiseDeadAbility.cs` — 34 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldRuneAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/LocustOrders.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefenseBonusAbility.cs` — 31 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTrueSightAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackSpeedBonusAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaMonsterAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDemolishAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarStompAbility.cs` — 29 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHowlOfTerrorAbility.cs` — 29 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTransmuteAbility.cs` — 28 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnsummonAbility.cs` — 28 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoAbility.cs` — 28 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonAttackAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpikedCarapaceAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentryWardAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWardAbility.cs` — 25 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeForkedLightningAbility.cs` — 23 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDecoupleAbility.cs` — 22 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemHealAreaAbility.cs` — 22 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCharmAbility.cs` — 21 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostAttackAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentInvisibilityAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneBuffTemplateAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemPlaceMineAbility.cs` — 18 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeExhumeAbility.cs` — 18 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemChangeTimeOfDayAbility.cs` — 17 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDeathSpawnAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRevengeAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStunBuffTemplateAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlareAbility.cs` — 15 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGhostAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHardenedSkinAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChaosAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEtherealAbility.cs` — 13 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentAttributeAbility.cs` — 12 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePillageAbility.cs` — 12 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustAbility.cs` — 10 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveDefenseAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibleGhostAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicImmunityAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStaticNameAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxManaBonusAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvulnerableAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveFallbackAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxLifeBonusAbility.cs` — 6 行

### 视图层（ModelView/Client/GameView）（54 个，13,287 行）

- `Packages/ModelView/Client/GameView/UI/GameHudScreen.cs` — 1,210 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Smoke.cs` — 1,073 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Presentation.cs` — 972 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Ui.cs` — 970 行
- `Packages/ModelView/Client/GameView/Rendering/War3LoadingScreenRenderer.cs` — 536 行
- `Packages/ModelView/Client/GameView/UI/MapSelectionScreen.cs` — 518 行
- `Packages/ModelView/Client/GameView/UI/AllianceDialogFrame.cs` — 497 行
- `Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs` — 489 行
- `Packages/ModelView/Client/GameView/Camera/War3Camera.cs` — 459 行
- `Packages/ModelView/Client/GameView/Input/War3CommandInteractionComponent.cs` — 450 行
- `Packages/ModelView/Client/GameView/UI/QuestDialogFrame.cs` — 384 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Commands.cs` — 373 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Players.cs` — 360 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/SceneUnits.cs` — 318 行
- `Packages/ModelView/Client/GameView/UI/ChatFrame.cs` — 296 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Environment.cs` — 237 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EconomyBridge.cs` — 217 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Lifecycle.cs` — 217 行
- `Packages/ModelView/Client/GameView/Configuration/War3UnitType.cs` — 197 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/ShopBuyer.cs` — 193 行
- `Packages/ModelView/Client/GameView/UI/MeleeHudController.cs` — 190 行
- `Packages/ModelView/Client/GameView/Environment/MapWorldBuilder.cs` — 189 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Input.cs` — 188 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/QuickCast.cs` — 187 行
- `Packages/ModelView/Client/GameView/UI/GlueModelLayer.cs` — 179 行
- `Packages/ModelView/Client/GameView/UI/RaceSelectionDialogFrame.cs` — 163 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Production.cs` — 151 行
- `Packages/ModelView/Client/GameView/Presentation/FloatingTexts.cs` — 140 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3AudioPortBridge.cs` — 137 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraFollowTrack.cs` — 134 行
- `Packages/ModelView/Client/GameView/Environment/TreeState.cs` — 133 行
- `Packages/ModelView/Client/GameView/Environment/War3TerrainConfig.cs` — 132 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Rally.cs` — 131 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Floats.cs` — 118 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Animation.cs` — 115 行
- `Packages/ModelView/Client/GameView/GameUserSettings.cs` — 113 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraBridge.cs` — 101 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/ItemsBridge.cs` — 88 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EffectsBridge.cs` — 81 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/WorldEffectBridge.cs` — 81 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/AudioBridge.cs` — 77 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameEventBridge.cs` — 77 行
- `Packages/ModelView/Client/GameView/UI/War3UiTextureResolver.cs` — 69 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/NoticeBridge.cs` — 60 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/UnitAuthorityBridge.cs` — 55 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Melee.cs` — 40 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.Coordinates.cs` — 40 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/War3GameScene.PathPlayback.cs` — 37 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/TerrainBridge.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/InteractionsBridge.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/CameraFollow.cs` — 23 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/Cheats.cs` — 20 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/EconomyAdapters.cs` — 13 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/AbilitiesBridge.cs` — 13 行

### 路径镜像（Src/Core/Pathing）（32 个，4,468 行）

- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Move/MovementExecution.cs` — 542 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/Pyramid.cs` — 434 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Search/SearchEngine.cs` — 314 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Search/CLrPathingSys.cs` — 308 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Map/CProximityMap.cs` — 295 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeAgentSpatialQuery.cs` — 273 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/NativeRelationClock.cs` — 241 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/PathCursor.cs` — 232 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/UnitMotion.cs` — 216 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Contact/PathingWorkScheduler.cs` — 214 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Contact/CPathingFootprint.cs` — 204 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/IpseTypes.cs` — 201 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/NativeFineSlotCursor.cs` — 123 行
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
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeScriptRandom.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Initialize.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/TaskLinkage.cs` — 29 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.DataHeader.cs` — 28 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.GuardReview.cs` — 23 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/Search/CLrPathingAcc.Transport.cs` — 20 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/CTask.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/Occupancy.cs` — 15 行

### 世界门面（Src/Core/World.cs）（1 个，590 行）

- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 590 行

### Jass 引擎门面（JassEconomy）（3 个，809 行）

- `Packages/Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs` — 613 行
- `Packages/Model/Server/War3Sim/JassEconomy/JassGameNatives.Harvest.cs` — 141 行
- `Packages/Model/Server/War3Sim/JassEconomy/JassGameNatives.cs` — 55 行

### 技能与 Buff（Src/Skills）（26 个，1,335 行）

- `Packages/Model/Server/War3Sim/Src/Skills/Hero.cs` — 458 行
- `Packages/Model/Server/War3Sim/Src/Skills/CampaignAndAuraSkills.cs` — 183 行
- `Packages/Model/Server/War3Sim/Src/Skills/ChainLightning.cs` — 59 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAuraBuff.cs` — 59 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAuraBuff.cs` — 55 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraAbility.cs` — 55 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraBuff.cs` — 49 行
- `Packages/Model/Server/War3Sim/Src/Skills/Immolation.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWind.cs` — 38 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWindCasterBuff.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Skills/StunBuff.cs` — 36 行
- `Packages/Model/Server/War3Sim/Src/Skills/HolyLight.cs` — 34 行
- `Packages/Model/Server/War3Sim/Src/Skills/Blink.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Skills/Charm.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Skills/Avatar.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Skills/AvatarBuff.cs` — 21 行
- `Packages/Model/Server/War3Sim/Src/Skills/Berserk.cs` — 20 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAura.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/CriticalStrike.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/Evasion.cs` — 15 行
- `Packages/Model/Server/War3Sim/Src/Skills/Silence.cs` — 14 行
- `Packages/Model/Server/War3Sim/Src/Skills/Bloodlust.cs` — 12 行
- `Packages/Model/Server/War3Sim/Src/Skills/SilenceBuff.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/VampiricOrb.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/BloodlustBuff.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAura.cs` — 11 行

### 能力（Src/Abilities）（18 个，1,897 行）

- `Packages/Model/Server/War3Sim/Src/Abilities/Ability.cs` — 468 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ConstructionProgress.cs` — 401 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttackTargetExecution.cs` — 346 行
- `Packages/Model/Server/War3Sim/Src/Abilities/Buff.cs` — 132 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.cs` — 95 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilitySleepAlways.cs` — 70 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataBuff.cs` — 66 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.Target.cs` — 62 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.PointAttack.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityGoldMineBase.cs` — 31 行
- `Packages/Model/Server/War3Sim/Src/Abilities/AbilityDisplayBuff.cs` — 31 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.GuardReturn.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.TargetOrder.cs` — 24 行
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

### 订单族（Src/Orders）（9 个，503 行）

- `Packages/Model/Server/War3Sim/Src/Orders/BuildOrder.cs` — 119 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Shapes.cs` — 87 行
- `Packages/Model/Server/War3Sim/Src/Orders/CastOrder.cs` — 79 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Execution.cs` — 72 行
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
