using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3;

[EnableClass]
public abstract class Ability
{
    internal AbilityUnattachedState _unattached = new();
    internal ref AbilityCastState CastState => ref (this.Member.Entity is { } castMember ? ref castMember.Cast : ref _unattached.Cast);
    internal ref AbilityBuffState BuffState => ref (this.Member.Entity is { } buffMember ? ref buffMember.Buff : ref _unattached.Buff);
    internal ref AbilityAttackState AttackState => ref (this.Member.Entity is { } attackMember ? ref attackMember.Attack : ref _unattached.Attack);
    internal ref AbilityMoveState MoveState => ref (this.Member.Entity is { } moveMember ? ref moveMember.Move : ref _unattached.Move);
    internal ref AbilityWarpState WarpState => ref (this.Member.Entity is { } warpMember ? ref warpMember.Warp : ref _unattached.Warp);
    internal ref AbilityRallyState RallyState => ref (this.Member.Entity is { } rallyMember ? ref rallyMember.Rally : ref _unattached.Rally);
    internal ref AbilityGoldMineState GoldMineState => ref (this.Member.Entity is { } mineMember ? ref mineMember.GoldMine : ref _unattached.GoldMine);
    public static bool TryBlockIncomingSpell(UnitLegacy target, Ability incoming, System.Collections.Generic.IReadOnlyList<Ability> candidates)
        => AbilitySystem.TryBlockIncomingSpell(target, incoming, candidates);
    public int RequiredHeroLevel(int forLevel) => AbilityDataSystem.RequiredHeroLevel(this, forLevel);
    public bool IsDisabledExcept(AbilityDisableType ignored) => AbilityDataSystem.IsDisabledExcept(this, ignored);
    public void Disable(AbilityDisableType t) => AbilityDataSystem.Disable(this, t);
    public void Enable(AbilityDisableType t) => AbilityDataSystem.Enable(this, t);
    public void SetTechTreeLocked(bool locked) => AbilityDataSystem.SetTechTreeLocked(this, locked);

    public bool IsTechTreeLocked
    {
        get => this.Member.Entity is { } t ? t.IsTechTreeLocked : _unattached.IsTechTreeLocked;
        internal set { if (this.Member.Entity is { } t) t.IsTechTreeLocked = value; else _unattached.IsTechTreeLocked = value; }
    }
    internal const float AutoCastIdleRetrySeconds = 3f;
    internal const float AutoCastPostCastMinSeconds = 1f;
}
