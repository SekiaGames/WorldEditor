namespace ET.OpenWC3.Game;

/// <summary>
/// Ethereal（Aetl / CAbilityEthereal）。
/// Game.dll 类本身没有额外字段；能力存在且等级大于 0 时贡献一个计数式虚无状态。
/// </summary>


public sealed class RuntimeEtherealAbility : Ability
{
    public override string Name => ObjectData?.GetString("Name",
        ObjectData.GetString("EditorName", Rawcode)) ?? Rawcode;
}
