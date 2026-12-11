﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Raven/Bear Form（Arav/Abrf）：在 DataA 普通形态和 UnitID 替代形态间切换。</summary>

public class RuntimeAlternateFormAbility(
    War3ObjectData objects, string baseCode) : Ability
{
    public RuntimeAlternateFormAbility(War3ObjectData objects, string baseCode, bool morphAnimation) : this(objects, baseCode)
    {
        if(morphAnimation) OverrideCastAnimation("Morph", Array.Empty<string>());
    }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string BaseCode=>baseCode;
    public string NormalFormId { get; private set; }="";
    public string AlternateFormId { get; private set; }="";
    public float TransformDuration { get; private set; }
    public bool Permanent => baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase)
        && (RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0)&8)!=0;
    double _reverseScanRemaining = 5d;
    float _undeadScanRemaining=1f,_stoneRegen;
    float _corporealScanRemaining=1f;
    bool _burrowInvisible,_stoneImmune,_restSnared;
    bool _corporealEthereal;
    bool IsUndeadRestForm=>baseCode.Equals("Abur",StringComparison.OrdinalIgnoreCase)
        ||baseCode.Equals("Astn",StringComparison.OrdinalIgnoreCase);
    public bool IsAlternate => Owner?.TypeId.Equals(AlternateFormId,
        StringComparison.OrdinalIgnoreCase) == true;
    public int ForwardOrderId => baseCode.ToLowerInvariant() switch
    {
        "abrf" => 852138, "arav" => 852155, "astn" => 852206,
        "acpf" => 852493, "aave" => 852531, "abur" => 852533,
        "anrg" or "ang1" or "ang2" or "ang3" => 852656, _ => 0,
    };
    public int ReverseOrderId => ForwardOrderId == 0 ? 0 : ForwardOrderId + 1;
    public static bool IsDirectionalOrder(int id) => id is 852138 or 852139
        or 852155 or 852156 or 852206 or 852207 or 852493 or 852494
        or 852531 or 852532 or 852533 or 852534 or 852656 or 852657;
    public override int ResolveCastOrderId(int requested) => requested != 0
        ? requested : IsAlternate ? ReverseOrderId : ForwardOrderId;
    public override bool CheckCastOrder(int orderId) => ForwardOrderId == 0
        || (orderId == ForwardOrderId && !IsAlternate && AlternateFormId.Length == 4)
        || (orderId == ReverseOrderId && IsAlternate && !Permanent && NormalFormId.Length == 4);

    public override void OnCombatAlarm(UnitLegacy attacker, UnitLegacy protectedUnit)
    {
        if(baseCode.Equals("Acpf",StringComparison.OrdinalIgnoreCase))
        {
            // 5eeaa0: +158 is the ethereal counter; +12c is current life.
            // 001a60 initializes the shared threshold to 100, not file zero.
            if(protectedUnit==Owner&&!Owner.Ethereal&&Owner.Life<=100
                &&attacker?.Alive==true&&Owner.World.AreEnemies(Owner,attacker)
                &&attacker.SelectWeapon(Owner) is {} weapon&&weapon.AttackType!=AttackType.Magic
                &&CanUseCorporealComputer())
                RuntimeDruidSpellAi.Issue(this,null,ResolveCastOrderId(0));
            return;
        }
        if (!baseCode.Equals("Abrf", StringComparison.OrdinalIgnoreCase)) return;
        if (Owner.World.AreEnemies(Owner, attacker)
            && Owner.World.AreAllied(Owner, protectedUnit)) _reverseScanRemaining = 5f;
        RuntimeDruidSpellAi.React(this, attacker, protectedUnit);
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(baseCode.Equals("Acpf",StringComparison.OrdinalIgnoreCase))
        {
            _corporealScanRemaining-=dt;
            if(_corporealScanRemaining<=0)
            {
                _corporealScanRemaining=1f;
                // 5e8b30 schedules d01bf at one second; 5ec7d0 toggles
                // an ethereal computer unit when cast preflight permits it.
                if(Owner.Ethereal&&CanUseCorporealComputer())
                    RuntimeDruidSpellAi.Issue(this,null,ResolveCastOrderId(0));
            }
            return;
        }
        if(IsUndeadRestForm)
        {
            SyncUndeadForm();
            if(RuntimeDruidSpellAi.IsComputerEnabled(Owner))
            {
                _undeadScanRemaining-=dt;
                if(_undeadScanRemaining<=0)
                {
                    _undeadScanRemaining=5f;
                    // Game.dll 5edae0: emergency <=150 HP; otherwise at least
                    // 100 HP missing and no combat target. Leave at full HP.
                    bool use=IsAlternate?Owner.Life==Owner.MaxLife:
                        Owner.Life<=150||(Owner.Life<=Owner.MaxLife-100&&Owner.CurrentTarget()==null);
                    if(use&&RuntimeDruidSpellAi.CanInterrupt(Owner)&&CheckCanUse(null,Owner.Pos))
                        RuntimeDruidSpellAi.Issue(this,null,IsAlternate?ReverseOrderId:ForwardOrderId);
                }
            }
            return;
        }
        if (!baseCode.Equals("Abrf", StringComparison.OrdinalIgnoreCase)
            || !IsAlternate || !RuntimeDruidSpellAi.IsComputerEnabled(Owner)) return;
        _reverseScanRemaining -= dt;
        if (_reverseScanRemaining > 0f) return;
        _reverseScanRemaining = 5f;
        // 5ec230: exact current/max mana equality, not a low-health heuristic.
        if (Owner.Mana == Owner.MaxMana && RuntimeDruidSpellAi.CanInterrupt(Owner)
            && CheckCanUse(null, Owner.Pos))
            RuntimeDruidSpellAi.Issue(this, null, ReverseOrderId);
    }

    bool CanUseCorporealComputer()=>RuntimeDruidSpellAi.IsComputerEnabled(Owner)
        &&RuntimeDruidSpellAi.CanInterrupt(Owner)
        &&NativeSpellAiAdmission.AllowsCombatOrder(Owner)
        &&CheckCastOrder(ResolveCastOrderId(0))&&CheckCanUse(null,Owner.Pos);

    void SyncUndeadForm()
    {
        if(Owner==null)return;
        bool burrow=baseCode.Equals("Abur",StringComparison.OrdinalIgnoreCase)&&IsAlternate;
        bool stone=baseCode.Equals("Astn",StringComparison.OrdinalIgnoreCase)&&IsAlternate;
        bool rest=burrow||stone;
        if(rest!=_restSnared)
        {if(rest)Owner.State.Add(StateModType.Snare);else Owner.State.Remove(StateModType.Snare);_restSnared=rest;}
        if(burrow!=_burrowInvisible)
        {if(burrow)Owner.State.Add(StateModType.Invisible);else Owner.State.Remove(StateModType.Invisible);_burrowInvisible=burrow;}
        if(stone!=_stoneImmune)
        {if(stone)Owner.State.Add(StateModType.MagicImmune);else Owner.State.Remove(StateModType.MagicImmune);_stoneImmune=stone;}
        float regen=stone?Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",Math.Max(1,Level),0)):0;
        Owner.AlwaysLifeRegenBonus+=regen-_stoneRegen;_stoneRegen=regen;
    }
    void SyncCorporealForm()
    {
        if(!baseCode.Equals("Acpf",StringComparison.OrdinalIgnoreCase)||Owner==null)return;
        bool ethereal=Owner.TypeId.Equals(NormalFormId,StringComparison.OrdinalIgnoreCase);
        if(ethereal==_corporealEthereal)return;
        // CorporealForm 5b6380/5b63c0 add/remove the owner's ethereal counter.
        if(ethereal)Owner.State.Add(StateModType.Ethereal);
        else Owner.State.Remove(StateModType.Ethereal);
        _corporealEthereal=ethereal;
    }
    void InitializeDruidFormAnimation()
    {
        // Campaigns can create the alternate type directly (Prologue01 nmdm).
        // Its authored AlternateEx property does not select Alternate sequences.
        // Initialize before spawning too, so type templates carry the same form
        // as a unit that reached it through OnEffect. Type replacement restores
        // the normal type's authored properties; do not erase script-added tags.
        if((baseCode.Equals("Arav",StringComparison.OrdinalIgnoreCase)
            ||baseCode.Equals("Abrf",StringComparison.OrdinalIgnoreCase))
            &&IsAlternate&&Owner.AnimationProperties.Add("alternate"))
            Owner.AnimationRequestVersion++;
    }
    public override void OnAdd(){base.OnAdd();InitializeDruidFormAnimation();}
    public override void OnSpawn(){base.OnSpawn();InitializeDruidFormAnimation();if(IsUndeadRestForm)SyncUndeadForm();SyncCorporealForm();}
    public override void OnSetUnitType(){base.OnSetUnitType();InitializeDruidFormAnimation();if(IsUndeadRestForm)SyncUndeadForm();SyncCorporealForm();}
    public override void OnRemove()
    {
        if(_burrowInvisible)Owner.State.Remove(StateModType.Invisible);
        if(_stoneImmune)Owner.State.Remove(StateModType.MagicImmune);
        if(_restSnared)Owner.State.Remove(StateModType.Snare);
        if(_corporealEthereal)Owner.State.Remove(StateModType.Ethereal);
        _corporealEthereal=false;
        Owner.AlwaysLifeRegenBonus-=_stoneRegen;
        _burrowInvisible=_stoneImmune=_restSnared=false;_stoneRegen=0;base.OnRemove();
    }

    public void RefreshAlternateFormData()
    {
        int level=Math.Max(1,Level);
        NormalFormId=NormalizeRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"DataA",level));
        AlternateFormId=NormalizeRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level));
        // ★ UnitID 缺失时回退 DataB。
        //   物编实测这一族把"变身后单位 rawcode"写在两处:
        //     复仇者形态 Aave DataA=uobs / DataB=31 / UnitID=ubsp (有 UnitID)
        //     民兵 Amil     DataA=hpea / DataB=hmil / UnitID=空   (只有 DataB)
        //   基线只读 UnitID -> 民兵点"变形成民兵"时目标形态为空, 毫无变化。
        if(string.IsNullOrWhiteSpace(AlternateFormId))
            AlternateFormId=NormalizeRawcode(RuntimeAbilityNumbers.ReadString(
                ObjectData,"DataB",level));
        TransformDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        // CAbilityAvengerForm +0x308/+0x318 return 852531/852532.
        // Stock's "sphinxform" string does not resolve in the native order table.
        if(baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase))OrderId="avengerform";
    }

    public override void OnLevelUp()=>RefreshAlternateFormData();
    public override void OnLevelDown()=>RefreshAlternateFormData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public (int Gold,int Lumber,int Food) ConversionCost=>MorphCost(IsAlternate?NormalFormId:AlternateFormId);
    (int Gold,int Lumber,int Food) MorphCost(string destination)
    {
        var source=objects.Get(Owner.TypeId);var dest=objects.Get(destination);
        bool pay=(RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0)&16)!=0;
        bool full=Owner.World?.GameplayConfigOrNull?.RelativeUpgradeCost==true;
        return (pay?(dest?.GetInt("goldcost",0)??0)-(full?0:source?.GetInt("goldcost",0)??0):0,
            pay?(dest?.GetInt("lumbercost",0)??0)-(full?0:source?.GetInt("lumbercost",0)??0):0,
            Owner.UsesFood?Math.Max(0,(dest?.GetInt("fused",0)??0)-(source?.GetInt("fused",0)??0)):0);
    }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)
    {
        if(!base.CheckCanUse(target,point))return false;
        if(!baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase))return true;
        string destination=IsAlternate?NormalFormId:AlternateFormId;
        if(objects.Get(destination)==null||Owner.World==null)return false;
        var cost=MorphCost(destination);
        return Owner.World?.SceneJass?.CanPayUnitMorph(Owner,cost.Gold,cost.Lumber,cost.Food) ?? false;
    }
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>
        !baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase)||CheckCanUse(target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        float oldLife=Owner?.Life??0,oldMaxLife=Owner?.MaxLife??0;
        float oldMana=Owner?.Mana??0,oldMaxMana=Owner?.MaxMana??0;
        string current=Owner?.TypeId??"";
        bool becomingAlternate=ForwardOrderId == 0 ? !IsAlternate
            : CastOrderId == ForwardOrderId;
        string destination=becomingAlternate?AlternateFormId:NormalFormId;
        if(baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase))
        {
            if(objects.Get(destination)==null||Owner?.World==null)return;
            var cost=MorphCost(destination);
            if(Owner.World?.SceneJass?.TryPayUnitMorph(Owner,cost.Gold,cost.Lumber,cost.Food)!=true)return;
        }
        bool replaceMountedAbilities=baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase)
            ||baseCode.Equals("Abrf",StringComparison.OrdinalIgnoreCase)
            ||baseCode.Equals("Arav",StringComparison.OrdinalIgnoreCase);
        bool converted=destination.Length==4&&(replaceMountedAbilities
            ?ET.OpenWC3.Game.UnitFactory.ReplaceType(objects,Owner,destination,
                baseCode.Equals("Abrf",StringComparison.OrdinalIgnoreCase)
                ||baseCode.Equals("Arav",StringComparison.OrdinalIgnoreCase))==true
            :ET.OpenWC3.Game.UnitFactory.Transform(objects,Owner,destination)==true);
        if(!converted)
        { {} return; }
        // AvengerForm +0x40c=4ece30 resets mana from the destination type's
        // mana0 lookup (67cec0); it does not retain the statue's mana ratio.
        if(baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase))
        {
            // 5276f0 -> 633000 mode 1: retain the life ratio using native
            // reciprocal/multiply, round via floor(nativeAdd(x, .5)), min 1
            // for living units. A zero maximum-life delta leaves life alone.
            float life=oldLife;
            if(Owner.MaxLife!=oldMaxLife)
            {
                float ratio=oldMaxLife>0
                    ?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(oldLife,oldMaxLife):0;
                float scaled=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(ratio,Owner.MaxLife);
                life=Math.Max(1,MathF.Floor(ET.StandalonePathing.Core.NativeSoftFloat.Add(scaled,.5f)));
            }
            Owner.Life=Math.Clamp(life,0,Owner.MaxLife);
            Owner.Mana=Math.Clamp(Owner.Health.InitialMana,0,Owner.MaxMana);
        }
        if(baseCode.Equals("Abrf",StringComparison.OrdinalIgnoreCase)
            ||baseCode.Equals("Arav",StringComparison.OrdinalIgnoreCase)
            ||baseCode.Equals("Acpf",StringComparison.OrdinalIgnoreCase))
        {
            // Acpf completion 5454f0 also uses shared Morph 5276f0, which
            // calls 633000/652fa0 mode 1 after conversion:
            // changed maxima scale the old ratio and round via native add(.5),
            // while an unchanged maximum preserves the current fractional value.
            Owner.Life=Math.Clamp(MorphRatioValue(oldLife,oldMaxLife,Owner.MaxLife,1),0,Owner.MaxLife);
            Owner.Mana=Math.Clamp(MorphRatioValue(oldMana,oldMaxMana,Owner.MaxMana,0),0,Owner.MaxMana);
        }
        // alternate 形态(熊/乌鸦)靠 "alternate" 动画属性驱动表现层选 Alternate 序列;
        // Transform 内 ApplyUnitTypeTemplate 已重建 AnimationProperties, 这里再按目标形态增删
        if(becomingAlternate) Owner?.AnimationProperties.Add("alternate");
        else Owner?.AnimationProperties.Remove("alternate");
        if(Owner!=null) Owner.AnimationRequestVersion++;
        _reverseScanRemaining = 5f;
    }

    static string NormalizeRawcode(string value)=>
        string.IsNullOrWhiteSpace(value)||value=="-"||value.Length<4
            ?"":value[..4];

    static float MorphRatioValue(float value,float oldMaximum,float newMaximum,float minimum)
    {
        if(oldMaximum==newMaximum)return value;
        float ratio=oldMaximum>0
            ?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(value,oldMaximum):0;
        float scaled=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(ratio,newMaximum);
        return Math.Max(minimum,MathF.Floor(ET.StandalonePathing.Core.NativeSoftFloat.Add(scaled,.5f)));
    }
}
