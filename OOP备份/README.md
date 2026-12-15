# OOP备份

存放**尚未实体化**的 War3 逻辑（普通 class 形状）的当前快照，用于评估迁移工作量。已放回 Launcher 的：Entity/Component/Event、enum、static class（扩展方法）、struct、不可变数据常量（`[StaticField]` readonly）。本目录不再收录 enum 与 static class。

文件 288 个、总行数 20,449 行（仅 .cs，按行计数）。其中普通类 477 个（含多类文件）；文件数只在“整个类被删掉”时才下降，类内行为外迁只影响行数。

## 最大的 12 个文件

- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 590 行
- `Packages/Model/Server/War3Sim/Src/Resources/War3ResourceManager.cs` — 585 行
- `Packages/Model/Server/War3Sim/Src/Abilities/Ability.cs` — 474 行
- `Packages/Model/Server/War3Sim/Src/Skills/Hero.cs` — 457 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/Pyramid.cs` — 434 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ConstructionProgress.cs` — 392 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHumanOrcUltimates.cs` — 275 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSystemSkills.cs` — 254 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/PathCursor.cs` — 242 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/NativeRelationClock.cs` — 241 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarlockStateSkills.cs` — 228 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` — 223 行










## 按区域统计

### 运行时技能装配（Simulation/Configuration）（190 个，11,988 行）

- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHumanOrcUltimates.cs` — 275 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSystemSkills.cs` — 254 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarlockStateSkills.cs` — 228 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` — 223 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTierThreeUnitAbilities.cs` — 205 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicSummonAndArmorAbilities.cs` — 210 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustSwarmAbility.cs` — 208 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHexAbility.cs` — 176 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDestroyerAbilities.cs` — 157 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUndeadHeroAbilities.cs` — 151 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAlternateFormAbility.cs` — 151 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeShadowStrikeAbility.cs` — 145 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMonsoonAbility.cs` — 147 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeIncinerateAbility.cs` — 138 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBashAbility.cs` — 135 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellBookAbility.cs` — 135 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVenomSpearAbility.cs` — 127 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineOverlayRestoration.cs` — 126 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeatCargoAbilities.cs` — 121 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoDamageAbility.cs` — 117 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldAbility.cs` — 110 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBloodlustAbility.cs` — 108 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCommandAuraAbility.cs` — 103 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonArrowsAbility.cs` — 99 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePurgeAbility.cs` — 96 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicLeashAbility.cs` — 101 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAnimateDeadAbility.cs` — 97 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRootAbility.cs` — 97 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeArmyTemplateAbilities.cs` — 95 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixFireAbility.cs` — 96 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRestorationAbilities.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEnsnareAbility.cs` — 93 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRainOfFireAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlackArrowAbility.cs` — 94 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInnerFireAbility.cs` — 91 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeColdArrowsAbility.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCoupleAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeResurrectionAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixAbility.cs` — 91 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoboGoblinAbility.cs` — 92 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaSpawnSplit.cs` — 89 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFaerieFireAbility.cs` — 87 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaFlareAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrainAbility.cs` — 82 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTownPortalAbility.cs` — 87 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBreathOfFireAbility.cs` — 87 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFeedbackAbility.cs` — 88 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStasisTrapAbility.cs` — 85 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeOrbAttackAbility.cs` — 86 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSleepAbility.cs` — 79 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealAbility.cs` — 80 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionSwarmAbility.cs` — 78 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRoarAbility.cs` — 78 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicHeroAbilities.cs` — 75 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMilitiaAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGrabTreeAbility.cs` — 73 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSilenceAbility.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRegenerationAbility.cs` — 72 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLiquidFireAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentImmolationAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMeteorRainAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemIllusionAbility.cs` — 67 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingSprayAbility.cs` — 68 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEngineeringUpgradeAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenBrawlerAbility.cs` — 69 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttributeModSkillAbility.cs` — 66 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCloudOfFogAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSoulBurnAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/ItemOrders.cs` — 71 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAncestralSpiritAbility.cs` — 65 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDivineShieldAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThunderClapAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDoomAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentinelAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemOrbAbility.cs` — 64 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemRestoreAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlamingArrowsAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTranquilityAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaShieldAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWanderAbility.cs` — 61 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRepairAbility.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNightElfHeroAbilities.cs` — 60 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeNeutralRegenAbility.cs` — 59 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePocketFactoryAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLightningShieldAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeManaRegenerationAuraAbility.cs` — 63 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStarfallAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChemicalRageAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInfernoAbility.cs` — 57 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCleavingAttackAbility.cs` — 58 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLifeRegenerationAuraAbility.cs` — 62 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFireBoltAbility.cs` — 56 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeParasiteAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlizzardBuffs.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnholyAuraAbility.cs` — 54 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEatTreeAbility.cs` — 54 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCurseAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDarkSummoningAbility.cs` — 53 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWindWalkAbility.cs` — 59 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDevourAbility.cs` — 50 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBrillianceAuraAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCarrionBeetlesAbility.cs` — 49 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeImmolationAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeElementalFuryAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePolymorphAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHealingWardAbility.cs` — 51 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeClusterRocketsAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrenzyAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackModAbility.cs` — 50 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCrippleAbility.cs` — 46 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostBreathAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBattleRoarAbility.cs` — 43 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSlowAuraAbility.cs` — 48 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefendAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMetamorphosisAbility.cs` — 37 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDrunkenHazeAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostNovaAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStampedeAbility.cs` — 40 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeKaboomAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlameStrikeAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBanishAbility.cs` — 37 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBlightGrowthAbility.cs` — 41 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineDepletion.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTimedLifeAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeVolcanoAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCannibalizeAbility.cs` — 37 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCargoHoldDeathAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAntiMagicShellAbility.cs` — 38 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMirrorImageAbility.cs` — 37 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMoonGlaiveAbility.cs` — 39 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemAreaBuffAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeThornsAuraAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePhaseShiftAbility.cs` — 34 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAcidBombAbility.cs` — 36 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStandDownAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeBurningOilAbility.cs` — 34 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibilityAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackBonusAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeReincarnationAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHideAbility.cs` — 33 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEntanglingRootsAbility.cs` — 32 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRaiseDeadAbility.cs` — 31 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldRuneAbility.cs` — 31 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/LocustOrders.cs` — 31 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDefenseBonusAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTrueSightAbility.cs` — 29 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeAttackSpeedBonusAbility.cs` — 29 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLavaMonsterAbility.cs` — 29 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDemolishAbility.cs` — 30 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWarStompAbility.cs` — 28 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHowlOfTerrorAbility.cs` — 27 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTransmuteAbility.cs` — 27 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeUnsummonAbility.cs` — 25 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeTornadoAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePoisonAttackAbility.cs` — 25 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpikedCarapaceAbility.cs` — 25 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSentryWardAbility.cs` — 23 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeSpellShieldAbility.cs` — 26 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeWardAbility.cs` — 24 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeForkedLightningAbility.cs` — 21 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDecoupleAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemHealAreaAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCharmAbility.cs` — 20 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFrostAttackAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentInvisibilityAbility.cs` — 19 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeCycloneBuffTemplateAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemPlaceMineAbility.cs` — 17 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeExhumeAbility.cs` — 17 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemChangeTimeOfDayAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeDeathSpawnAbility.cs` — 16 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeRevengeAbility.cs` — 15 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStunBuffTemplateAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeFlareAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeGhostAbility.cs` — 13 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeHardenedSkinAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeChaosAbility.cs` — 14 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeEtherealAbility.cs` — 11 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePermanentAttributeAbility.cs` — 11 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePillageAbility.cs` — 12 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeLocustAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveDefenseAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvisibleGhostAbility.cs` — 8 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMagicImmunityAbility.cs` — 8 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeStaticNameAbility.cs` — 9 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxManaBonusAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeInvulnerableAbility.cs` — 6 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimePassiveFallbackAbility.cs` — 5 行
- `Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/RuntimeMaxLifeBonusAbility.cs` — 6 行

### 视图层（ModelView/Client/GameView）（2 个，231 行）

- `Packages/ModelView/Client/GameView/UI/MapSelectionWidgets.cs` — 213 行
- `Packages/ModelView/Client/GameView/Scenes/War3GameScene/SmokeBuildOrder.cs` — 18 行








### 路径镜像（Src/Core/Pathing）（26 个，2,682 行）

- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeAgentSpatialQueryContext.cs` — 9 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/Pyramid.cs` — 434 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/NativeRelationClock.cs` — 241 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Cursor/PathCursor.cs` — 242 行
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
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Unit/CAgent.cs` — 45 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Availability.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Core/NativeScriptRandom.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.cs` — 37 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways.Initialize.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/TaskLinkage.cs` — 29 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.DataHeader.cs` — 28 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Abilities/CAbilityAttack.GuardReview.cs` — 23 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Orders/CTask.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Core/Pathing/NativeMirror/Execution/Occupancy.cs` — 15 行

### 世界门面（Src/Core/World.cs）（1 个，590 行）

