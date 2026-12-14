namespace ET.OpenWC3.Game;

/// <summary>
/// Permanent Invisibility（Apiv）：静止到 Dur 后进入隐身；攻击或法术生效时
/// 只撤销本能力贡献的 Invisible 状态，并重新开始淡入计时。
/// </summary>


public class RuntimePermanentInvisibilityAbility : Ability
{
    internal void ApplyOnRemove()
    {
        PermanentInvisibilitySystem.RemoveAndUnsuppress(this);
    }

    internal void ApplyOnAdd()
    {
        PermanentInvisibilitySystem.RefreshAfterLevelChange(this);
    }

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;



    public override void OnDisabledStateChanged()=>PermanentInvisibilitySystem.OnDisabled(this);



    public override void OnOwnerActionStarted()=>PermanentInvisibilitySystem.StartFade(this);

    public override void OnDeath()
    {
        PermanentInvisibilitySystem.RemoveAndUnsuppress(this);
        base.OnDeath();
    }

}
