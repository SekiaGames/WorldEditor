using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Timed Life（Btlf/BTLF）由 UnitApplyTimedLife 提供持续时间；单位主循环负责
/// 确定性倒计时和到期死亡，本 Buff 负责模板身份、驱散分类及字段生命周期。
/// </summary>


public sealed class RuntimeTimedLifeAbility : Buff
{
    readonly bool _durationConfigured;
    bool _aiNotified;
    bool _disappearancePlayed;
    string BaseCode => RuntimeAbilityNumbers.ResolveBaseCode(ObjectData);
    bool DisappearsOnDeath => BaseCode is "BOsf" or "BNsg" or "BNsq";
    void NotifyAi()
    {
        if (_aiNotified || Owner.World == null) return;
        _aiNotified = true;
    }
    public override void OnSpawn() => NotifyAi();

    public RuntimeTimedLifeAbility() {_magic=false; TimedLife=true; _spellStealable=false; }
    public RuntimeTimedLifeAbility(float duration,bool permanent=false)
    {_magic=false; TimedLife=true;
        Duration=Math.Max(0,duration);
        Permanent=permanent;
        _durationConfigured=true;
    }

    public override string Name=>ObjectData?.GetString("Bufftip",
        ObjectData.GetString("Name","有时限的生命"))??"有时限的生命";
    // CBuffTimedLife/CBuffWaterElemental +334=3DD150 returns zero.

    protected override void OnBuffAdd()
    {
        if(!_durationConfigured)return;
        // 512ff0 asks +360; CBuffWaterElemental returns zero (4fcbb0),
        // clearing unit+5c bit200 and setting bit1000. Generic BTLF keeps
        // the corpse policy. Custom aliases retain their base buff identity.
        if(BaseCode.Equals("BHwe",StringComparison.Ordinal) || DisappearsOnDeath)
        {
            Owner.Decays=false;
            Owner.Death.RevivalForbidden=true;
        }
        Owner.TimedLifeBuffRawcode=Rawcode;
        Owner.TimedLifeRemaining=Permanent?-1f:Duration;
    }

    protected override void OnBuffRemove()
    {
        if(!Owner.TimedLifeBuffRawcode.Equals(Rawcode,
               StringComparison.OrdinalIgnoreCase))return;
        War3UnitBridge.RemoveTimedLife(Owner);
        Owner.TimedLifeBuffRawcode="";
        Owner.TimedLifeRemaining=-1f;
    }

    public override void OnAdd()
    {
        OnBuffAdd();
        NotifyAi();
        {}
    }

    // UnitLegacy.Step 在其他能力 tick 之前推进倒计时并触发死亡，避免两个计时源漂移。
    public override void OnTick(float dt) { }

    public override void OnDeath()
    {
        // Real BOsf/BNsg/BNsq +358/+35c return one: 514df0 -> 3ede30,
        // first Effectart, then unit removal. BNin/BTLF return zero.
        if(DisappearsOnDeath && !_disappearancePlayed && !Owner.ExplicitlyHidden && !Owner.Removed)
        {
            _disappearancePlayed=true;
            string art=RuntimeConfigCache.ReadArts(ObjectData?.GetString("Effectart","")??"")
                .FirstOrDefault();
            if(!string.IsNullOrWhiteSpace(art))
                Owner.World?.AddSpecialEffect(art,Owner.Pos,lifeSpan:ObjectDataArtLifeSpan,height:Owner.FlyHeight);
            Owner.Death.DisappearAfterDeath();
        }
        base.OnDeath();
    }
}
