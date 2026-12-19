using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Actions.Builder;
using BlueprintCore.Utils.Types;
using Kingmaker.UnitLogic.Mechanics.Actions;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Buffs;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.Utility;

namespace TheWillofHelaesSpells
{
    internal static class StatusBlueprints
    {
        internal static BuffConfigurator Status(string id, string key, string art, StackingType stacking = StackingType.Replace)
        {
            var config = BuffConfigurator.New("Helaes.Status." + id, id)
                .SetDisplayName(Catalog.Key(key + ".Name")).SetDescription(Catalog.Key(key + ".Text"))
                .SetIcon(Catalog.Icon(key, art)).SetStacking(stacking).SetFrequency(DurationRate.Rounds);
            switch (id)
            {
                case Id.Bleeding: case Id.Panic: case Id.Quarry: case Id.HexOpen: case Id.Held: case Id.Agony:
                case Id.Age1: case Id.Age2: case Id.Age3: case Id.AgeClock: case Id.DoomShaken: case Id.Rot: case Id.Suffocating:
                    config.OnConfigure(b => SetFlag(b,"Harmful"));
                    break;
            }
            return config;
        }
        private static BuffConfigurator Condition(BuffConfigurator buff, params UnitCondition[] list)
        {
            foreach (var c in list) buff.AddComponent(new AddCondition { Condition = c });
            return buff;
        }
        internal static void Build()
        {
            Status(Id.Bleeding, "Bleed", Native.BloodJetAbility, StackingType.Prolong)
                .AddSpellDescriptorComponent(SpellDescriptor.Bleed)
                .AddFactContextActions(newRound: Catalog.Action(Effect.BleedTick))
                .AddHealTrigger(action: ActionsBuilder.New().Add(new ContextActionRemoveSelf()), onHealDamage: true)
                .Configure();
            Condition(Status(Id.Panic, "NegativeRay", Native.FrigidTouch), UnitCondition.Frightened).Configure();
            Status(Id.Quarry, "HuntersHowl", Native.SoundBurst, StackingType.Stack).AddComponent<QuarryMark>().Configure();
            Status(Id.HexOpen, "HexVulnerability", Native.WitchHexEvilEyeACAbility, StackingType.Stack)
                .SetFxOnStart(Catalog.Get<BlueprintBuff>(Native.WitchHexEvilEyeACBuff).FxOnStart).Configure();
            Status(Id.HexAttempt, "HexVulnerability", Native.WitchHexEvilEyeACAbility, StackingType.Stack)
                .OnConfigure(b => Hide(b)).Configure();
            Status(Id.Raging, "UndeadRage", Native.Rage)
                .SetFxOnStart(Catalog.Get<BlueprintBuff>(Native.StandartRageBuff).FxOnStart)
                .AddStatBonus(ModifierDescriptor.Profane, stat: StatType.Strength, value: 2)
                .AddStatBonus(ModifierDescriptor.Profane, stat: StatType.Charisma, value: 2)
                .AddStatBonus(ModifierDescriptor.Profane, stat: StatType.SaveWill, value: 1)
                .AddStatBonus(ModifierDescriptor.Penalty, stat: StatType.AC, value: -2).Configure();
            Condition(Status(Id.Held, "HoldUndead", Native.HoldPerson)
                .SetFxOnStart(Catalog.Get<BlueprintBuff>(Native.HoldPersonBuff).FxOnStart),
                UnitCondition.Paralyzed).Configure();
            Status(Id.Agony, "HowlingAgony", Native.SoundBurst)
                .AddStatBonus(ModifierDescriptor.Penalty, stat: StatType.AC, value: -2)
                .AddStatBonus(ModifierDescriptor.Penalty, stat: StatType.AdditionalAttackBonus, value: -2)
                .AddStatBonus(ModifierDescriptor.Penalty, stat: StatType.SaveReflex, value: -2)
                .AddComponent<AgonyRules>().Configure();
            foreach (var (id, penalty, name) in new[] {
                (Id.Age1, -1, "MiddleAge"), (Id.Age2, -3, "OldAge"), (Id.Age3, -6, "Venerable") })
            {
                var stage = Status(id, "SandsOfTime", Native.ChronomancyAbility)
                    .SetDisplayName(Catalog.Key("SandsOfTime." + name));
                foreach (var stat in new[] { StatType.Strength, StatType.Dexterity, StatType.Constitution })
                    stage.AddStatBonus(ModifierDescriptor.Penalty, stat: stat, value: penalty);
                stage.Configure();
            }
            Status(Id.AgeClock, "SandsOfTime", Native.ChronomancyAbility).AddComponent<AgeClock>().OnConfigure(b => Hide(b)).Configure();
            Status(Id.SurgeStrength, "NegativeEruption", Native.LichChannelNegativeHarm)
                .AddContextRankConfig(ContextRankConfigs.CasterLevel().WithDivStepProgression(4))
                .AddContextStatBonus(StatType.Strength, ContextValues.Rank(), ModifierDescriptor.Profane, multiplier: 1).Configure();

            var area = AbilityAreaEffectConfigurator.New("Helaes.DoomField", Id.DoomField)
                .SetShape(AreaEffectShape.Cylinder).SetSize(new Feet(20)).SetAffectEnemies(true)
                .SetFx(Catalog.Get<BlueprintAbilityAreaEffect>(Native.Gibrileth_StenchAreaEffect).Fx)
                .AddAbilityAreaEffectRunAction(unitEnter: Catalog.Action(Effect.EnterAura), unitExit: Catalog.Action(Effect.LeaveAura)).Configure();
            Status(Id.DoomEmitter, "DoomAura", Native.CauseFear).AddAreaEffect(area.AssetGuid.ToString()).Configure();
            Condition(Status(Id.DoomShaken, "DoomAura", Native.CauseFear, StackingType.Stack), UnitCondition.Shaken)
                .AddSpellDescriptorComponent(SpellDescriptor.Fear | SpellDescriptor.MindAffecting).Configure();

            Condition(Status(Id.ShadowBody, "ShadowProjection", Native.SummonShadowsAbility),
                UnitCondition.Unconscious, UnitCondition.Prone, UnitCondition.CantAct).AddComponent<ProjectionBody>().Configure();
            Status(Id.ShadowLink, "ShadowProjection", Native.SummonShadowsAbility).Configure();
            Status(Id.PlagueWeapon, "PlagueStrike", Native.MagicFangGreater)
                .SetFxOnStart(Catalog.Get<BlueprintBuff>(Native.BoneFistsBuff).FxOnStart).AddComponent<PlagueAttacks>().Configure();
            Status(Id.AcidImpact, "PlagueStrike", Native.MagicFangGreater)
                .SetFxOnStart(Catalog.Get<BlueprintBuff>(Native.AcidMawBuff).FxOnStart).OnConfigure(Hide).Configure();
            Status(Id.Rot, "PlagueStrike", Native.MagicFangGreater).AddSpellDescriptorComponent(SpellDescriptor.Disease)
                .SetDisplayName(Catalog.Key("PlagueStrike.Rot"))
                .AddComponent<RotDisease>().Configure();
            Condition(Status(Id.Suffocating, "Suffocation", Native.WrackingRay)
                .SetDescription(Catalog.Key("Suffocating.Status")), UnitCondition.Prone,
                UnitCondition.Unconscious, UnitCondition.CantAct).AddComponent<SuffocationClock>().Configure();
        }
        private static void Hide(BlueprintBuff buff) => SetFlag(buff,"HiddenInUi");
        internal static void SetFlag(BlueprintBuff buff,string name)
        {
            var flags = HarmonyLib.AccessTools.Field(typeof(BlueprintBuff), "m_Flags");
            var bits = System.Convert.ToInt32(flags.GetValue(buff)) | System.Convert.ToInt32(System.Enum.Parse(flags.FieldType, name));
            flags.SetValue(buff, System.Enum.ToObject(flags.FieldType, bits));
        }
    }
}
