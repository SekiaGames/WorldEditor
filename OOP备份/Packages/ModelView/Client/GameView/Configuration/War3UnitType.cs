using System.Linq;
using WeaponSound = ET.OpenWC3.WeaponSound;
using DefenseType = ET.OpenWC3.DefenseType;
using AttackType = ET.OpenWC3.AttackType;

using Godot;
using System;
using System.Collections.Generic;
using ET.Client;
using ET.Tables;

using ET.OpenWC3;

namespace ET.WorldEditor.Game.Legacy;

[EnableClass]
public sealed class War3UnitType
{
    public string Id;
    public string Name;
    public string Tip;
    public string IconPath;
    public string ModelPath;
    public float ModelScale = 1f;
    public float SelectionDiameter = 72f;
    public float TerrainTiltRadius;
    public float MaxPitchDegrees;
    public float MaxRollDegrees;
    public float SelectionPriority = 1f;
    public float WalkAnimationSpeed;
    public float RunAnimationSpeed;
    public float Hp = 100f;
    public float Speed = 270f;
    public bool IsBuilding;
    public float Armor;
    public int GoldCost;
    public int LumberCost;
    public int RepairGoldCost;
    public int RepairLumberCost;
    public int PointValue;
    public int FoodUsed;
    public int FoodMade;

    public ET.OpenWC3.WeaponTemplate Weapon = new() { Enabled = true };
    public ET.OpenWC3.WeaponTemplate Weapon2;

    public DefenseType DefenseType = DefenseType.Unarmored;
    /// <summary>UnitData.formation：编队层号（0 = 近战前排，2 = 远程/法师后排）。</summary>
    public int FormationRank;
    /// <summary>UnitBalance.collision，真实碰撞/推挤半径（不是 footprint）。</summary>
    public float CollisionRadius = 16f;
    /// <summary>UnitUI.nbmmIcon：非 0 时小地图用中立建筑图标。</summary>
    public int MinimapIcon;
    /// <summary>UnitUI.hideHeroMinimap：英雄在小地图上按普通单位点显示。</summary>
    public bool HideHeroMinimap;
    /// <summary>UnitData.movetp=fly/hover，空中单位不吃地面路径阻挡。</summary>
    public bool Flying;
    public float FlyHeight;
    public float MoveFloor;
    public bool CanSleep;
    public string MoveType = "foot";

    public War3PathLayer PathingLayer => MoveType switch
    {
        "fly" or "hover" => War3PathLayer.Air,
        "float" => War3PathLayer.Water,
        "amph" => War3PathLayer.Amphibious,
        _ => War3PathLayer.Ground,
    };
    /// <summary>UnitData.deathType：0/1 不衰减，2/3 会衰减；1/3 的尸体会被利用（吞尸、召唤骷髅）。</summary>
    public int DeathType = 3;
    public float DeathAnimTime = 0.5f;
    public bool CorpseDecays => DeathType is 2 or 3;
    public bool CanBeRaised => DeathType is 1 or 3;

    public int Level = 1;
    public int BountyDice = 1;
    public int BountySides;
    public int BountyPlus;

    public string[] Trains = Array.Empty<string>();
    public string[] Builds = Array.Empty<string>();
    public string[] Researches = Array.Empty<string>();
    public string[] UpgradeTo = Array.Empty<string>();
    public string[] Abilities = Array.Empty<string>();
    /// <summary>UnitAbilities.heroAbilList：可学技能，等级从 0 开始（技能点加点）。</summary>
    public string[] HeroAbilList = Array.Empty<string>();
    /// <summary>UnitData.race：human / orc / undead / nightelf / creeps / critters…（圣光术判定亡灵要用）。</summary>
    public string Race = "";

    /// <summary>物编 type 列（mechanical/undead/ancient/townhall...）解析出来的分类位。</summary>
    public Classification Classifications;
    public string SoundSet = "";
    public string ArmorSound = "";
    /// <summary>UnitFunc.MovementSoundLabel：移动循环音（脚步/引擎）。</summary>
    public string MovementSoundLabel;
    /// <summary>UnitFunc.BuildingSoundLabel：建造开始音。</summary>
    public string BuildingSoundLabel;
    public string[] AnimationProperties = Array.Empty<string>();

