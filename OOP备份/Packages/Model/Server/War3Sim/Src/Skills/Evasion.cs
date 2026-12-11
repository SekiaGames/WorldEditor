using System;
namespace ET.OpenWC3;

// AEev 对标 CAbilityEvasion(FUN_6f5bc620): 46f3a0取最大可用来源，只掷一次，无 PRD;
// 技能被禁用(沉默/锁定)时来源不参与掷点(vt+0x268 可用门禁)。


public sealed class Evasion : Ability
{
    float _appliedEvasion;
    public override string Name => "闪避";
    public Evasion() { OrderId = "evasion"; Learnable = true; MaxLevel = 3; Level = 0; _isPassiveOverride = true; }
    public override void OnAdd() => RefreshEvasion();
    public override void OnLevelUp() => RefreshEvasion();
    public override void OnLevelDown() => RefreshEvasion();
    public override void OnDisabledStateChanged() => RefreshEvasion();
    public override void OnRemove()
    {
        if (Owner == null) return;
        Owner.Health.RemoveEvasionSource(_appliedEvasion);
        _appliedEvasion = 0;
    }
    void RefreshEvasion()
    {
        if (Owner == null) return;
        Owner.Health.RemoveEvasionSource(_appliedEvasion);
        _appliedEvasion = Level > 0 && !IsDisabled
            ? Math.Clamp(GetLevelFloat("Data", 1, 0f), 0, 1) : 0;
        if (_appliedEvasion > 0) Owner.Health.AddEvasionSource(_appliedEvasion);
    }
}
