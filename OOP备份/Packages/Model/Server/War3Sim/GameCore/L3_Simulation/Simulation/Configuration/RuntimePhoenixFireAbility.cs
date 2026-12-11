﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityPhoenixFire（Apxf）：按技能冷却自动向范围内敌人发射火焰，
/// 命中造成 DataA 初伤并用 DataB/Dur 创建周期伤害 Buff。
/// </summary>


public sealed class RuntimePhoenixFireAbility : Ability
{
    readonly War3ObjectData _objects;
    public RuntimePhoenixFireAbility(War3ObjectData objects) { _objects = objects; NativeCommandProviderEmpty = true; }
    TargetFlags _allowedTargets;
    float _fireRemaining;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    // ★ 原版 CAbilityPhoenixFire 的 +0x1c0 命令提供者是语义空函数(ret N):
    //   这条能力全自动索敌, 命令卡上**从来不画按钮**。物编 [Apxf] 虽然带
    //   Art=BTNMarkOfFire.blp 与 Buttonpos=0,2, 但那只是 WE 里识别能力的字段,
    //   原版运行时不据此生成命令格 —— 项目曾据此在凤凰命令卡第二行画出
    //   一个不可点的火焰图标。
    public float InitialDamage { get; private set; }
    public float DamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float Radius { get; private set; }
    public string PhoenixFireBuffRawcode { get; private set; }="";

    public void RefreshPhoenixFireData()
    {
        int level=Math.Max(1,Level);
        InitialDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        PhoenixFireBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(PhoenixFireBuffRawcode.Length>4)
            PhoenixFireBuffRawcode=PhoenixFireBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        _fireRemaining=0;
    }
    public override void OnLevelUp()=>RefreshPhoenixFireData();
    public override void OnLevelDown()=>RefreshPhoenixFireData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(Owner?.World==null||Level<=0||!Owner.Alive)return;
        _fireRemaining-=dt;
        if(_fireRemaining>0)return;
        UnitLegacy target = FindTarget();
        if(target==null)return;
        _fireRemaining=Math.Max(World.TickSeconds,Cooldown);
        War3AbilityMissileOps.Create(Owner.World, Owner,target,MissileArt,
            MissileSpeed>0?MissileSpeed:1000,MissileArc,Impact,
            homing:MissileHoming);
    }

    internal UnitLegacy FindTarget()
    {
        World world=Owner.World;
        var candidates=world.RentUnitListForAura();
        try
        {
            world.CollectNearbyUnitsInWorldOrder(Owner.Pos,Radius,candidates);
            int count=0;
            for(int i=0;i<candidates.Count;i++)
            {
                UnitLegacy unit=candidates[i];
                // 6264c0 excludes sleeping units and any Phoenix Fire Buff,
                // regardless of source ability or authored Buff rawcode.
                if(!unit.Alive||unit.Removed||unit.State.Sleeping
                    ||!unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                    ||Vec2.Dist(Owner.Pos,unit.Pos)>Radius||HasActiveBuff(unit))continue;
                candidates[count++]=unit;
            }
            // 615180 -> 675f30 uses stream 38 and a high-word bounded draw.
            // Singleton pools consume a draw too; empty pools consume none.
            return count==0?null:candidates[world.ScriptRandom.Stream(38).NextDie(count)];
        }
        finally{world.ReturnUnitListForAura(candidates);}
    }

    static bool HasActiveBuff(UnitLegacy target)
    {
        var abilities=target.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is RuntimePhoenixFireBuff)return true;
        return false;
    }

    void Impact(World world,UnitLegacy target)
    {
        if(target?.Alive!=true)return;
        if(InitialDamage>0)target.TakeDamage(new DamageData
        {
            Source=Owner,
            Amount=InitialDamage,
            AttackType=AttackType.Spells,
            DamageType=DamageType.Magic,
        });
        float duration=target.IsHero?HeroDuration:NormalDuration;
        if(!target.Alive||duration<=0
            ||(DamagePerSecond<=0&&PhoenixFireBuffRawcode.Length!=4))return;
        foreach(var item in target.Abilities.Snapshot())
            if(item is RuntimePhoenixFireBuff existing&&ReferenceEquals(existing.SourceAbility,this))
                target.RemoveAbility(existing);
        var buff=new RuntimePhoenixFireBuff(DamagePerSecond);
        BuffTypeData data=_objects?.GetBuff(PhoenixFireBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(PhoenixFireBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(PhoenixFireBuffRawcode,ObjectData,
            Math.Max(1,Level));
        buff.Duration=duration;
        target.AddAbility(buff);
    }
}



sealed class RuntimePhoenixFireBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimePhoenixFireBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    float _damageTimer=1;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Phoenix Fire")??"Phoenix Fire";
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnTick(float dt)
    {
        _damageTimer-=dt;
        while(_damageTimer<=0&&Owner.Alive)
        {
            _damageTimer+=1;
            if(damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster,
                Amount=damagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