    public string ShadowArt = "";
    public string BuildingShadowArt = "";
    public float ShadowWidth;
    public float ShadowHeight;
    public float ShadowOffsetX;
    public float ShadowOffsetY;

    public string GroundSplatTexture = "";
    public float GroundSplatScale;
    public float GroundSplatBirth;
    public float GroundSplatPause;
    public float GroundSplatDecay;
    public Color GroundSplatStartColor = new(1f, 1f, 1f, 1f);
    public Color GroundSplatMiddleColor = new(1f, 1f, 1f, 1f);
    public Color GroundSplatEndColor = new(1f, 1f, 1f, 1f);
    public int GroundSplatBlendMode;

    public bool HasGroundSplat => GroundSplatScale > 0f && !string.IsNullOrEmpty(GroundSplatTexture);

    // —— 英雄字段（UnitBalance 的 STR/AGI/INT + 成长 + Primary） ——
    public bool IsHero;
    public bool HideInHeroBar;
    public bool HideHeroDeathMsg;
    public int Strength;
    public int Agility;
    public int Intelligence;
    public float StrengthGain;
    public float AgilityGain;
    public float IntelligenceGain;
    public string Primary = "";
    public float ManaRegen;
    /// <summary>UnitBalance.manaN：最大法力（非英雄法师也有蓝池）。</summary>
    public float ManaMax;
    /// <summary>UnitBalance.mana0：出生法力。</summary>
    public float ManaStart;
    public float SightDay = 1400f;
    /// <summary>转身角速度（弧度/秒），UnitData.turnRate 按客户端 0.03 秒事件周期换算。</summary>
    public float TurnSpeed = 20f;
    public float SightNight = 800f;
    /// <summary>UnitBalance.regenHP，生命恢复（点/秒）；regenType=none 的单位不回血。</summary>
    public float RegenHp;
    /// <summary>UnitBalance.regenType：always / none / night / blight。</summary>
    public string RegenType = "always";
    public int FootprintCells = 2;
    /// <summary>UnitData.pathTex：建筑放到地面时按它精确占格（客户端 PathingTexture 同源）。</summary>
    public string PathingTexturePath;

    public float MinDamage = 5f;
    public float MaxDamage = 10f;
    public bool CanAttack => Weapon.Enabled;
    public float AttackRange => Weapon.Range;
    public float AttackCooldown => Weapon.BaseCooldown;
    public AttackType AttackType => Weapon.AttackType;
    public WeaponSound WeaponSoundCode => Weapon.Sound;
    public string MissileScene => string.IsNullOrEmpty(Weapon.MissileArt) ? null : ET.WorldEditor.PathResolve.ModelScene(Weapon.MissileArt);
    public float MissileSpeed => Weapon.MissileSpeed;
    public float MissileArc => Weapon.ArcHeight;

    public string[] SellItems = Array.Empty<string>();
    /// <summary>中立建筑卖的兵（酒馆/雇佣兵营地/地精实验室）。</summary>
    public string[] SellUnits = Array.Empty<string>();
    /// <summary>卖物品的商店（能买卖、能回收物品）。酒馆只卖兵，不算。</summary>
    public bool IsShop => SellItems.Length > 0;
    public bool SellsUnits => SellUnits.Length > 0;
    /// <summary>有货架就要跑库存（物品或单位任一）。</summary>
    public bool HasStock => IsShop || SellsUnits;

    /// <summary>UnitBalance 的 stockMax / stockRegen / stockStart：出售时的库存上限、补一件的秒数、开局延迟。</summary>
    public int StockMax;
    public float StockRegen;
    public float StockStart;

    public bool IsWorkerType => Builds.Length > 0;
    public bool CanGatherGold => HasAbility("Ahar") || HasAbility("Awha") || HasAbility("Aaha");
    public bool EntersMine => HasAbility("Aaha");
    public float FootprintRadius => FootprintCells * 32f * 0.5f;
    public bool CanGatherLumber => HasAbility("Ahar") || HasAbility("Awha") || HasAbility("Ahrl");
    public static Classification ParseClassifications(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "_") return Classification.None;
        Classification flags = Classification.None;
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse(token, true, out Classification value)) flags |= value;
        }
        return flags;
    }

    private bool HasAbility(string code)
    {
        foreach (string ability in Abilities)
        {
            if (string.Equals(ability, code, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
