namespace ET.OpenWC3.Game;

/// <summary>
/// Ethereal（Aetl / CAbilityEthereal）。
/// Game.dll 类本身没有额外字段；能力存在且等级大于 0 时贡献一个计数式虚无状态。
/// </summary>


public sealed class RuntimeEtherealAbility : Ability
{
    bool _applied;

    public override string Name => ObjectData?.GetString("Name",
        ObjectData.GetString("EditorName", Rawcode)) ?? Rawcode;

    public override void OnAdd() => RefreshEtherealState();
    public override void OnSpawn() => RefreshEtherealState();
    public override void OnLevelUp() => RefreshEtherealState();
    public override void OnLevelDown() => RefreshEtherealState();

    public override void OnRemove()
    {
        if (!_applied || Owner == null) return;
        Owner.State.Remove(StateModType.Ethereal);
        _applied = false;
    }

    public void RefreshEtherealState()
    {
        bool shouldApply = Owner != null && Level > 0;
        if (shouldApply == _applied) return;
        if (shouldApply) Owner.State.Add(StateModType.Ethereal);
        else Owner.State.Remove(StateModType.Ethereal);
        _applied = shouldApply;
    }
}
