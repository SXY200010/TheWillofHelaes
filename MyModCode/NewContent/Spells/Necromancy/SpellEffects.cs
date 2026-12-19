using HarmonyLib;
using Kingmaker.UnitLogic.Abilities.Components.AreaEffects;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.ContextData;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using static TheWillofHelaesSpells.GameRules;

namespace TheWillofHelaesSpells
{
    public enum Effect
    {
        None, Bleed, NegativeRay, Howl, Grow, Shrink, Hex, Repose, Rage, Hold,
        Agony, Age, Burst, Aura, EnterAura, LeaveAura, Projection, Plague, Suffocate, Legacy, BleedTick, BurstLiving,
        ControlUndead, ReleaseControl, DeathSymbol, TriggerSymbol, SymbolExposure, MassSuffocation, LandOfTheDead, DiseasePulse
    }
    public enum TargetRule { Undead, SummonedUndead, Breathes, FreeBody, ControlledByCaster }

    internal static class GameRules
    {
        internal static BlueprintBuff BuffType(string id) => Catalog.Get<BlueprintBuff>(id);
        internal static bool Has(UnitEntityData u, string id) => u.Descriptor.HasFact(Catalog.Get<BlueprintUnitFact>(id));
        internal static bool Undead(UnitEntityData u) => Has(u, Native.UndeadType);
        internal static bool Construct(UnitEntityData u) => Has(u, Native.ConstructType);
        internal static bool Breathes(UnitEntityData u) => !u.State.IsDead && !Undead(u) && !Construct(u)
            && !Has(u, "198fd8924dabcb5478d0f78bd453c586") && !IsMapObject(u);
        internal static bool IsMapObject(UnitEntityData u) => u.Blueprint == ResourcesLibrary.GetRoot().InvisibleKittenUnit;
        internal static Buff SummonTimer(UnitEntityData u) => u.Get<UnitPartSummonedMonster>() == null ? null :
            u.Buffs.Enumerable.FirstOrDefault(b => b.Blueprint == BuffType(Native.SummonedUnitBuff) && !b.IsPermanent);
        internal static Buff ByCaster(UnitEntityData u, string id, UnitEntityData caster)
        {
            var type = BuffType(id);
            return u.Buffs.Enumerable.FirstOrDefault(b => b.Blueprint == type && b.Context.MaybeCaster == caster);
        }
        internal static Buff Apply(UnitEntityData u, string id, MechanicsContext ctx, TimeSpan? time)
        {
            var b = u.Buffs.AddBuff(BuffType(id), ctx, time);
            if (b != null) b.IsFromSpell = true;
            return b;
        }
        internal static TimeSpan Rounds(int n) => TimeSpan.FromSeconds(6 * n);
        internal static RuleSavingThrow SavingRoll(MechanicsContext c, UnitEntityData u, SavingThrowType type, int? dc = null, int bonus = 0)
        {
            RuleSavingThrow Attempt(bool second)
            {
                var roll = new RuleSavingThrow(u, type, dc ?? c.Params.DC) { Reason = c, PersistentSpell = second };
                if (bonus != 0) roll.AddModifier(bonus, ByCaster(u, Id.HexAttempt, c.MaybeCaster), ModifierDescriptor.UntypedStackable);
                return c.TriggerRule(roll);
            }
            var first = Attempt(false);
            return first.IsPassed && c.HasMetamagic(Metamagic.Persistent) ? Attempt(true) : first;
        }

        internal static bool Save(MechanicsContext c, UnitEntityData u, SavingThrowType type, int? dc = null, int bonus = 0)
            => SavingRoll(c, u, type, dc, bonus).IsPassed;
        internal static void StatDamage(MechanicsContext c, UnitEntityData u, StatType stat, int amount)
        {
            if (amount > 0) c.TriggerRule(new RuleDealStatDamage(c.MaybeCaster, u, stat, DiceFormula.Zero, amount)
            {
                Reason = c,
                Empower = c.HasMetamagic(Metamagic.Empower),
                Maximize = c.HasMetamagic(Metamagic.Maximize)
            });
        }
        internal static void SetHp(UnitEntityData u, int hp)
        {
            u.Damage = Math.Max(0, u.MaxHP - hp);
            Kingmaker.Controllers.Units.UnitLifeController.ForceTickOnUnit(u);
        }
    }

