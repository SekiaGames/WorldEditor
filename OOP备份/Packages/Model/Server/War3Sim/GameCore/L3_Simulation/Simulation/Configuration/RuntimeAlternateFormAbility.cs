using System;
namespace ET.OpenWC3.Game;

/// <summary>Raven/Bear Form（Arav/Abrf）：在 DataA 普通形态和 UnitID 替代形态间切换。</summary>

public class RuntimeAlternateFormAbility(
    War3ObjectData objects, string baseCode) : Ability
{
    internal War3ObjectData Objects=>objects;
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
    internal double _reverseScanRemaining = 5d;
    internal float _undeadScanRemaining=1f,_stoneRegen;
    internal float _corporealScanRemaining=1f;
    internal bool _burrowInvisible,_stoneImmune,_restSnared;
    internal bool _corporealEthereal;
    internal bool IsUndeadRestForm=>baseCode.Equals("Abur",StringComparison.OrdinalIgnoreCase)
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

    internal bool CanUseCorporealComputer()=>RuntimeDruidSpellAi.IsComputerEnabled(Owner)
        &&RuntimeDruidSpellAi.CanInterrupt(Owner)
        &&NativeSpellAiAdmission.AllowsCombatOrder(Owner)
        &&CheckCastOrder(ResolveCastOrderId(0))&&CheckCanUse(null,Owner.Pos);

    internal void SyncUndeadForm()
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
    internal void SyncCorporealForm()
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
        if(baseCode.Equals("Aave",StringComparison.OrdinalIgnoreCase))OrderId="avengerform";
    }

    public override void OnLevelUp()=>RefreshAlternateFormData();
    public override void OnLevelDown()=>RefreshAlternateFormData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public (int Gold,int Lumber,int Food) ConversionCost=>MorphCost(IsAlternate?NormalFormId:AlternateFormId);
    internal (int Gold,int Lumber,int Food) MorphCost(string destination)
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

    public override void OnEffect(UnitLegacy target,Vec2 point)=>AlternateFormAbilitySystem.OnEffect(this,target,point);


    static string NormalizeRawcode(string value)=>
        string.IsNullOrWhiteSpace(value)||value=="-"||value.Length<4
            ?"":value[..4];

    internal static float MorphRatioValue(float value,float oldMaximum,float newMaximum,float minimum)
    {
        if(oldMaximum==newMaximum)return value;
        float ratio=oldMaximum>0
            ?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(value,oldMaximum):0;
        float scaled=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(ratio,newMaximum);
        return Math.Max(minimum,MathF.Floor(ET.StandalonePathing.Core.NativeSoftFloat.Add(scaled,.5f)));
    }
}
