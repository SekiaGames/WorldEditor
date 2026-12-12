using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3;




public sealed class VampiricAura : AuraAbility
{
    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&base.CanAffect(target)
            &&target.WeaponList.Any(w=>w.WeaponType==WeaponType.Melee&&w.IsEnabledFor(target));
    public override string Name => "吸血光环";
    public VampiricAura()
    {
        OrderId = "auravampiric";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
        AffectsAllies = true;
        Radius = 900f;
    }

    public override void OnTick(float dt)
    {
        // 物编 AUav 实测 Area1~4 = 900(一~四级恒定), 读得到就不走 fallback ->
        // 改中性值 0 行为不变。Radius=0 时光环扫不到目标, "缺 Area"表现为
        // 吸血光环静默失效 + 一条 [物编缺字段] 日志, 可直接定位 rawcode。
        Radius = GetLevelFloat("Area", 0, 0f);
        base.OnTick(dt);
    }

    string AuraBuffRawcode=>BuffRawcodes.FirstOrDefault()??"BUav";
    // Preserve OfType/FirstOrDefault order and the per-candidate BuffRawcodes read;
    // index access removes the boxed list enumerator allocated per target.
    protected override AuraBuff FindExistingBuff(UnitLegacy target)
    {
        IReadOnlyList<Ability> abilities=target.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is VampiricAuraBuff buff&&buff.Rawcode==AuraBuffRawcode)
                return buff;
        return null;
    }
    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {((VampiricAuraBuff)buff).RefreshFrom(this,level);return true;}
}



public sealed class VampiricAuraBuff : AuraBuff
{
    float _remaining=4;
    public float LifeStealPct;   // 0.15 = 吸取造成伤害的 15%
    public override string Name => "吸血";


    public void RefreshFrom(VampiricAura aura,int level)
    {
        float value=aura.GetLevelFloat("Data",1,0);
        float difference=ET.StandalonePathing.Core.NativeSoftFloat.Add(value,-LifeStealPct);
        // Whole 514410 rejects meaningfully weaker values before refreshing.
        if(value<LifeStealPct&&Math.Abs(difference)>=.001f)return;
        _remaining=4;Source=aura.Owner;SourceAura=aura;AuraLevel=level;
        Caster=aura.Owner;SourceAbility=aura;
        if(value>LifeStealPct&&Math.Abs(difference)>=.001f)LifeStealPct=value;
    }
    public override void OnTick(float dt)
    {_remaining-=dt;if(_remaining<=0)Owner.RemoveAbility(this);}

    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}



public sealed class FarSight : Ability
{
    public override string Name => "远视";
    public override AbilityTargetMode TargetMode => AbilityTargetMode.Point;

    public FarSight() { OrderId = "farsight"; Learnable = true; MaxLevel = 3; Level = 0; }

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point) => true;

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        int level = Math.Max(1, Level);
        // 物编 AOfs 实测 Area1~4 = 600/1800/4000/4000(揭示半径), 逐级递增。
        // 旧 fallback 600*level 在 1 级等价, 但 2 级算 1200(物编 1800)、3 级算
        // 1800(物编 4000) —— 数值巧合让"读不到字段"与"读到字段"在前2 级无法区分。
        // 统一取中性值 0: 读到就用物编的真实逐级值, 读不到就是 0 + 诊断日志。
        float radius = ConfiguredAreaOfEffect > 0
            ? ConfiguredAreaOfEffect : 0f;
        // 物编 AOfs Dur1~4 = 8(恒定), 非零 -> 改中性值 0 行为不变。
        float duration = Math.Max(0, GetLevelFloat("Dur", 0, 0f));
        Owner.AddAbility(new FarSightRevealBuff(point, radius, duration,
            GetLevelInt("DataA",0,0)));
        {}
    }
}

// Retain the caster marker for existing UI queries; the native region agent
// owns its timer independently of the caster's death or ability removal.


public sealed class FarSightRevealBuff : Buff
{
    Vec2 _center;
    float _radius;
    int _detectionMode;
    public FarSightRevealBuff(Vec2 center, float radius, float duration,int detectionMode=0)
    {
        _center = center;
        _radius = radius;
        Duration = duration;
        _detectionMode=detectionMode;
    }
    public override string Name => "远视揭示";
    protected override void OnBuffAdd()
    {
        if(Owner.World is World world)
            War3FarSightRevealOps.Begin(world,
                new PlayerReveal(_center.X,_center.Y,_radius,Owner.PlayerId),
                Duration,_detectionMode);
    }
    protected override void OnBuffRemove() { }








}


