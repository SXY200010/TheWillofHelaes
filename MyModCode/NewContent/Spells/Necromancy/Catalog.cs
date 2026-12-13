using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlueprintCore.Actions.Builder;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Buffs;
using BlueprintCore.Utils;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.Utility;
using Kingmaker.Visual.Animation.Kingmaker.Actions;
using UnityEngine;
using ListId = BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities.SpellList;

namespace TheWillofHelaesSpells
{
    internal static class Catalog
    {
        internal static T Get<T>(string id) where T : SimpleBlueprint => BlueprintTool.Get<T>(id);
        internal static string Key(string local) => "Helaes." + local;
        private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

        internal static Sprite Icon(string spell, string fallback)
        {
            if (icons.TryGetValue(spell, out var cached)) return cached;
            var path = Path.Combine(Main.Entry.Path, "Icons", spell + ".png");
            if (!File.Exists(path)) return Get<BlueprintAbility>(fallback).Icon;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidDataException(path);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            sprite.name = "Helaes." + spell;
            return icons[spell] = sprite;
        }

        internal static ActionsBuilder Action(Effect effect) =>
            ActionsBuilder.New().Add(new SpellAction { Effect = effect, name = "Helaes." + effect });

        internal static AbilityConfigurator Spell(string id, string key, string fallback, AbilityRange range,
            Effect effect, bool helpful = false, bool point = false, params SpellDescriptor[] descriptors)
        {
            var spell = AbilityConfigurator.NewSpell("Helaes." + key, id, SpellSchool.Necromancy, false, descriptors)
                .SetDisplayName(Key(key + ".Name")).SetDescription(Key(key + ".Text"))
                .SetIcon(Icon(key, fallback)).SetRange(range).SetActionType(UnitCommand.CommandType.Standard)
                .SetAnimation(UnitAnimationActionCastSpell.CastAnimationStyle.Directional)
                .AllowTargeting(point: point, enemies: !helpful, friends: helpful, self: helpful)
                .SetEffectOnAlly(helpful ? AbilityEffectOnUnit.Helpful : AbilityEffectOnUnit.None)
                .SetEffectOnEnemy(helpful ? AbilityEffectOnUnit.None : AbilityEffectOnUnit.Harmful)
                .SetSpellResistance(!helpful).SetAvailableMetamagic(SpellMetamagic.Allowed(effect, range, !helpful));
            if (effect != Effect.None) spell.AddAbilityEffectRunAction(Action(effect));
            return spell;
        }

        internal static void Fx(AbilityConfigurator spell, string source, bool atPoint = false)
        {
            foreach (var fx in Get<BlueprintAbility>(source).GetComponents<AbilitySpawnFx>())
                spell.AddAbilitySpawnFx(anchor: atPoint ? AbilitySpawnFxAnchor.ClickedTarget : fx.Anchor,
                    delay: fx.Delay, destroyOnCast: fx.DestroyOnCast, orientationAnchor: fx.OrientationAnchor,
                    orientationMode: fx.OrientationMode, positionAnchor: fx.PositionAnchor,
                    prefabLink: fx.PrefabLink, time: fx.Time, weaponTarget: fx.WeaponTarget);
        }

        private static void Ray(AbilityConfigurator spell, string source)
        {
            var original = Get<BlueprintAbility>(source).GetComponent<AbilityDeliverProjectile>();
            spell.AddAbilityDeliverProjectile(needAttackRoll: true, type: AbilityProjectileType.Simple,
                projectiles: original.Projectiles.Select(p => (Blueprint<BlueprintProjectileReference>)p.AssetGuid.ToString()).ToList(),
                weapon: original.Weapon.AssetGuid.ToString(), lineWidth: new Feet(5));
        }

        private static AbilityConfigurator Require(AbilityConfigurator spell, TargetRule rule) =>
            spell.AddComponent(new TargetRestriction { Rule = rule });

