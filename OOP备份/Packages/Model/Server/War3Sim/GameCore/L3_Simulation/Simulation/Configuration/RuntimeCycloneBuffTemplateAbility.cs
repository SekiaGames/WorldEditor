namespace ET.OpenWC3.Game;

/// <summary>
/// CBuffCyclone（Bcyc）：JASS 动态挂载并自行移除的持久旋风状态。
/// 原始模板没有持续时间字段，因此不能走普通零时长 Buff 到期逻辑。
/// </summary>


public sealed class RuntimeCycloneBuffTemplateAbility : Buff
{
    public RuntimeCycloneBuffTemplateAbility() { _positive = false; }

    public override string Name=>ObjectData?.GetString(
        "Bufftip",ObjectData.GetString("Name","Cyclone"))??"Cyclone";

    protected override void OnBuffAdd() => CycloneBuffTemplateSystem.Apply(this);

    protected override void OnBuffRemove() => CycloneBuffTemplateSystem.Clear(this);
}