// ---------- ANfd: 死亡之指 (Finger of Death) ----------
// 4ad1e0: DataA/B feed the lightning; DataC is immediate flat Magic damage.

public sealed class FingerOfDeath : Ability
{
    public override string Name => "死亡之指";
    public override AbilityTargetMode TargetMode => AbilityTargetMode.Unit;

    public FingerOfDeath() { OrderId = "fingerofdeath"; Learnable = true; MaxLevel = 1; Level = 0; }

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
    {
        if (target?.Alive != true) return false;
        return CheckConfiguredTarget(target);
    }

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (target?.Alive != true) return;
        SpellLightningVisuals.CreateBeam(Owner.World,Owner,target,LightningEffects);
        // Native +424 has no hero branch. 685690 builds mask4000 / class0
        // and immediately submits it to the target's +120 damage entry.
        float amount = GetLevelFloat("DataC", 0, 0f);
        {}
        target.TakeDamage(new DamageData
        {
            Source = Owner,
            Amount = amount,
            AttackType = AttackType.Spells,
            DamageType = DamageType.Magic,
        });
    }
}

// ---------- 召唤/转化类共用: 由装配层注入的 CreateUnitById 生成完整物编单位 ---------
internal static class SummonBridge
{
    public static UnitLegacy SpawnFor(UnitLegacy owner, string typeId, Vec2 position)
    {
        if (owner?.World == null || string.IsNullOrWhiteSpace(typeId)
            || typeId == "-" || typeId.Length < 4) return null;
        UnitLegacy created = owner.World.CreateUnitById?.Invoke(typeId[..4], owner.Team, position);
        if (created == null) return null;
        created.PlayerId = owner.PlayerId;
        owner.World.Spawn(created);
        EventBus.Fire(owner.World, new EventContext
        {
            Event = GameEvent.UnitSummoned, Source = owner, Target = created,
            TriggerUnit = created, TriggerPlayerId = owner.PlayerId,
            SummoningUnit = owner, SummonedUnit = created,
        });
        return created;
    }
}


// ---------- ANsl: 灵魂保存 (Malganis - Soul Preservation) ----------
// 4adcf0 -> BNsl: protect the target until removal, then transfer ownership and
// kill it (49adc0). Neither DataA nor UnitID is consumed by these native paths.

public sealed class SoulPreservation : Ability
{
    public override string Name => "灵魂保存";
    public override AbilityTargetMode TargetMode => AbilityTargetMode.Unit;

    public SoulPreservation() { OrderId = "soulpreservation"; Learnable = true; MaxLevel = 1; Level = 0; }
    public IRuntimeObjectData PreservationBuffData { get; set; }
    public Action<UnitLegacy> MagicImmunityCleanup { get; set; }

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
        => target?.Alive == true && !target.Removed && CheckConfiguredTarget(target);

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (target?.Alive != true || target.Removed) return;
        float duration=GetLevelFloat(target.UsesHeroSpellRules?"HeroDur":"Dur");
        var existing=target.Abilities.OfType<SoulPreservationBuff>().FirstOrDefault();
        if(existing!=null){existing.RefreshPreservation(duration);return;}
        var buff=new SoulPreservationBuff { MagicImmunityCleanup=MagicImmunityCleanup };
        buff.BindBuffObjectData("BNsl",PreservationBuffData??ObjectData,Math.Max(1,Level),Owner,this);

        buff.Duration=Math.Max(0,duration);buff.Permanent=duration<=0;
        target.AddAbility(buff);
    }
}