        internal static void VerifyRegistration()
        {
            var spells = new[] { Id.Bleed, Id.NegativeRay, Id.HuntersHowl, Id.CorpseShape, Id.HexVulnerability,
                Id.GentleRepose, Id.UndeadRage, Id.HoldUndead, Id.HowlingAgony, Id.SandsOfTime,
                Id.NegativeEruption, Id.DoomAura, Id.ShadowProjection, Id.PlagueStrike, Id.Suffocation,
                Id.ControlUndead, Id.DeathSymbol, Id.MassSuffocation, Id.LandOfTheDead };
            foreach (var id in spells)
            {
                var spell = Get<BlueprintAbility>(id);
                var lists = spell.GetComponents<SpellListComponent>().ToArray();
                if (spell.School != SpellSchool.Necromancy || spell.Icon == null || lists.Length == 0)
                    throw new InvalidOperationException("Incomplete spell blueprint " + spell.name);
                var action = spell.GetComponent<AbilityEffectRunAction>()?.Actions.Actions.OfType<SpellAction>().FirstOrDefault();
                if (id != Id.CorpseShape && action == null)
                    throw new InvalidOperationException("Missing cast action for " + spell.name);
                if (spell.AvailableMetamagic != SpellMetamagic.Allowed(action?.Effect ?? Effect.None, spell.Range, spell.SpellResistance))
                    throw new InvalidOperationException("Unexpected metamagic on " + spell.name);
                foreach (var entry in lists)
                {
                    var level = entry.SpellList.SpellsByLevel.Single(s => s.SpellLevel == entry.SpellLevel);
                    if (level.Spells.Contains(spell) && !level.SpellsFiltered.Contains(spell)) level.SpellsFiltered.Add(spell);
                    if (!level.Spells.Contains(spell))
                        throw new InvalidOperationException("Missing " + spell.name + " in " + entry.SpellList.name);
                }
            }
            HighSpells.VerifyRegistration();
            var hold = Get<BlueprintAbility>(Id.HoldUndead);
            if (hold.SpellDescriptor.HasAnyFlag(SpellDescriptor.MindAffecting | SpellDescriptor.Compulsion | SpellDescriptor.Paralysis) ||
                hold.GetComponent<TargetRestriction>()?.Rule != TargetRule.Undead ||
                !Get<BlueprintBuff>(Id.Held).GetComponents<AddCondition>().Any(c => c.Condition == UnitCondition.Paralyzed))
                throw new InvalidOperationException("Invalid Hold Undead immunity or paralysis setup.");
            if (Get<BlueprintAbility>(Id.NegativeRay).GetComponent<AbilityDeliverProjectile>().Projectiles.First() !=
                Get<BlueprintAbility>(Native.Enervation).GetComponent<AbilityDeliverProjectile>().Projectiles.First())
                throw new InvalidOperationException("Missing negative-energy ray projectile.");
            var parent = Get<BlueprintAbility>(Id.CorpseShape);
            foreach (var id in new[] { Id.Grow, Id.Shrink })
            {
                var variant = Get<BlueprintAbility>(id);
                if (variant.AvailableMetamagic != parent.AvailableMetamagic || variant.Parent != parent || !parent.GetComponent<AbilityVariants>().Variants.Contains(variant))
                    throw new InvalidOperationException("Invalid corpse-shaping variant " + id);
            }
        }

