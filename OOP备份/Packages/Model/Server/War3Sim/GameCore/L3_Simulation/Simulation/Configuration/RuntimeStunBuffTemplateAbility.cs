namespace ET.OpenWC3.Game;

/// <summary>
/// CBuffStun（BUst）：JASS 通过 UnitAddAbility/UnitRemoveAbility 挂载的持久眩晕模板。
/// 生命周期由调用方移除，不使用普通限时 Buff 的零时长自动到期。
/// </summary>


public sealed class RuntimeStunBuffTemplateAbility : Buff
{
    public RuntimeStunBuffTemplateAbility() { _positive=false; }
    bool _applied;
    public override string Name=>ObjectData?.GetString(
        "Bufftip",ObjectData.GetString("Name","Stun"))??"Stun";
    protected override void OnBuffAdd()
    {
        if(_applied)return;
        Owner.AddState(StateModType.Stun);
        _applied=true;
    }
    protected override void OnBuffRemove()
    {
        if(!_applied)return;
        Owner.RemoveState(StateModType.Stun);
        _applied=false;
    }
    public override void OnTick(float dt) { }
}
