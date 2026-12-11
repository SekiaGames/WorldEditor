namespace ET.OpenWC3;

// ========== 法球: 吸血 (攻击者 PostDamageListener, 命中后按伤害回血) ==========


public sealed class VampiricOrb : Ability
{
    public VampiricOrb() { _isPassiveOverride = true; }
    public override string Name => "吸血法球";
    public float Amount = 0.5f;   // 吸取造成伤害的 50%
}
