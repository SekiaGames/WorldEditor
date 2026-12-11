using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

[EnableClass]
internal sealed class TargetAttackExecution
{


        bool CanAutoAttackTarget(UnitLegacy u, UnitLegacy target, bool requireImmobileRange = false)
            => u.CanAutoAttackTarget(target, requireImmobileRange);
        public readonly COrderTarget Command;

        CAbilityAttack _host;
        readonly bool _autoRetarget;
        readonly bool _allowChase;
        UnitLegacy Target { get=>Command.Target; set=>Command.Target=value; }
        public TargetAttackExecution(CAbilityAttack ability,COrderTarget command,
            Func<COrderTarget,bool> isAutoRetarget,Func<COrderTarget,bool> allowChase)
        {

            _host=ability;
            Command=command;
            _autoRetarget=isAutoRetarget(command);
            _allowChase=allowChase(command);
        }
        public void Begin(UnitLegacy u)
        {
            // 显式攻击指令: 允许攻击友军/中立 (A地板上的友军也能打)
            if(!_autoRetarget)(u).ForceAttackIgnoreFaction=true;
            var attack = _host;
            if (attack != null)
            {
                
                // Retain an alarm only when this refresh names the same target.
                // The old first-source lock must not replace a newly selected source.
                if (!_autoRetarget || !ReferenceEquals(Target,_host.RetaliationTarget))
                {
                    _host.ClearRetaliationAlarm();
                }
                _host.EngagedTarget = Target;
            }
            (u).Transform.EnsureMovementBaseline((u).World?.Tick ?? 0);
            // A newly installed attack behavior needs its own complete contact
            // observation window.  LastMovedTick deliberately survives orders,
            // so using it immediately would classify a fresh target as stalled on
            // its first tick after a previous chase/contact ended.
            _host?.Reset();
            NotifyAcquiredTarget(u,Target);
        }
        public void End(UnitLegacy u, bool interrupted)
        {
            (u).ForceAttackIgnoreFaction=false;
            EndChase(u, interrupted);
            if (_host.HasPendingExecution) return;
            _host?.Reset();
            if (ReferenceEquals(_host.EngagedTarget, Target))
                _host.EngagedTarget = null;
            if (!interrupted)
            {
                _host?.TryArmRootReturn(u,Command);
                _host.ClearRetaliationAlarm();
                _host.RestartAcquisition(u);
            }
        }
        // 攻击冷却保存在单位身上，不靠锁死行为维持。
        public COrder Execute(UnitLegacy u, float dt)
        {
            COrder dispatchOwner = (u).Current;
            var attack = _host;
            // 479c00 arms an ability timer without replacing the public head.
            // Retirement on delivery remains this host task adapter's boundary.
            if (attack != null && _host.OwnsGuardReturn(Command) == true)
                return _host.GuardReturnDelivered(Command) == true ? null : Command;
            if (attack == null || (u).Ethereal || (u).Disarmed)
            {
                EndChase(u, interrupted: false);
                _host?.Reset();
                return null;
            }
            if (Target == null || !Target.Alive || Target.Invulnerable
                || !IsVisibleToAttacker(u,Target)
                || (_autoRetarget ? !CanAutoAttackTarget(u, Target)
                    : !(u).SelectWeapon(Target).Present))
            {
                if (!TryRetarget(u, "invalid"))
                {
                    EndChase(u, interrupted: false);
                    _host.Reset();
                    return null;   // 目标失效 -> 完成(取队列/回守卫)
                }
                if (!ReferenceEquals((u).Current, dispatchOwner)) return Command;
            }
            _host.EngagedTarget = Target;

            // A legal installed target survives relocation. Native 477a50 reads
            // its current position and enters 47cb10 to chase; teleport alone
            // is not a target invalidation event. Visibility and guard limits
            // still pass through their normal gates above/below.

            // The ability timer is shared with idle/attack-move/hold. A callback
            // retaining the same target never reinstalls or restarts its swing.
            if (_autoRetarget && u.AiOrNull?.PollAcquisition() is { } candidate
                && !ReferenceEquals(candidate, Target))
            {
                InstallRetarget(u, candidate, "native-acquire-review");
                if (!ReferenceEquals((u).Current, dispatchOwner)) return Command;
            }

            // Guard waiting belongs to the ability; keep this exact public Order.
            if (attack.TryArmGuardReturn(u,Command))
            {
                EndChase(u, interrupted: false);
                _host.Reset();
                return Command;
            }

            float movementRange = attack.MovementRange(Target);
            if (movementRange < 0f)
            {
                EndChase(u, interrupted: false);
                _host.Reset();
                return null;
            }

            // 477a50: a fixed attacker releases an out-of-range target when
            // starting its next attack. Finish an already committed windup/buffer
            // and cooldown first; target scoring must not keep an impossible order.
            if ((!(u).CanPursueCombatTarget || !_allowChase) && !attack.IsWinding && !attack.CoolingDown
                && !attack.IsBackswing && !(u).IsInAttackRange(Target))
            {
                EndChase(u, interrupted: false);
                _host.Reset();
                _host.ClearRetaliationAlarm();
                attack.EngagedTarget = null;
                if (!TryRetarget(u, "immobile-out-of-range")) return null;
                if (!ReferenceEquals((u).Current, dispatchOwner)) return Command;
            }

            // 超出射程时切换到单位的移动行为。
            // 目标单位必须从动态占用中忽略，否则目标所在格永远不可达；真正执行移动时
            // CollisionSystem 仍会阻止两单位重叠，而这里会在进入武器射程后立即结束追击。
            if (!(u).IsWithinAttackReach(Target,movementRange,(u).CanPursueCombatTarget) && _allowChase && !(u).Snared && (u).CanMove)
            {
                // CAbilityAttack::tick keeps a still-valid target installed while
                // CBehaviorMove/CLrPath consumes its bounded reroute lifecycle.
                // A generic LastMovedTick timeout must not replace that target:
                // the 100-tick contact window expires before CLrPath's native
                // 7/8 attempts with 20-tick suspension can reach GivenUp, so it
                // would repeatedly destroy the chase and replenish every retry.
                // Path-failure reassessment below waits for formal termination;
                // the independent player acquisition timer may select a better score.
                // 边缘距 -> 中心距: CLrPath 判到达用中心距, DistanceTo 已减掉两个 CollisionSize。
                float completionRadius = (u).CollisionSize + Target.CollisionSize + movementRange;
                // 47cb10 -> 5def20 resolves target+34's record before creating
                // the request. In-place upgrades replace this identity even
                // when the target unit and texture object remain unchanged.
                var record=attack.Chase?.RequestPathingRecord;
                if(attack.Chase!=null&&(record?.OverlayHandle??0)!=Target.PathingOverlayHandle)
                    EndChase(u,interrupted:true);
                else if(record!=null&&(!ReferenceEquals(record.Texture,Target.PathingTexture)
                    ||Vec2.Dist(record.Center,Target.Pos)>.001f))
                    EndChase(u,interrupted:true);
                if (attack.Chase == null)
                {
                    // EP37: 原生 CAbilityAttack::tick 不产生订单/移动请求, 超程只打标志位
                    // (0x800000/0x2000000/0x400000) + 派事件(0xd0148/0xd014a/0xd0012/0xd0013),
                    // 无"重建移动"事件 ⇒ 自创顶挤窗口(30 tick 直线接近)已删, Chase 终到即重建。
                    attack.IgnoredChaseTarget = new HashSet<UnitLegacy> { Target };
                    CPathingFootprint targetRecord=Target.PathingOverlayHandle!=0&&Target.PathingTexture!=null
                        ?new(Target.Pos,Target.PathingTexture,0f,
                            (int)MathF.Round(Target.Facing*180f/MathF.PI),Target.PathingOverlayHandle):null;
                    // 47cb10 -> 5def20 -> 03d3e0 creates a request and adds
                    // this attacker's mover only (03b250/115d70). Combat pursuit
                    // must not inherit the selection's point-movement speed cap.
                    attack.Chase = new MovementExecution(Target.Pos, null,
                        attack.IgnoredChaseTarget,
                        completionRadius: completionRadius,
                        contactTarget: Target,requestPathingRecord:targetRecord);
                    COrderDispatch.OnStart(attack.Chase, u);
                    attack.ChaseStarted = true;
                    _host.Reset();
                    {}
                }
                // 移动目标跨过两个寻路格就重算；160 的普通移动阈值对近战追击过于迟钝。
                attack.Chase.UpdateTarget(Target.Pos, 64f, completionRadius);
                if (COrderDispatch.Execute(attack.Chase, u, dt) == null && !(u).IsWithinAttackReach(Target,movementRange,(u).CanPursueCombatTarget))
                {
                    if (TryCloseAttackRange(u, Target, movementRange, dt)) return Command;
                    bool cantPath=attack.Chase.LastCursorState==CursorState.GivenUp;
                    EndChase(u, interrupted: false);
                    // This branch belongs to Move's d0198 callback, not the
                    // attack tick's score review. Never turn a transient wait
                    // or contact/arrival into an invented target exclusion.
                    if(cantPath&&(u).GetAbility<ET.OpenWC3.Pathing.CAbilityMove>() is ET.OpenWC3.Pathing.CAbilityMove move
                        && move.RecoverFailedAttackPath(Target))return Command;
                }
                return Command;
            }

            EndChase(u, interrupted: false);
            bool done = _host.ExecuteAttack(Target, dt);
            return done ? null : Command;
        }