        internal static void Configure()
        {
            TargetEffects.Configure();
            StatusBlueprints.Build();
            var bleed = Spell(Id.Bleed, "Bleed", Native.BloodJetAbility, AbilityRange.Medium, Effect.Bleed);
            Ray(bleed, Native.BloodJetAbility); Fx(bleed, Native.BloodJetAbility);
            bleed.AddComponent<CantripComponent>().SetLocalizedDuration(Key("Bleed.Duration")).SetLocalizedSavingThrow(SavingThrow.FortPartial)
                .AddToSpellLists(0, ListId.Wizard, ListId.Magus, ListId.Inquisitor).Configure();
            Cantrips.Install();

            var negative = Spell(Id.NegativeRay, "NegativeRay", Native.FrigidTouch, AbilityRange.Medium, Effect.NegativeRay);
            Ray(negative, Native.Enervation);
            negative.SetLocalizedSavingThrow(Key("NegativeRay.Save")).AddToSpellLists(1, ListId.Wizard, ListId.Magus, ListId.Witch).Configure();

            var howl = Spell(Id.HuntersHowl, "HuntersHowl", Native.SoundBurst, AbilityRange.Long, Effect.Howl,
                false, false, SpellDescriptor.Fear, SpellDescriptor.MindAffecting, SpellDescriptor.Emotion);
            Fx(howl, Native.SoundBurst);
            howl.SetLocalizedDuration(Duration.RoundPerLevel).SetLocalizedSavingThrow(SavingThrow.WillNegates)
                .AddToSpellLists(1, ListId.Ranger).Configure();

            var parent = Spell(Id.CorpseShape, "CorpseShape", Native.EnlargePerson, AbilityRange.Touch, Effect.None, true);
            foreach (bool grow in new[] { true, false })
            {
                string id = grow ? Id.Grow : Id.Shrink, label = grow ? "Grow" : "Shrink";
                var sub = AbilityConfigurator.NewSpell("Helaes.Corpse" + label, id, SpellSchool.Necromancy, false)
                    .SetDisplayName(Key(label)).SetDescription(Key("CorpseShape.Text")).SetIcon(Icon("CorpseShape", Native.EnlargePerson))
                    .SetAvailableMetamagic(SpellMetamagic.Allowed(grow ? Effect.Grow : Effect.Shrink, AbilityRange.Touch, false))
                    .SetParent(Id.CorpseShape).SetRange(AbilityRange.Touch).SetActionType(UnitCommand.CommandType.Standard)
                    .AllowTargeting(enemies: true, friends: true, self: true).SetSpellResistance(false)
                    .SetLocalizedDuration(Duration.MinutePerLevel).AddAbilityEffectRunAction(Action(grow ? Effect.Grow : Effect.Shrink));
                Fx(sub, grow ? Native.EnlargePerson : Native.ReducePerson);
                Require(sub, TargetRule.Undead).Configure();
            }
            Require(parent, TargetRule.Undead).AllowTargeting(enemies: true, friends: true, self: true)
                .AddAbilityVariants(new List<Blueprint<BlueprintAbilityReference>> { Id.Grow, Id.Shrink })
                .AddToSpellLists(1, ListId.Druid, ListId.Shaman, ListId.Wizard, ListId.Witch).Configure();

            var hex = Spell(Id.HexVulnerability, "HexVulnerability", Native.WitchHexEvilEyeACAbility, AbilityRange.Close, Effect.Hex);
            Fx(hex, Native.WitchHexEvilEyeACAbility);
            hex.SetLocalizedDuration(Duration.RoundPerLevel).SetLocalizedSavingThrow(SavingThrow.WillNegates)
                .AddToSpellLists(1, ListId.Shaman, ListId.Witch).Configure();

            var repose = Spell(Id.GentleRepose, "GentleRepose", Native.Vanish, AbilityRange.Touch, Effect.Repose, true);
            Fx(repose, Native.InflictLightWounds);
            Require(repose, TargetRule.SummonedUndead).AddToSpellLists(2, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();

            var rage = Spell(Id.UndeadRage, "UndeadRage", Native.Rage, AbilityRange.Medium, Effect.Rage, true);
            rage.AddAbilityTargetsAround(radius: new Feet(30), targetType: TargetType.Ally)
                .SetLocalizedDuration(Duration.RoundPerLevel).AddToSpellLists(2, ListId.Wizard)
                .AddToSpellLists(3, ListId.Witch).Configure();
            ClericSpells.Install();

            var hold = Spell(Id.HoldUndead, "HoldUndead", Native.HoldPerson, AbilityRange.Medium, Effect.Hold);
            Fx(hold, Native.HoldPerson);
            // Hold Person supplies the art. Its mind-affecting descriptors would reject undead before the Will save.
            Require(hold, TargetRule.Undead).SetLocalizedDuration(Duration.RoundPerLevel)
                .SetLocalizedSavingThrow(SavingThrow.WillNegates).AddToSpellLists(3, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();

            var agony = Spell(Id.HowlingAgony, "HowlingAgony", Native.WrackingRay, AbilityRange.Close, Effect.Agony,
                false, false, SpellDescriptor.Compulsion);
            agony.SetLocalizedSavingThrow(SavingThrow.FortNegates).SetLocalizedDuration(Duration.RoundPerLevel)
                .AddToSpellLists(2, ListId.Inquisitor).AddToSpellLists(3, ListId.Wizard, ListId.Witch).Configure();

            var sands = Spell(Id.SandsOfTime, "SandsOfTime", Native.ChronomancyAbility, AbilityRange.Medium, Effect.Age);
            Fx(sands, Native.Slow);
            sands.SetTargetMapObjects().SetLocalizedDuration(Duration.TenMinutesPerLevel)
                .AddToSpellLists(3, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();

            var burst = Spell(Id.NegativeEruption, "NegativeEruption", Native.LichChannelNegativeHarm, AbilityRange.Long, Effect.Burst, false, true);
            Fx(burst, Native.LichChannelNegativeHarm, true);
            burst.AllowTargeting(point: true, friends: true, enemies: true, self: true)
                .AddAbilityTargetsAround(radius: new Feet(30), targetType: TargetType.Any)
                .SetLocalizedSavingThrow(SavingThrow.WillPartial).AddToSpellLists(3, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();

            Spell(Id.DoomAura, "DoomAura", Native.CauseFear, AbilityRange.Personal, Effect.Aura, true)
                .SetLocalizedDuration(Duration.TenMinutesPerLevel).SetLocalizedSavingThrow(SavingThrow.WillNegates)
                .AddToSpellLists(4, ListId.Cleric).Configure();
            var shadow = Spell(Id.ShadowProjection, "ShadowProjection", Native.SummonShadowsAbility, AbilityRange.Personal, Effect.Projection, true);
            Require(shadow, TargetRule.FreeBody).SetLocalizedDuration(Duration.RoundPerLevel).AddToSpellLists(4, ListId.Wizard).Configure();

            var plague = Spell(Id.PlagueStrike, "PlagueStrike", Native.MagicFangGreater, AbilityRange.Touch, Effect.Plague, true);
            Fx(plague, Native.BoneFists);
            plague.SetLocalizedDuration(Duration.HourPerLevel).AddToSpellLists(4, ListId.Cleric, ListId.Druid)
                .AddToSpellLists(5, ListId.Wizard, ListId.Witch).Configure();

            var suffocate = Spell(Id.Suffocation, "Suffocation", Native.WrackingRay, AbilityRange.Close, Effect.Suffocate);
            Require(suffocate, TargetRule.Breathes).SetLocalizedDuration(Key("Suffocation.Duration")).SetLocalizedSavingThrow(SavingThrow.FortPartial)
                .AddToSpellLists(5, ListId.Wizard, ListId.Witch).Configure();

            HighSpells.Configure();

            // Resolve references in legacy saves without adding the retired cantrip to new spell lists.
            var legacy = AbilityConfigurator.NewSpell("Helaes.LegacyStrikeUndead", Id.Legacy, SpellSchool.Necromancy, false)
                .SetDisplayName(Key("Legacy")).SetDescription(Key("OldText")).SetIcon(Get<BlueprintAbility>(Native.RayOfFrost).Icon)
                .SetRange(AbilityRange.Close).AllowTargeting(enemies: true).SetSpellResistance(true)
                .AddComponent<CantripComponent>().AddAbilityEffectRunAction(Action(Effect.Legacy));
            Ray(legacy, Native.RayOfFrost); legacy.Configure();
        }
    }
}
