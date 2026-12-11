﻿using System;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    bool? TryIssueControlOrder(ref JassOrderRequest request)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        var target = request.Target;
        var point = request.Point;
        var militiaDirection = request.Direction;
        if (militiaDirection is 852552 or 852553)
        {
            var beetles = unit.GetAbility<RuntimeCarrionBeetlesAbility>();
            if (target != null || point.HasValue || beetles == null || beetles.Level < 1
                || beetles.IsDisabled) return false;
            beetles.AutoCastActive = militiaDirection == 852552;
            return true;
        }
        if (militiaDirection == 852554)
            return target == null && !point.HasValue
                && IssueOrder(unit, 852551, "carrionscarabs", null, null);
        if (militiaDirection is 852150 or 852151)
        {
            var faerie = unit.GetAbility<RuntimeFaerieFireAbility>();
            if (target != null || point.HasValue || faerie == null || faerie.Level < 1
                || faerie.IsDisabled) return false;
            faerie.AutoCastActive = militiaDirection == 852150;
            return true;
        }
        if (militiaDirection is 852458 or 852459)
        {
            var armor = unit.GetAbility<RuntimeFrostArmorAbility>();
            if (target != null || point.HasValue || armor?.SupportsAutoCast != true
                || armor.Level < 1 || armor.IsDisabled) return false;
            armor.AutoCastActive = militiaDirection == 852458;
            return true;
        }
        if (militiaDirection is 852562 or 852563)
        {
            var frenzy = unit.Abilities.OfType<RuntimeFrenzyAbility>()
                .FirstOrDefault(a => a.SupportsAutoCast);
            if (target != null || point.HasValue || frenzy == null || frenzy.Level < 1
                || frenzy.IsDisabled) return false;
            frenzy.AutoCastActive = militiaDirection == 852562;
            return true;
        }
        if (militiaDirection is 852255 or 852256)
        {
            var poison = unit.GetAbility<RuntimePoisonArrowsAbility>();
            if (target != null || point.HasValue || poison == null || poison.Level < 1
                || poison.IsDisabled) return false;
            poison.AutoCastActive = militiaDirection == 852255;
            return true;
        }
        if (militiaDirection is 852064 or 852065)
        {
            var heal = unit.GetAbility<RuntimeHealAbility>();
            if (target != null || point.HasValue || heal == null || heal.Level < 1
                || heal.IsDisabled) return false;
            heal.AutoCastActive = militiaDirection == 852064;
            return true;
        }
        if (militiaDirection is 852017 or 852659)
            return target == null && !point.HasValue && IssuePlayerResumeHarvest(unit);
        if (militiaDirection is 852020 or 852660)
            return !point.HasValue && IssuePlayerReturnResources(unit, target);
        if (target == null && !point.HasValue
            && (orderId is 852102 or 852103
                || request.NameIs("bloodluston") || request.NameIs("bloodlustoff")))
        {
            var bloodlust = unit.GetAbility<RuntimeBloodlustAbility>();
            if (bloodlust == null || bloodlust.IsDisabled) return false;
            bloodlust.AutoCastActive = orderId == 852102 || request.NameIs("bloodluston");
            return true;
        }
        if (militiaDirection is 852071 or 852072 or 852073 or 852651)
        {
            if (point.HasValue) return false;
            var militia = unit.GetAbility<RuntimeMilitiaAbility>();
            return militia?.Issue(militiaDirection is 852071 or 852072, target) == true;
        }
        if (militiaDirection is 852082 or 852083)
        {
            if (target != null || point.HasValue) return false;
            return unit.GetAbility<RuntimeCallToArmsAbility>()?.Request(militiaDirection == 852082) == true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852540 or 852541
                || request.NameIs("flamingattack") || request.NameIs("unflamingattack")))
        {
            var orb = unit.GetAbility<RuntimeOrbOfAnnihilationAbility>();
            if (orb == null || orb.IsDisabled) return false;
            orb.AutoCastActive = orderId == 852540 || request.NameIs("flamingattack");
            return true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852212 or 852213
                || request.NameIs("webon") || request.NameIs("weboff")))
        {
            RuntimeEnsnareAbility web = null;
            var webItems = unit.Abilities.Items;
            for (int i = 0; i < webItems.Count; i++)
                if (webItems[i] is RuntimeEnsnareAbility a
                    && (a.ObjectData?.GetString("code", a.Rawcode) ?? a.Rawcode)
                        .Equals("Aweb", StringComparison.OrdinalIgnoreCase))
                {
                    web = a;
                    break;
                }
            if (web == null || web.IsDisabled) return false;
            web.AutoCastActive = orderId == 852212 || request.NameIs("webon");
            return true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852191 or 852192
                || request.NameIs("curseon") || request.NameIs("curseoff")))
        {
            var curse = unit.GetAbility<RuntimeCurseAbility>();
            if (curse == null || curse.IsDisabled) return false;
            curse.AutoCastActive = orderId == 852191 || request.NameIs("curseon");
            return true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852198 or 852199
                || request.NameIs("raisedeadon") || request.NameIs("raisedeadoff")))
        {
            RuntimeRaiseDeadAbility raise = null;
            var raiseItems = unit.Abilities.Items;
            for (int i = 0; i < raiseItems.Count; i++)
                if (raiseItems[i] is RuntimeRaiseDeadAbility a && a.SupportsAutoCast)
                {
                    raise = a;
                    break;
                }
            if (raise == null || raise.IsDisabled) return false;
            raise.AutoCastActive = orderId == 852198 || request.NameIs("raisedeadon");
            return true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852051 or 852052
                || request.NameIs("loadcorpseon") || request.NameIs("loadcorpseoff")))
        {
            var loader = unit.GetAbility<RuntimeMeatLoadAbility>();
            if (loader == null || loader.IsDisabled) return false;
            loader.AutoCastActive = orderId == 852051 || request.NameIs("loadcorpseon");
            return true;
        }
        if (target == null && !point.HasValue
            && (orderId is 852515 or 852516
                || request.NameIs("phaseshifton") || request.NameIs("phaseshiftoff")))
        {
            var phase = unit.GetAbility<RuntimePhaseShiftAbility>();
            if (phase == null || phase.IsRuntimeLocked) return false;
            phase.AutoCastActive = orderId == 852515 || request.NameIs("phaseshifton");
            return true;
        }
        if (unit.GetAbility<ConstructionProgress>() != null)
            return target == null && !point.HasValue
                && (orderId == 851976 || request.NameIs("cancel"))
                && CancelPlayerConstruction(unit);
        return null;
    }
}