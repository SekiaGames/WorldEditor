using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Wind Walk（AOwk）：淡入隐身、移动速度、破隐攻击附加伤害和真实 Buff。</summary>


public sealed class RuntimeWindWalkAbility(War3ObjectData objects) : Ability
{
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override IReadOnlyList<string> RuntimePreloadArts=>_runtimePreloadArts;
    public float FadeDuration { get; private set; }
    public float MoveSpeedFactor { get; private set; }
    public float BackstabDamage { get; private set; }
    public bool BackstabCannotMiss { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string WindWalkBuffRawcode { get; private set; }="";

    public void RefreshWindWalkData()
    {
        int level=Math.Max(1,Level);
        FadeDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0);
        BackstabDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        BackstabCannotMiss=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0)!=0;
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        WindWalkBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(WindWalkBuffRawcode.Length>4)
            WindWalkBuffRawcode=WindWalkBuffRawcode[..4];
        string art=objects?.GetBuff(WindWalkBuffRawcode)?.GetString(
            "TargetArt","");
        _runtimePreloadArts=string.IsNullOrWhiteSpace(art)
            ?Array.Empty<string>():new[]{art.SplitConfig(',', StringSplitOptions.TrimEntries)[0]};
    }

    public override void OnLevelUp()=>RefreshWindWalkData();
    public override void OnLevelDown()=>RefreshWindWalkData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner==null)return;
        foreach(RuntimeWindWalkBuff existing in Owner.Abilities
                    .OfType<RuntimeWindWalkBuff>().ToArray())
            Owner.RemoveAbility(existing);
        string art=objects?.GetBuff(WindWalkBuffRawcode)?.GetString("TargetArt","");
        if(string.IsNullOrWhiteSpace(art)&&_runtimePreloadArts.Count>0)
            art=_runtimePreloadArts[0];
        var buff=new RuntimeWindWalkBuff(FadeDuration,MoveSpeedFactor,
            BackstabDamage,art,BackstabCannotMiss);
        BuffTypeData data=objects?.GetBuff(WindWalkBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(WindWalkBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(WindWalkBuffRawcode,ObjectData,
            Math.Max(1,Level));
        buff.Owner=Owner;
        buff.ApplyDuration(NormalDuration,HeroDuration);
        Owner.AddAbility(buff);
    }
}


public sealed class RuntimeWindWalkBuff(
    float fadeDuration,float moveSpeedFactor,float backstabDamage,
    string windWalkArt=null,bool cannotMiss=false) : Buff
{
    public int AttackEffectPriority=>0xb;
    public bool StopsAttackEffectSelection=>false; // 586f00 returns zero.
    float _fadeRemaining;
    float _appliedMove;
    bool _invisible;
    bool _revealedForAttack;
    bool _backstabConsumed;
    bool _collisionDisabled;

    public override string Name=>
        ObjectData?.GetString("Bufftip","Wind Walk")??"Wind Walk";
    public float FadeDuration=>fadeDuration;
    public float MoveSpeedFactor=>moveSpeedFactor;
    public float BackstabDamage=>backstabDamage;
    // 隐身烟雾模型: 让风行者身上挂淡蓝烟雾(原版疾风步标志视觉)。
    public override string VisualModelPath=>
        !string.IsNullOrWhiteSpace(windWalkArt)?windWalkArt:base.VisualModelPath;

    protected override void OnBuffAdd()
    {
        // EP79: Wind Walk's attach hook switches collision channels before
        // the invisibility fade. The current channel model uses a counted
        // unit-collision exemption; terrain/building pathing remains active.
        Owner.AddState(StateModType.DisableUnitCollision);
        Owner.AddState(StateModType.DisableAutoAttack);
        _collisionDisabled=true;
        _appliedMove=Owner.MoveSpeedBase*moveSpeedFactor;
        Owner.SpeedBonus+=_appliedMove;
        _fadeRemaining=Math.Max(0,fadeDuration);
        if(_fadeRemaining<=0)ApplyInvisibility();
    }

    protected override void OnBuffRemove()
    {
        RemoveInvisibility();
        Owner.RemoveState(StateModType.DisableAutoAttack);
        Owner.SpeedBonus-=_appliedMove;
        _appliedMove=0;
        if(_collisionDisabled)
        {
            Owner.RemoveState(StateModType.DisableUnitCollision);
            _collisionDisabled=false;
            // Native removal rechecks its current position through vt[180].
            // Preserve exemptions owned by other buffs and only publish an
            // actual relocation when the existing bounded search succeeds.
            World world=Owner.World;
            if(world?.PathingMap!=null&&Owner.Alive&&!Owner.Removed
                &&!Owner.State.Is(StateModType.DisableUnitCollision))
            {
                int level=world.Terrain.GetVisionLevel(Owner.Pos.X,Owner.Pos.Y);
                if(world.PathingMap.TryFindNearestLegalPointInclusive(Owner,Owner.Pos,4,
                    out Vec2 point,candidate=>world.Terrain.GetVisionLevel(candidate.X,candidate.Y)==level)
                    &&Vec2.Dist(point,Owner.Pos)>0.001f)
                    world.SetUnitPosition(Owner,point);
            }
        }
    }

    public override void OnTick(float dt)
    {
        if(RemainingSeconds<=0)
        {
            base.OnTick(dt);
            return;
        }
        if(!_invisible&&!_revealedForAttack&&!_backstabConsumed)
        {
            _fadeRemaining=Math.Max(0,_fadeRemaining-Math.Max(0,dt));
            if(_fadeRemaining<=World.TickSeconds*.5f)ApplyInvisibility();
        }
    }

    public override void OnOwnerActionStarted()
    {
        if(!_invisible)return;
        RemoveInvisibility();
        _revealedForAttack=true;
    }

    public override void OnOwnerAbilityCast(Ability ability)
    {
        if(_revealedForAttack&&ability!=SourceAbility)
            Owner.RemoveAbility(this);
    }

    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack)CaptureBackstab();
    }

    public void PrepareAttack(UnitLegacy target)
    {
        if(target?.Alive==true)CaptureBackstab();
    }

    void CaptureBackstab()
    {
        if(!_revealedForAttack||_backstabConsumed||Owner?.World==null)return;
        _backstabConsumed=true;
        _revealedForAttack=false;
        // 586f00 writes this attack's component and DataD/400 flag, then
        // arms the buff's .01-second cleanup. A missile keeps its own values.
        Duration=.01f;Permanent=false;RefreshExpiration(roundUp:true);
        UnitBackstab backstab=War3UnitBridge.GetOrAddBackstab(Owner);
        if(backstab!=null)
        {
            backstab.Bonus=backstabDamage;
            backstab.CannotMiss=cannotMiss;
        }
    }

    void ApplyInvisibility()
    {
        if(_invisible)return;
        Owner.AddState(StateModType.Invisible);
        _invisible=true;
    }

    void RemoveInvisibility()
    {
        if(!_invisible)return;
        Owner.RemoveState(StateModType.Invisible);
        _invisible=false;
    }
}
