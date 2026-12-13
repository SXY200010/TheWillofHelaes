using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Utils;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Controllers;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.AreaEffects;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.Utility;
using Newtonsoft.Json;
using ListId = BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities.SpellList;
using static TheWillofHelaesSpells.GameRules;

namespace TheWillofHelaesSpells
{
    internal static class HighSpells
    {
        internal static readonly string[] Diseases = {
            Native.ContagionBlindingSicknessBuff, Native.ContagionBubonicPlagueBuff, Native.ContagionCackleFeverBuff,
            Native.ContagionMindFireBuff, Native.ContagionShakesBuff
        };

        private static BlueprintAbilityAreaEffect Area(string id) => Catalog.Get<BlueprintAbilityAreaEffect>(id);

        internal static void Configure()
        {
            var control = Catalog.Spell(Id.ControlUndead, "ControlUndead", Native.CommandUndead, AbilityRange.Close, Effect.ControlUndead, descriptors: new[] { SpellDescriptor.UndeadControl });
            Catalog.Fx(control, Native.CommandUndead);
            control.AllowTargeting(enemies: true, friends: true, self: false).AddComponent(new TargetRestriction { Rule = TargetRule.Undead })
                .SetLocalizedDuration(Duration.HourPerLevel).SetLocalizedSavingThrow(SavingThrow.WillNegates)
                .AddToSpellLists(7, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();
            AbilityConfigurator.New("Helaes.ReleaseControl", Id.ReleaseControl)
                .SetDisplayName(Catalog.Key("ReleaseControl.Name")).SetDescription(Catalog.Key("ReleaseControl.Text"))
                .SetIcon(Catalog.Icon("ControlUndead", Native.CommandUndead)).SetType(AbilityType.Special)
                .SetRange(AbilityRange.Unlimited).SetActionType(UnitCommand.CommandType.Free).SetSpellResistance(false)
                .AllowTargeting(friends: true, enemies: true).AddComponent(new TargetRestriction { Rule = TargetRule.ControlledByCaster })
                .AddAbilityEffectRunAction(Catalog.Action(Effect.ReleaseControl)).Configure();
            StatusBlueprints.Status(Id.ControlGrant, "ControlUndead", Native.CommandUndead)
                .AddFacts(new List<Blueprint<BlueprintUnitFactReference>> { Id.ReleaseControl })
                .OnConfigure(b => {
                    StatusBlueprints.SetFlag(b, "StayOnDeath");
                    StatusBlueprints.SetFlag(b, "HiddenInUi");
                }).Configure();
            var faction = new ChangeFaction();
            var mode = AccessTools.Field(typeof(ChangeFaction), "m_Type");
            mode.SetValue(faction, Enum.Parse(mode.FieldType, "ToCaster"));
            AccessTools.Field(typeof(ChangeFaction), "m_AllowDirectControl").SetValue(faction, true);
            StatusBlueprints.Status(Id.Controlled, "ControlUndead", Native.CommandUndead)
                .AddSpellDescriptorComponent(SpellDescriptor.UndeadControl).AddComponent(faction)
                .AddComponent<ControlLifetime>().Configure();

            Field(Id.DormantSymbol, Native.SymbolOfWeaknessAbilityAreaEffect, 3)
                .AddAbilityAreaEffectRunAction(unitEnter: Catalog.Action(Effect.TriggerSymbol)).Configure();
            Field(Id.LitSymbol, Native.NabasuDeathStealingGazeAreaEffect, 60)
                .SetSpellResistance(true).AddSpellDescriptorComponent(SpellDescriptor.Death)
                .AddAbilityAreaEffectRunAction(unitEnter: Catalog.Action(Effect.SymbolExposure),
                    round: Catalog.Action(Effect.SymbolExposure)).Configure();
            GroundSpell(Id.DeathSymbol, "DeathSymbol", Native.SymbolOfWeakness, AbilityRange.Long,
                    Effect.DeathSymbol, true, SpellDescriptor.Death)
                .SetLocalizedDuration(Duration.TenMinutesPerLevel).SetLocalizedSavingThrow(SavingThrow.FortNegates)
                .AddToSpellLists(8, ListId.Cleric, ListId.Wizard, ListId.Witch).Configure();

            Catalog.Spell(Id.MassSuffocation, "MassSuffocation", Native.WrackingRay, AbilityRange.Medium, Effect.MassSuffocation,
                    point: true).AddAbilityTargetsAround(radius: new Feet(30), targetType: TargetType.Enemy)
                .SetLocalizedDuration(Duration.RoundPerLevel).SetLocalizedSavingThrow(SavingThrow.FortPartial)
                .AddToSpellLists(9, ListId.Wizard, ListId.Witch).Configure();

            Field(Id.LandField, Native.DomainOfTheHungryFleshArea, 60)
                .SetTickRoundAfterSpawn(true).AddAbilityAreaEffectRunAction(round: Catalog.Action(Effect.DiseasePulse)).Configure();
            var land = GroundSpell(Id.LandOfTheDead, "LandOfTheDead", Native.DomainOfTheHungryFlesh, AbilityRange.Medium,
                Effect.LandOfTheDead, false, SpellDescriptor.Curse, SpellDescriptor.Disease);
            Catalog.Fx(land, Native.NegativeEruption, true);
            land.SetLocalizedDuration(Duration.RoundPerLevel).SetLocalizedSavingThrow(SavingThrow.FortPartial)
                .AddToSpellList(10, Native.LichMythicSpelllist).Configure();
        }

        private static AbilityAreaEffectConfigurator Field(string id, string fxSource, int feet) =>
            AbilityAreaEffectConfigurator.New("Helaes.Field." + id, id).SetShape(AreaEffectShape.Cylinder)
                .SetSize(new Feet(feet)).SetAffectEnemies(true)
                .SetAggroEnemies(true).SetSpellResistance(false).SetFx(Area(fxSource).Fx);

        private static AbilityConfigurator GroundSpell(string id, string key, string art, AbilityRange range,
            Effect effect, bool resistance, params SpellDescriptor[] descriptors) =>
            Catalog.Spell(id, key, art, range, effect, point: true, descriptors: descriptors)
                .AllowTargeting(point: true, enemies: false, friends: false, self: false)
                .SetSpellResistance(resistance).SetAvailableMetamagic(SpellMetamagic.Allowed(effect, range, resistance))
                .AddAbilityAoERadius(radius: new Feet(60), targetType: TargetType.Any);

        private static TimeSpan SymbolTime(MechanicsContext c) =>
            SpellMetamagic.Duration(c, TimeSpan.FromMinutes(10 * Math.Max(1, c.Params.CasterLevel)));

        internal static void Place(Effect effect, MechanicsContext c, TargetWrapper target)
        {
            if (target == null) return;
            // Always use the selected ground position even if the player clicked on a unit.
            var center = new TargetWrapper(target.Point);
            if (effect == Effect.DeathSymbol)
            {
                // Stepping on the rune can trigger it even when the creature is immune to death.
                var dormant = Area(Id.DormantSymbol);
                var triggerContext = c.CloneFor(dormant);
                triggerContext.RemoveSpellDescriptor(SpellDescriptor.Death);
                AreaEffectsController.Spawn(triggerContext, dormant, center, SymbolTime(c));
            }
            else
            {
                var field = AreaEffectsController.Spawn(c, Area(Id.LandField), center,
                    SpellMetamagic.Duration(c, Rounds(Math.Max(1, c.Params.CasterLevel))));
                field?.Ensure<LandResurrection>();
            }
        }

        internal static void TriggerSymbol(MechanicsContext c)
        {
            var rune = ContextData<AreaEffectContextData>.Current?.Entity;
            if (rune == null || rune.IsEnded) return;
            var center = new TargetWrapper(rune.Position);
            rune.ForceEnd();
            AreaEffectsController.Spawn(c.SourceAbilityContext ?? c, Area(Id.LitSymbol), center, SymbolTime(c));
        }

        internal static void SymbolExposure(MechanicsContext c, UnitEntityData u)
        {
            var field = ContextData<AreaEffectContextData>.Current?.Entity;
            if (field == null || u.State.IsDead || IsMapObject(u)) return;
            if (!field.Ensure<SymbolSaves>().FirstExposure(u.UniqueId, u.HPLeft)) return;
            if (!Save(c, u, SavingThrowType.Fortitude)) new ContextActionKill().RunAction();
        }

        internal static bool Mortal(UnitEntityData u) => !Undead(u) && !Construct(u) && !IsMapObject(u);

        internal static void DiseasePulse(MechanicsContext c, UnitEntityData u)
        {
            // Turn-based combat can tick a newly spawned area before Spawn returns.
            ContextData<AreaEffectContextData>.Current?.Entity?.Ensure<LandResurrection>();
            if (u.State.IsDead || !Mortal(u) || Save(c, u, SavingThrowType.Fortitude)) return;
            foreach (var disease in Diseases)
                if (!Has(u, disease)) Apply(u, disease, c, null);
        }

        private static readonly Action<Spellbook, int, BlueprintSpellList, BlueprintAbility> AddSpecial =
            AccessTools.MethodDelegate<Action<Spellbook, int, BlueprintSpellList, BlueprintAbility>>(
                AccessTools.Method(typeof(Spellbook), "AddSpecial"));

        internal static void RestoreKnown(Spellbook book)
        {
            // Prepared divine books learn their whole list. A spontaneous caster must select ordinary spells.
            if (book.Blueprint.AllSpellsKnown)
                foreach (var id in new[] { Id.ControlUndead, Id.DeathSymbol, Id.MassSuffocation })
                {
                    var spell = Catalog.Get<BlueprintAbility>(id);
                    int level = NecromancerIntegration.SpellLevels[id];
                    if (book.Blueprint.SpellList?.GetSpells(level).Contains(spell) == true && book.MaxSpellLevel >= level &&
                        !book.IsKnownOnLevel(spell, level)) book.AddKnown(level, spell, false);
                }

            var list = Catalog.Get<BlueprintSpellList>(Native.LichMythicSpelllist);
            if (!book.SpecialLists.Contains(list) && book.Blueprint.MythicSpellList != list) return;
            RestoreMythicSpell(book, book.MaxSpellLevel, list, Catalog.Get<BlueprintAbility>(Id.LandOfTheDead));
        }

        internal static void RestoreMythicSpell(Spellbook book, int maxLevel, BlueprintSpellList list, BlueprintAbility spell)
        {
            if (maxLevel >= 10 && !book.IsKnownOnLevel(spell, 10)) AddSpecial(book, 10, list, spell);
        }

        internal static void VerifyRegistration()
        {
            var land = Catalog.Get<BlueprintAbility>(Id.LandOfTheDead);
            var list = land.GetComponents<SpellListComponent>().Single();
            if (list.SpellLevel != 10 || list.SpellList.AssetGuid.ToString() != Native.LichMythicSpelllist ||
                land.SpellResistance || Area(Id.LandField).SpellResistance || !land.SpellDescriptor.HasAnyFlag(SpellDescriptor.Disease) ||
                !land.SpellDescriptor.HasAnyFlag(SpellDescriptor.Curse))
                throw new InvalidOperationException("Invalid Land of the Dead spell configuration.");
            foreach (var id in new[] { Id.ControlUndead, Id.DeathSymbol, Id.MassSuffocation })
            {
                int expected = NecromancerIntegration.SpellLevels[id];
                var entries = Catalog.Get<BlueprintAbility>(id).GetComponents<SpellListComponent>();
                if (entries.Any(e => e.SpellLevel != expected))
                    throw new InvalidOperationException("Incorrect spell level on " + id);
            }
            foreach (var disease in Diseases)
                if (!BuffType(disease).SpellDescriptor.HasAnyFlag(SpellDescriptor.Disease))
                    throw new InvalidOperationException("Missing native disease descriptor: " + disease);
        }
    }