        static bool IsVisibleToAttacker(UnitLegacy attacker,UnitLegacy target)
        {
            War3FogOfWar fog=attacker?.World?.FogOfWar;
            return !(target).Hidden && (fog==null
                ||fog.IsVisibleToPlayer(attacker.PlayerId,(target).Pos.X,(target).Pos.Y));
        }

        bool TryRetarget(UnitLegacy u, string reason)
        {
            if (!_autoRetarget) return false;
            UnitLegacy previous = Target;
            var excluded = new HashSet<UnitLegacy>();
            if (previous != null) excluded.Add(previous);
            UnitLegacy replacement = (u).World.PreferredAutoAttackTarget(u, excluded);
            if (replacement == null || !_allowChase && !(u).IsInAttackRange(replacement)) return false;
            return InstallRetarget(u,replacement,reason);
        }

        bool InstallRetarget(UnitLegacy u,UnitLegacy replacement,string reason)
        {
            var attack=_host;
            UnitLegacy previous=Target;
            // Keep the committed task when it still has a legal target. An invalid
            // live target must not block the native cleanup/reselection path.
            if(previous!=null&&previous.Alive&&!previous.Removed
                &&CanAutoAttackTarget(u, previous)
                &&attack!=null&&(attack.IsWinding||attack.IsBackswing))
                return false;
            EndChase(u, interrupted: true);
            _host.Reset();
            // Releasing an automatic target also releases its damage alarm. Both
            // AttackMove and captain order refreshes otherwise resurrect that target.
            _host.ClearRetaliationAlarm();
            Target = replacement;
            attack.EngagedTarget = replacement;
            
            // 换目标本身是一次新的追击决策。保留 LastMovedTick 的真实移动语义，
            // 但必须刷新同一套接触阻挡窗口，否则旧目标留下的停滞时间会让下一 tick
            // 立即以 stalled 为由切回去，形成 A -> B -> A 的抖动。
            {}
            NotifyAcquiredTarget(u,replacement);
            return true;
        }

