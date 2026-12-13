using System;
using Kingmaker.Enums.Damage;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;

namespace TheWillofHelaesSpells
{
    internal static class SpellMetamagic
    {
        private const Metamagic Damage = Metamagic.Empower | Metamagic.Maximize | Metamagic.Bolstered;
        internal static Metamagic Allowed(Effect effect, AbilityRange range, bool resistance)
        {
            var allowed = Metamagic.Quicken | Metamagic.Heighten | Metamagic.Extend;
            if (effect != Effect.Bleed) allowed |= Metamagic.CompletelyNormal;
            if (range == AbilityRange.Touch || range == AbilityRange.Close || range == AbilityRange.Medium)
                allowed |= Metamagic.Reach;
            if (resistance) allowed |= Metamagic.Piercing;
            switch (effect)
            {
                case Effect.Bleed: case Effect.NegativeRay: case Effect.Burst:
                    allowed |= Damage | Metamagic.Persistent;
                    if (effect != Effect.Bleed) allowed |= Metamagic.Intensified;
                    if (effect == Effect.Burst) allowed |= Metamagic.Selective;
                    break;
                case Effect.Age: allowed |= Damage; break;
                case Effect.DeathSymbol: case Effect.LandOfTheDead:
                    allowed |= Metamagic.Persistent | Metamagic.Selective; break;
                case Effect.Howl: case Effect.Hex: case Effect.Hold: case Effect.Agony:
                case Effect.ControlUndead: case Effect.MassSuffocation:
                case Effect.Aura: case Effect.Suffocate: allowed |= Metamagic.Persistent; break;
            }
            return allowed;
        }

        internal static TimeSpan Duration(MechanicsContext c, TimeSpan time) =>
            c.HasMetamagic(Metamagic.Extend) ? time + time : time;

        internal static DiceFormula LevelDice(int cl, int cap, bool intensified) =>
            new DiceFormula(Math.Max(1, Math.Min(cl, cap + (intensified ? 5 : 0))), DiceType.D6);

        internal static ContextActionDealDamage DamageAction(DamageType type, DamageEnergyType energy,
            DiceFormula dice, int bonus = 0) => new ContextActionDealDamage
        {
            DamageType = new DamageTypeDescription { Type = type, Energy = energy },
            Value = new ContextDiceValue { DiceType = dice.Dice, DiceCountValue = dice.Rolls, BonusValue = bonus }
        };

        // A native pre-rolled damage value already includes its base bonus and Empower.
        // The native action adds the Bolstered bonus to a shared value on reading it.
        internal static int SharedInput(DiceFormula dice, int rolled, int bolstered, bool maximize, bool empower)
        {
            int value = (maximize ? dice.MaxValue(0) : rolled) + bolstered;
            if (empower) value += value / 2;
            return value - bolstered;
        }
    }
}