    [TypeId("91856f93daef409e907b3c1feadfe9fe")]
    public sealed class SymbolSaves : EntityPart
    {
        [JsonProperty] private HashSet<string> tested = new HashSet<string>();
        internal bool FirstExposure(string unit, int hitPoints) => hitPoints <= 150 && tested.Add(unit);
    }

    [TypeId("36253a41876647d3a2f3abf7f5a52569")]
    public sealed class LandResurrection : EntityPart, IUnitHandler
    {
        public void HandleUnitSpawned(UnitEntityData unit) { }
        public void HandleUnitDestroyed(UnitEntityData unit) { }
        public void HandleUnitDeath(UnitEntityData unit)
        {
            var field = (AreaEffectEntityData)Owner;
            var c = field.Context;
            if (!field.IsInGame || !unit.IsInGame || field.IsEnded || field.View == null || unit.View == null ||
                !field.View.Contains(unit) || c.MaybeCaster == null || !HighSpells.Mortal(unit)) return;
            if (c.HasMetamagic(Metamagic.Selective) && unit.IsAlly(c.MaybeCaster)) return;
            // A native mark owns its own death trigger. Multiple fields share the same native resurrection timer.
            if (Has(unit, Native.NPC_Immortality_RepurposeBuff) || Has(unit, Native.RepurposeBuff) ||
                Has(unit, Native.RepurposeBuffTimer) || Has(unit, Native.RepurposeBuffUndead)) return;
            // These are the native post-death facts. A separate context keeps disease immunity
            // from rejecting the corpse timer or the lich's own command ability.
            if (unit.Buffs.AddBuff(BuffType(Native.RepurposeBuffTimer), c.MaybeCaster, Rounds(1), c.Params) != null)
                c.MaybeCaster.Buffs.AddBuff(BuffType(Native.RepurposeCasterBuff), c.MaybeCaster, null, c.Params);
        }
    }

    [TypeId("3c65104ec38e4835823f6b2bcb7d4b5d")]
    public sealed class ControlLinks : UnitPart
    {
        [JsonProperty] private HashSet<string> active = new HashSet<string>();
        internal void Gained(string buffId) => active.Add(buffId);
        internal bool LostLast(string buffId) => active.Remove(buffId) && active.Count == 0;
    }

    [TypeId("2f6343a1a34340beacccc722a540a1fe")]
    public sealed class ControlLifetime : UnitBuffComponentDelegate
    {
        public override void OnActivate()
        {
            var caster = Context.MaybeCaster;
            if (caster == null) return;
            caster.Ensure<ControlLinks>().Gained(Buff.UniqueId);
            if (Has(caster, Id.ControlGrant)) return;
            var grant = caster.Buffs.AddBuff(BuffType(Id.ControlGrant), caster, null);
            if (grant != null) grant.IsNotDispelable = true;
        }

        public override void OnDeactivate()
        {
            var caster = Context.MaybeCaster;
            if (caster?.Get<ControlLinks>()?.LostLast(Buff.UniqueId) != true) return;
            caster.Buffs.GetBuff(BuffType(Id.ControlGrant))?.Remove();
            caster.Remove<ControlLinks>();
        }
    }
}