    [TypeId("e281df0eac55458680b78a5c554bddf0")]
    public sealed class TargetRestriction : BlueprintComponent, IAbilityTargetRestriction
    {
        public TargetRule Rule;
        public bool IsTargetRestrictionPassed(UnitEntityData caster, TargetWrapper target)
        {
            var u = target?.Unit;
            if (u == null) return false;
            switch (Rule)
            {
                case TargetRule.Undead: return Undead(u);
                case TargetRule.SummonedUndead: return Undead(u) && SummonTimer(u) != null;
                case TargetRule.Breathes: return Breathes(u);
                case TargetRule.ControlledByCaster: return ByCaster(u, Id.Controlled, caster) != null;
                case TargetRule.FreeBody: return !Has(u, Id.ShadowBody);
                default: return false;
            }
        }
        public string GetAbilityTargetRestrictionUIText(UnitEntityData caster, TargetWrapper target) =>
            Kingmaker.Localization.LocalizationManager.CurrentPack.GetText(Catalog.Key(
                Rule == TargetRule.Undead ? "UndeadOnly" : Rule == TargetRule.SummonedUndead ? "SummonOnly" :
                Rule == TargetRule.ControlledByCaster ? "OwnControlOnly" : Rule == TargetRule.Breathes ? "BreathingOnly" : "AlreadyProjected"), false);
    }

    [TypeId("8d06626023ec4492a411b6f3552a43c4")]
    public sealed class SpellAction : ContextAction
    {
        public Effect Effect;
        private sealed class BurstRoll
        {
            internal readonly DiceFormula Formula;
            internal readonly int Value;

            internal BurstRoll(DiceFormula formula, int value) { Formula = formula; Value = value; }

            internal RuleHealDamage Healing(UnitEntityData caster, UnitEntityData target)
            {
                var heal = new RuleHealDamage(caster, target, Formula, 0);
                sharedHeals.Add(heal, this);
                return heal;
            }
        }
        private static readonly ConditionalWeakTable<MechanicsContext, BurstRoll> burstRolls = new ConditionalWeakTable<MechanicsContext, BurstRoll>();
        // RuleHealDamage has no PreRolledValue property. Bind the existing area roll to this
        // exact heal event so its native formula, bonuses and healing log remain intact.
        private static readonly ConditionalWeakTable<RuleHealDamage, BurstRoll> sharedHeals = new ConditionalWeakTable<RuleHealDamage, BurstRoll>();
        [HarmonyPatch(typeof(RuleHealDamage), "Roll")]
        private static class SharedHealingRoll
        {
            [HarmonyPrefix]
            internal static bool Before(RuleHealDamage __instance, int unitsCount, ref int __result)
            {
                if (!sharedHeals.TryGetValue(__instance, out var burst) || unitsCount != 1 ||
                    __instance.CalculationType != DamageCalculationType.Normal ||
                    !__instance.HealFormula.ModifiedValue.Equals(burst.Formula)) return true;
                __result = burst.Value;
                return false;
            }
        }

        private static readonly ContextActionSavingThrow BurstSave = new ContextActionSavingThrow
        {
            Type = SavingThrowType.Will,
            Actions = new ActionList { Actions = new GameAction[] { new SpellAction { Effect = Effect.BurstLiving } } }
        };

        private static BurstRoll BurstFor(MechanicsContext c) => burstRolls.GetValue(c.SourceAbilityContext ?? c, cast =>
        {
            var dice = SpellMetamagic.LevelDice(cast.Params.CasterLevel, 10, cast.HasMetamagic(Metamagic.Intensified));
            return new BurstRoll(dice, cast.TriggerRule(new RuleRollDice(cast.MaybeCaster, dice)).Result);
        });