- `Packages/Model/Server/War3Sim/Src/Core/World.cs` — 590 行

### Jass 引擎门面（JassEconomy）（1 个，141 行）

- `Packages/Model/Server/War3Sim/JassEconomy/PlayerHarvestOrder.cs` — 141 行


### 技能与 Buff（Src/Skills）（26 个，1,279 行）

- `Packages/Model/Server/War3Sim/Src/Skills/Hero.cs` — 457 行
- `Packages/Model/Server/War3Sim/Src/Skills/CampaignAndAuraSkills.cs` — 169 行
- `Packages/Model/Server/War3Sim/Src/Skills/ChainLightning.cs` — 54 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAuraBuff.cs` — 58 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAuraBuff.cs` — 54 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraAbility.cs` — 52 行
- `Packages/Model/Server/War3Sim/Src/Skills/AuraBuff.cs` — 46 行
- `Packages/Model/Server/War3Sim/Src/Skills/Immolation.cs` — 39 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWind.cs` — 36 行
- `Packages/Model/Server/War3Sim/Src/Skills/WhirlWindCasterBuff.cs` — 36 行
- `Packages/Model/Server/War3Sim/Src/Skills/StunBuff.cs` — 34 行
- `Packages/Model/Server/War3Sim/Src/Skills/HolyLight.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Skills/Blink.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Skills/Charm.cs` — 21 行
- `Packages/Model/Server/War3Sim/Src/Skills/Avatar.cs` — 20 行
- `Packages/Model/Server/War3Sim/Src/Skills/AvatarBuff.cs` — 18 行
- `Packages/Model/Server/War3Sim/Src/Skills/Berserk.cs` — 19 行
- `Packages/Model/Server/War3Sim/Src/Skills/EnduranceAura.cs` — 18 行
- `Packages/Model/Server/War3Sim/Src/Skills/CriticalStrike.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Skills/Evasion.cs` — 14 行
- `Packages/Model/Server/War3Sim/Src/Skills/Silence.cs` — 13 行
- `Packages/Model/Server/War3Sim/Src/Skills/Bloodlust.cs` — 11 行
- `Packages/Model/Server/War3Sim/Src/Skills/SilenceBuff.cs` — 10 行
- `Packages/Model/Server/War3Sim/Src/Skills/VampiricOrb.cs` — 10 行
- `Packages/Model/Server/War3Sim/Src/Skills/BloodlustBuff.cs` — 10 行
- `Packages/Model/Server/War3Sim/Src/Skills/DevotionAura.cs` — 10 行

### 能力（Src/Abilities）（17 个，1,531 行）

- `Packages/Model/Server/War3Sim/Src/Abilities/Ability.cs` — 474 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ConstructionProgress.cs` — 392 行
- `Packages/Model/Server/War3Sim/Src/Abilities/Buff.cs` — 139 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.cs` — 96 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilitySleepAlways.cs` — 69 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataBuff.cs` — 63 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.Target.cs` — 62 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityMove.PointAttack.cs` — 40 行
- `Packages/Model/Server/War3Sim/Src/Abilities/ObjectDataAbility.cs` — 35 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityGoldMineBase.cs` — 30 行
- `Packages/Model/Server/War3Sim/Src/Abilities/AbilityDisplayBuff.cs` — 16 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.GuardReturn.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityAttack.TargetOrder.cs` — 24 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityWarp.cs` — 21 行
- `Packages/Model/Server/War3Sim/Src/Abilities/CAbilityRally.cs` — 19 行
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

### 订单族（Src/Orders）（9 个，486 行）

- `Packages/Model/Server/War3Sim/Src/Orders/BuildOrder.cs` — 119 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Shapes.cs` — 81 行
- `Packages/Model/Server/War3Sim/Src/Orders/CastOrder.cs` — 79 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Execution.cs` — 62 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.cs` — 52 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrderTarget.Execution.cs` — 32 行
- `Packages/Model/Server/War3Sim/Src/Orders/COrder.Data.cs` — 26 行
- `Packages/Model/Server/War3Sim/Src/Orders/InjuryFleeOrder.cs` — 22 行
- `Packages/Model/Server/War3Sim/Src/Orders/RootAngleOrder.cs` — 13 行

### 其它（3 个，132 行）

- `Packages/ModelView/UI/Module/GameHud/CommandEntry.cs` — 55 行
- `Packages/Model/Share/War3Unit/Command/War3BuildQueryMessages.cs` — 42 行
- `Packages/Model/Share/War3Unit/Command/War3PathMessages.cs` — 35 行
