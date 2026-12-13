using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Components.TargetCheckers;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Conditions;
using Kingmaker.Utility;
using static TheWillofHelaesSpells.GameRules;

namespace TheWillofHelaesSpells
{
    internal static class HexRules
    {
        private sealed class Attempt { internal int Earlier; }
        private static readonly ConditionalWeakTable<MechanicsContext, Attempt> attempts = new ConditionalWeakTable<MechanicsContext, Attempt>();
        internal static int Begin(MechanicsContext c, UnitEntityData target)
        {
            return attempts.GetValue(c.SourceAbilityContext ?? c, ctx =>
            {
                var previous = target.Buffs.Enumerable.Count(b => b.Blueprint == BuffType(Id.HexAttempt) && b.Context.MaybeCaster == ctx.MaybeCaster);
                var marker = Apply(target, Id.HexAttempt, ctx, TimeSpan.FromHours(24));
                if (marker != null) marker.IsNotDispelable = true;
                return new Attempt { Earlier = previous };
            }).Earlier;
        }
        [HarmonyPatch(typeof(RuleSpellResistanceCheck), nameof(RuleSpellResistanceCheck.OnTrigger))]
        private static class Penetration
        {
            [HarmonyPrefix]
            private static void Before(RuleSpellResistanceCheck __instance)
            {
                if (__instance.Ability?.AssetGuid.ToString() != Id.HexVulnerability) return;
                int previous = Begin(__instance.Context, __instance.Target);
                if (previous > 0) __instance.AddSpellPenetration(-4 * previous, ModifierDescriptor.UntypedStackable);
            }
        }
        [HarmonyPatch(typeof(AbilityTargetHasFact), nameof(AbilityTargetHasFact.IsTargetRestrictionPassed))]
        private static class AllowHarmfulHex
        {
            [HarmonyPostfix]
            private static void After(AbilityTargetHasFact __instance, UnitEntityData caster, TargetWrapper target, ref bool __result)
            {
                if (!Main.Ready || __result || !__instance.Inverted || target?.Unit == null || caster == null || __instance.OwnerBlueprint == null ||
                    !HexCooldowns.Gates.TryGetValue(__instance.OwnerBlueprint.AssetGuid.ToString(), out var gate)) return;
                if (!__instance.CheckedFacts.Any(f => f.AssetGuid.ToString() == gate)) return;
                if (__instance.CheckedFacts.Any(f => f.AssetGuid.ToString() != gate && target.Unit.Descriptor.HasFact(f))) return;
                if (ByCaster(target.Unit, Id.HexOpen, caster) != null) __result = true;
            }
        }
    }

    [TypeId("4678eb173b254d53957ffbbad762868f")]
    public sealed class QuarryMark : UnitBuffComponentDelegate, ITargetRulebookHandler<RuleCalculateAttackBonus>,
        IGlobalRulebookHandler<RuleCalculateWeaponStats>
    {
        internal const ModifierDescriptor BonusType = ModifierDescriptor.UntypedStackable;

        // Entries include actual ranks, multiclass grants and active archetype features.
        internal static int FavoredBonus(IEnumerable<UnitPartFavoredEnemy.FavoredEntry> entries,
            Func<BlueprintUnitFact, bool> hasFact, out int matching)
        {
            int highest = 0;
            matching = 0;
            if (entries != null)
                foreach (var entry in entries)
                {
                    highest = Math.Max(highest, entry.Bonus);
                    if (entry.CheckedFeatures.Any(hasFact)) matching = Math.Max(matching, entry.Bonus);
                }
            return matching > 0 ? matching : highest;
        }

        private int Bonus(UnitEntityData ranger) => FavoredBonus(ranger.Get<UnitPartFavoredEnemy>()?.Entries,
            f => Owner.Descriptor.HasFact(f), out _);

        public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
        {
            if (evt.Weapon == null || evt.Initiator != Context.MaybeCaster) return;
            int bonus = Bonus(evt.Initiator);
            if (bonus > 0) evt.AddModifier(bonus, Fact, BonusType);
        }
        public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
        {
            if (evt.AttackWithWeapon?.Target != Owner || evt.Initiator != Context.MaybeCaster) return;
            int bonus = Bonus(evt.Initiator);
            if (bonus > 0) evt.AddDamageModifier(bonus, Fact, BonusType);
        }
        public void OnEventDidTrigger(RuleCalculateAttackBonus evt) { }
        public void OnEventDidTrigger(RuleCalculateWeaponStats evt) { }
    }

    [HarmonyPatch(typeof(AbilityTargetIsFavoredEnemy), nameof(AbilityTargetIsFavoredEnemy.IsTargetRestrictionPassed))]
    internal static class QuarryTargets
    {
        [HarmonyPostfix]
        private static void After(UnitEntityData caster, TargetWrapper target, ref bool __result)
        {
            if (Main.Ready && !__result && target?.Unit != null) __result = ByCaster(target.Unit, Id.Quarry, caster) != null;
        }
    }
    [HarmonyPatch(typeof(ContextConditionFavoredEnemy), "CheckCondition")]
    internal static class QuarryCondition
    {
        [HarmonyPostfix]
        private static void After(ref bool __result)
        {
            var data = ContextData<MechanicsContext.Data>.Current;
            if (Main.Ready && !__result && data?.CurrentTarget?.Unit != null)
                __result = ByCaster(data.CurrentTarget.Unit, Id.Quarry, data.Context.MaybeCaster) != null;
        }
    }

    internal static class UndeadHoldImmunity
    {
        // An independent ward (for example Freedom of Movement) still protects the creature.
        // Creature-type condition counters do not identify the source and can be greater than one.
        private static readonly BlueprintGuid Held = BlueprintGuid.Parse(Id.Held);
        internal static bool CanParalyze(IEnumerable<Buff> buffs) => !buffs.Any(buff =>
            buff.IsTurnedOn && !buff.IsSuppressed && buff.Blueprint.GetComponents<AddConditionImmunity>()
                .Any(ward => ward.Condition == UnitCondition.Paralyzed));

        internal static bool HasEffectiveHold(List<Buff> buffs) =>
            buffs.Any(buff => buff.IsTurnedOn && !buff.IsSuppressed && !buff.Deactivating && buff.Blueprint.AssetGuid == Held) &&
            CanParalyze(buffs);

        [HarmonyPatch(typeof(UnitState), nameof(UnitState.HasCondition))]
        private static class HeldParalysis
        {
            [HarmonyPostfix]
            private static void After(UnitState __instance, UnitCondition condition, sbyte[] ___m_Conditions, ref bool __result)
            {
                if (__result || condition != UnitCondition.Paralyzed || ___m_Conditions[(int)condition] <= 0 || !Main.Ready) return;
                var unit = __instance.Owner?.Unit;
                if (unit?.Buffs.Enumerable is List<Buff> buffs) __result = HasEffectiveHold(buffs);
            }
        }
    }
}
