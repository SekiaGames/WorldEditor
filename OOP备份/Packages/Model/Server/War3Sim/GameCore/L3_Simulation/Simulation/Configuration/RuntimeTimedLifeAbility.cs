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
    string BaseCode => RuntimeAbilityNumbers.ResolveBaseCode(ObjectData);
    internal bool DisappearsOnDeath => BaseCode is "BOsf" or "BNsg" or "BNsq";
    internal bool DurationConfigured=>_durationConfigured;
    internal string TimedLifeBaseCode=>BaseCode;
    internal bool TimedLifeDisappearsOnDeath=>DisappearsOnDeath;
    protected override void OnBuffAdd()=>TimedLifeBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>TimedLifeBuffSystem.OnBuffRemove(this);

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


    // UnitLegacy.Step 在其他能力 tick 之前推进倒计时并触发死亡，避免两个计时源漂移。


}