        public override string GetCaption() => "Helaes: " + Effect;
        public override void RunAction()
        {
            var c = Context;
            var caster = c.MaybeCaster;
            var u = Target?.Unit;
            if (caster == null) return;
            if (Effect == Effect.DeathSymbol || Effect == Effect.LandOfTheDead)
            {
                HighSpells.Place(Effect, c, Target);
                return;
            }
            if (u == null) return;
            if ((Effect == Effect.Bleed || Effect == Effect.NegativeRay || Effect == Effect.Legacy) &&
                ContextData<ContextAttackData>.Current?.AttackRoll?.IsHit == false) return;
            var cl = Math.Max(1, c.Params.CasterLevel);
            TimeSpan Duration(TimeSpan value) => SpellMetamagic.Duration(c, value);
            TimeSpan RandomRounds(DiceType die, int bonus = 0)
            {
                var dice = new ContextDiceValue { DiceType = die, DiceCountValue = 1, BonusValue = bonus };
                return Duration(Rounds(dice.Calculate(c)));
            }
            var rounds = Duration(Rounds(cl));
            switch (Effect)
            {
                case Effect.Bleed:
                    SpellMetamagic.DamageAction(DamageType.Direct, default, DiceFormula.Zero, 1).RunAction();
                    if (!u.State.IsDead && !Save(c, u, SavingThrowType.Fortitude))
                        Apply(u, Id.Bleeding, c, RandomRounds(DiceType.D3));
                    break;
                case Effect.BleedTick:
                    SpellMetamagic.DamageAction(DamageType.Direct, default, new DiceFormula(1, DiceType.D6)).RunAction();
                    break;
                case Effect.NegativeRay:
                    TargetEffects.OnTarget(Effect, c, u);
                    if (Undead(u))
                    {
                        if (!Save(c, u, SavingThrowType.Will)) Apply(u, Id.Panic, c, RandomRounds(DiceType.D4, cl));
                    }
                    else if (!Construct(u) && !IsMapObject(u))
                    {
                        int n = Math.Min(cl, 5);
                        var rayDice = SpellMetamagic.LevelDice(cl, 5, c.HasMetamagic(Metamagic.Intensified));
                        SpellMetamagic.DamageAction(DamageType.Energy, DamageEnergyType.NegativeEnergy, rayDice).RunAction();
                        if (!u.State.IsDead && !Save(c, u, SavingThrowType.Fortitude)) StatDamage(c, u, StatType.Strength, n);
                    }
                    break;
                case Effect.Howl:
                    if (!Save(c, u, SavingThrowType.Will))
                    {
                        var mark = ByCaster(u, Id.Quarry, caster);
                        QuarryMark.FavoredBonus(caster.Get<UnitPartFavoredEnemy>()?.Entries, f => u.Descriptor.HasFact(f), out int matching);
                        bool alreadyFavored = mark != null || matching > 0 || ByCaster(u, Native.InstantEnemyBuff, caster) != null;
                        if (mark == null) Apply(u, Id.Quarry, c, rounds);
                        else if (mark.TimeLeft < rounds) mark.SetDuration(rounds);
                        if (alreadyFavored) Apply(u, Native.Shaken, c, rounds);
                    }
                    break;
                case Effect.Grow:
                case Effect.Shrink:
                    if (Undead(u))
                    {
                        string opposite = Effect == Effect.Grow ? Native.ReducePersonBuff : Native.EnlargePersonBuff;
                        u.Buffs.GetBuff(BuffType(opposite))?.Remove();
                        Apply(u, Effect == Effect.Grow ? Native.EnlargePersonBuff : Native.ReducePersonBuff, c, Duration(TimeSpan.FromMinutes(cl)));
                    }
                    break;
                case Effect.Hex:
                    int prior = HexRules.Begin(c, u);
                    if (!Save(c, u, SavingThrowType.Will, bonus: 4 * prior))
                    {
                        ByCaster(u, Id.HexOpen, caster)?.Remove();
                        Apply(u, Id.HexOpen, c, rounds);
                    }
                    break;
                case Effect.Repose:
                    if (Undead(u)) SummonTimer(u)?.IncreaseDuration(Duration(TimeSpan.FromMinutes(cl)));
                    break;
                case Effect.Rage:
                    if (Undead(u) && Apply(u, Id.Raging, c, rounds) != null) TargetEffects.OnTarget(Effect, c, u);
                    break;
                case Effect.Hold:
                    if (Undead(u) && UndeadHoldImmunity.CanParalyze(u.Buffs.Enumerable) && !Save(c, u, SavingThrowType.Will)) Apply(u, Id.Held, c, rounds);
                    break;
                case Effect.Agony:
                    TargetEffects.OnTarget(Effect, c, u);
                    if (!Save(c, u, SavingThrowType.Fortitude)) Apply(u, Id.Agony, c, rounds);
                    break;
                case Effect.Age:
                    if (Undead(u) || Construct(u) || IsMapObject(u))
                        SpellMetamagic.DamageAction(DamageType.Direct, default, new DiceFormula(3, DiceType.D6), Math.Min(15, cl)).RunAction();
                    else
                    {
                        var clock = Apply(u, Id.AgeClock, c, Duration(TimeSpan.FromMinutes(10 * cl)));
                        clock?.CallComponents<AgeClock>(age => age.StartAging());
                    }
                    break;
                case Effect.Burst:
                    if (c.HasMetamagic(Metamagic.Selective) && (u == caster || u.IsAlly(caster))) break;
                    if (Undead(u))
                    {
                        var heal = BurstFor(c).Healing(caster, u);
                        heal.Reason = c;
                        if (c.HasMetamagic(Metamagic.Maximize)) heal.CalculationType.Set(DamageCalculationType.Maximized, Metamagic.Maximize);
                        if (c.HasMetamagic(Metamagic.Empower)) heal.Empower.Set(true, Metamagic.Empower);
                        c.SourceAbilityContext?.BolsteredMetamagicTargets.Add(u);
                        c.TriggerRule(heal);
                        if (cl >= 4) Apply(u, Id.SurgeStrength, c, rounds);
                    }
                    else BurstSave.RunAction();
                    break;
                case Effect.BurstLiving:
                    var burst = BurstFor(c);
                    var action = SpellMetamagic.DamageAction(DamageType.Energy, DamageEnergyType.NegativeEnergy, burst.Formula);
                    action.ReadPreRolledFromSharedValue = true;
                    action.PreRolledSharedValue = AbilitySharedValue.Damage;
                    action.IsAoE = true;
                    action.HalfIfSaved = true;
                    action.IgnoreCritical = true;
                    action.DisableSneakDamage = true;
                    int previous = c[AbilitySharedValue.Damage];
                    try
                    {
                        c[AbilitySharedValue.Damage] = SpellMetamagic.SharedInput(burst.Formula, burst.Value,
                            MetamagicHelper.GetBolsteredDamageBonus(c, burst.Formula),
                            c.HasMetamagic(Metamagic.Maximize), c.HasMetamagic(Metamagic.Empower));
                        action.RunAction();
                    }
                    finally { c[AbilitySharedValue.Damage] = previous; }
                    if (!c.SavingThrow.IsPassed) StatDamage(c, u, StatType.Strength, cl / 4);
                    break;
                case Effect.Aura: Apply(caster, Id.DoomEmitter, c, Duration(TimeSpan.FromMinutes(10 * cl))); break;
                case Effect.EnterAura:
                    if (u != caster && !u.IsAlly(caster) && !Save(c, u, SavingThrowType.Will))
                    {
                        var shaken = Apply(u, Id.DoomShaken, c, null);
                        if (shaken != null) shaken.SourceAreaEffectId = ContextData<AreaEffectContextData>.Current?.Entity?.UniqueId;
                    }
                    break;
                case Effect.LeaveAura:
                    ByCaster(u, Id.DoomShaken, caster)?.Remove();
                    break;
                case Effect.Projection: Projection.Start(c); break;
                case Effect.Plague: Apply(u, Id.PlagueWeapon, c, Duration(TimeSpan.FromHours(cl))); break;
                case Effect.ControlUndead:
                    if (Undead(u) && !u.State.IsDead && !Save(c, u, SavingThrowType.Will))
                        Apply(u, Id.Controlled, c, Duration(TimeSpan.FromHours(cl)));
                    break;
                case Effect.ReleaseControl: ByCaster(u, Id.Controlled, caster)?.Remove(); break;
                case Effect.TriggerSymbol:
                    if (caster.IsEnemy(u) && !IsMapObject(u)) HighSpells.TriggerSymbol(c);
                    break;
                case Effect.SymbolExposure: HighSpells.SymbolExposure(c, u); break;
                case Effect.DiseasePulse: HighSpells.DiseasePulse(c, u); break;
                case Effect.MassSuffocation:
                    if (!caster.IsEnemy(u)) break;
                    goto case Effect.Suffocate;
                case Effect.Suffocate:
                    if (!Breathes(u)) break;
                    if (Save(c, u, SavingThrowType.Fortitude)) Apply(u, Native.Staggered, c, Duration(Rounds(1)));
                    else Apply(u, Id.Suffocating, c, Effect == Effect.MassSuffocation ? rounds : Duration(Rounds(3)));
                    break;
                case Effect.Legacy:
                    if (Undead(u)) SpellMetamagic.DamageAction(DamageType.Energy, DamageEnergyType.PositiveEnergy, new DiceFormula(1, DiceType.D6)).RunAction();
                    break;
            }
        }
    }
}