public sealed class SoulPreservationBuff : Buff
{
public SoulPreservationBuff() { _magic=false; }
    bool _protected;
    public override string Name=>"灵魂保存";
    public Action<UnitLegacy> MagicImmunityCleanup { get; init; }
    public void RefreshPreservation(float duration)
    {
        if(Permanent || (duration>0 && RemainingSeconds>=duration))return;
        Duration=Math.Max(0,duration);Permanent=duration<=0;RefreshExpiration();
    }
    protected override void OnBuffAdd()
    {
        _protected=true;
        Owner.AddState(StateModType.Invulnerable);
        Owner.AddState(StateModType.MagicImmune);
        if(MagicImmunityCleanup!=null)MagicImmunityCleanup(Owner);
        else foreach(var buff in Owner.Abilities.OfType<Buff>()
            .Where(buff=>buff.Magic&&!buff.Aura&&!buff.TimedLife).ToArray())
            if(Owner.Abilities.Contains(buff))Owner.RemoveAbility(buff);
    }
    protected override void OnBuffRemove()
    {
        if(!_protected)return;
        _protected=false;
        Owner.RemoveState(StateModType.Invulnerable);
        Owner.RemoveState(StateModType.MagicImmune);
        if(!Owner.Alive||Owner.Removed)return;
        UnitLegacy caster=Caster?.Removed==false&&Caster.World==Owner.World?Caster:null;
        int previousOwner=Owner.PlayerId;
        Owner.PlayerId=caster?.PlayerId??13;
        if(caster!=null)
        {
            Owner.Team=caster.Team;
            Owner.TeamColorIndex=Owner.TypeTeamColorIndex>=0?Owner.TypeTeamColorIndex:caster.TeamColorIndex;
            Owner.HasCustomTeamColor=false;
        }
        EventBus.Fire(Owner.World, new EventContext
        {
            Event=GameEvent.UnitChangedOwner,Source=Owner,Target=Owner,TriggerUnit=Owner,
            TriggerPlayerId=previousOwner,PreviousOwnerId=previousOwner,
        });
        // Direct death, not damage: shields, resistance and other invulnerability
        // sources cannot prevent the native 65c480 transition.














        if(Owner.Alive&&!Owner.Removed)Owner.Death.Die(caster);

    }
}

// ---------- ANdc: 黑暗转换 (Malganis - Dark Conversion) ----------
// DataA is the object-data race (commoner), UnitID is the resulting unit.
// ANdc has a cast delay; the campaign's SNdc starts the conversion immediately.

public sealed class DarkConversion : Ability
{
    public override string Name => "黑暗转换";
    public override AbilityTargetMode TargetMode => AbilityTargetMode.Unit;

    public DarkConversion() { OrderId = "darkconversion"; Learnable = true; MaxLevel = 1; Level = 0; }
    public override (float Point, float Recovery) PrepareCastTiming(UnitLegacy target)
        => (Math.Max(0, GetLevelFloat("Cast")), Owner.CastBackswingSeconds);

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
    {
        if (target?.Alive != true || target.Removed) return false;
        string source = GetLevelString("DataA");
        return string.IsNullOrWhiteSpace(source)
            || source == "-"
            || string.Equals(target.ObjectDataRace, source,
                StringComparison.OrdinalIgnoreCase);
    }

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (!CheckCanTarget(target, point)) return;
        string resultId = GetLevelString("UnitID");
        if (string.IsNullOrWhiteSpace(resultId) || resultId == "-") return;
        foreach (var existing in target.Abilities.OfType<DarkConversionBuff>().ToArray())
            target.RemoveAbility(existing);







        var buff = new DarkConversionBuff(resultId)
        {
            Caster = Owner, SourceAbility = this,

            Duration = Math.Max(0, GetLevelFloat("Dur")),
            Rawcode = BuffRawcodes.FirstOrDefault() ?? "",
        };
        target.AddAbility(buff);
    }
}


sealed class DarkConversionBuff : Buff
{
    string resultId;
    public DarkConversionBuff(string resultId) {_magic=false; this.resultId = resultId; _positive = false; }
    bool _controlApplied;
    public override string Name => "黑暗转换";
    public override bool TickRunsWhilePaused => true;
    protected override void OnBuffAdd()
    {
        // 4fa8c0 -> 4fab50 increments the same +ec/+54 counters as Sleep.
        // Conversion has its own damage handler, so damage does not wake it.
        Owner.AddState(StateModType.Sleep);
        Owner.Orders.InterruptCurrentCast();
        Owner.Abilities.CancelChannel();
        Owner.AddState(StateModType.InternalPause);
        _controlApplied=true;
    }
    protected override void OnBuffRemove()
    {
        if(!_controlApplied)return;
        Owner.RemoveState(StateModType.Sleep);
        Owner.RemoveState(StateModType.InternalPause);
        _controlApplied=false;
    }
    public override void OnTick(float dt)
    {
        if (RemainingSeconds > 0) return;
        Owner.RemoveAbility(this);
        if (!Owner.Alive || Owner.Removed || Caster?.World != Owner.World) return;
        var position = Owner.Pos;
        // Conversion must not be reduced by armor, spell resistance or shields.
        // Create first so an unresolved object cannot destroy the original unit.
        UnitLegacy created = SummonBridge.SpawnFor(Caster, resultId, position);
        if (created == null) return;
        Owner.Life = 0;
        Owner.Death.Die(Caster);
    }
}