        // 受击来源是反击候选，仍需通过当前目标比较；显式点杀不进入这条路径。
        internal bool RetargetFromDamage(UnitLegacy u, UnitLegacy source)
        {
            if (!_autoRetarget || source == null || !source.Alive
                || !CanAutoAttackTarget(u, source)) return false;
            var attack = _host;
            // 47e420 re-enters the shared ability; attack-move must not dismantle
            // that ability before this phase gate. Ranged weapons have windup too.
            if (attack != null && (attack.IsWinding || attack.IsBackswing))
                return false;
            if (!ReferenceEquals(Target, source))
            {
                // 475eb0 -> 480c70 applies the same uint64 comparator to
                // player, computer and neutral owners before installing a source.
                ulong nextScore=(u).World.CommonTargetScore(u,source,Target);
                if (nextScore==0) return false;
                if (Target!=null && Target.Alive && !Target.Removed
                    && CanAutoAttackTarget(u, Target))
                {
                    ulong oldScore=(u).World.CommonTargetScore(u,Target,Target);
                    if (nextScore<oldScore || nextScore==oldScore
                        && Vec2.Dist((u).Pos,source.Pos)>=Vec2.Dist((u).Pos,Target.Pos))
                        return false;
                }
                UnitLegacy previous = Target;
                EndChase(u, interrupted: true);
                _host?.Reset();
                Target = source;
                attack.EngagedTarget = source;
                
                {}
                attack.RetaliationTarget = source;
                NotifyAcquiredTarget(u,source);
                return true;
            }
            if (attack != null)
            {
                attack.RetaliationTarget = source;
            }
            return true;
        }

        // CLrPath consumes waypoints inside its 0.49-cell tolerance without
        // moving. For an attack pursuit whose last reachable waypoint is just
        // outside the weapon ring, that leaves the unit frozen at the edge.
        // Close only that small residual gap, and only when the straight step
        // is clear of static terrain and other unit bodies; normal pathing
        // remains responsible for every longer approach.
        bool TryCloseAttackRange(UnitLegacy u,UnitLegacy target,float movementRange,float dt)
        {
            if (u == null || target == null || !(u).CanPursueCombatTarget
                || !(u).CanMove || (u).Snared || (u).MoveSpeed <= 0f || dt <= 0f) return false;
            float gap = (u).DistanceTo(target) - movementRange;
            if (gap <= 0f || gap > MovementExecution.NativeMovementArrivalRadius)
                return false;
            Vec2 delta = (target).Pos - (u).Pos;
            float length = delta.Length;
            if (length <= 0.001f) return false;
            float step = MathF.Min(gap + 1f, (u).MoveSpeed * dt);
            if (step <= 0f) return false;
            Vec2 next = (u).Pos + delta * (step / length);
            var map = (u).World?.PathingMap;
            if (map != null && map.IsStaticBlockedAlong((u).Pos, next, (u).MovementType,
                    (u).CollisionSize)) return false;
            if ((u).World?.CollisionState()?.BlockingUnitAlong(u, (u).Pos, next, (u).CollisionSize,
                    ignore: _host?.IgnoredChaseTarget) != null) return false;
            return (u).MoveToward(next, dt, maxSpeed: (u).MoveSpeed) == MovementResult.Moved;
        }

        void EndChase(UnitLegacy u, bool interrupted)
        {
            var attack = _host;
            if (attack == null) return;
            var chase=attack.ChaseStarted ? attack.Chase : null;
            attack.ChaseStarted = false;
            attack.Chase = null;
            attack.IgnoredChaseTarget = null;
            if (chase != null) COrderDispatch.OnEnd(chase, u, interrupted);
        }

        static void NotifyAcquiredTarget(UnitLegacy unit,UnitLegacy target)
        {
            if(unit?.World==null||target==null
                ||!EventBus.HasListeners(unit.World, GameEvent.UnitAcquiredTarget,unit))return;
            // Game.dll's CBehaviorAttack target installation publishes
            // EVENT_UNIT_ACQUIRED_TARGET (60).  Captain AI consumes the same
            // transition through FUN_6f4768c0 -> FUN_6f8ad370.
            EventBus.Fire(unit.World, new EventContext
            {
                Event=GameEvent.UnitAcquiredTarget,
                Source=unit,
                TriggerUnit=unit,
                Target=target,
                // common.j / Game.dll event ABI value.
                JassEventId=60,
            });
        }
}
