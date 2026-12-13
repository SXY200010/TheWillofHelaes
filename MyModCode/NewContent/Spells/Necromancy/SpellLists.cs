using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintCore.Blueprints.CustomConfigurators.Classes;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Utils;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.FactLogic;

namespace TheWillofHelaesSpells
{
    /// <summary>Call after blueprints are initialized. The external mod owns its class, book and list.</summary>
    public static class NecromancerIntegration
    {
        public static IReadOnlyDictionary<string, int> SpellLevels { get; } =
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(new Dictionary<string, int>
            {
                [Id.Bleed] = 0,
                [Id.NegativeRay] = 1,
                [Id.CorpseShape] = 1,
                [Id.GentleRepose] = 2,
                [Id.UndeadRage] = 2,
                [Id.HoldUndead] = 3,
                [Id.HowlingAgony] = 3,
                [Id.SandsOfTime] = 3,
                [Id.NegativeEruption] = 3,
                [Id.DoomAura] = 4,
                [Id.ShadowProjection] = 3,
                [Id.PlagueStrike] = 5,
                [Id.Suffocation] = 5,
                [Id.ControlUndead] = 7,
                [Id.DeathSymbol] = 8,
                [Id.MassSuffocation] = 9
            });

        private static readonly HashSet<BlueprintSpellList> pending = new HashSet<BlueprintSpellList>();
        internal static void ApplyQueuedLists()
        {
            foreach (var list in pending) Populate(list);
            pending.Clear();
        }

        public static void AddToSpellList(BlueprintSpellList list)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            if (!Main.Ready) { pending.Add(list); return; }
            Populate(list);
        }

        private static void Populate(BlueprintSpellList list)
        {
            var existing = (list.SpellsByLevel ?? Array.Empty<SpellLevelList>()).Where(l => l != null)
                .ToDictionary(l => l.SpellLevel);
            int highest = Math.Max(SpellLevels.Values.Max(), existing.Keys.DefaultIfEmpty(0).Max());
            list.SpellsByLevel = Enumerable.Range(0, highest + 1)
                .Select(i => existing.TryGetValue(i, out var level) ? level : new SpellLevelList(i)).ToArray();
            foreach (var entry in SpellLevels)
            {
                var spell = Catalog.Get<BlueprintAbility>(entry.Key);
                var level = list.SpellsByLevel.First(levelList => levelList.SpellLevel == entry.Value);
                if (level.Spells.Contains(spell)) continue;
                AbilityConfigurator.For(entry.Key).AddToSpellList(entry.Value, list.AssetGuid.ToString()).Configure();
                if (!level.Spells.Contains(spell)) throw new InvalidOperationException("Unregistered spell list " + list.name);
                if (!level.SpellsFiltered.Contains(spell)) level.SpellsFiltered.Add(spell);
            }
            AccessTools.Field(typeof(BlueprintSpellList), "m_MaxLevel").SetValue(list, 0);
        }
    }

    internal static class Cantrips
    {
        private static readonly string[] grants = { Native.WizardCantripsFeature, Native.SorcererCantripsFeature,
            Native.SageSorcererCantripsFeature,Native.EmpyrealSorcererCantripsFeature,Native.ArcanistCantripsFeature,
            Native.MagusCantripsFeature,Native.EldritchScionCantripsFeature,Native.InquisitorOrisonsFeature };

        // Vanilla features can contain several LearnSpells components for distinct books. Follow the sample cantrip.
        internal static void Install()
        {
            foreach (var id in grants)
            {
                var feature = Catalog.Get<BlueprintFeature>(id);
                foreach (var grant in feature.GetComponents<AddFacts>())
                    Extend<BlueprintUnitFactReference>(grant, "m_Facts", id == Native.InquisitorOrisonsFeature ? "DisruptUndead" : "RayOfFrost");
                foreach (var learn in feature.GetComponents<LearnSpells>())
                    Extend<BlueprintAbilityReference>(learn, "m_Spells", id == Native.InquisitorOrisonsFeature ? "DisruptUndead" : "RayOfFrost");
                foreach (var bind in feature.GetComponents<BindAbilitiesToClass>())
                    Extend<BlueprintAbilityReference>(bind, "m_Abilites", id == Native.InquisitorOrisonsFeature ? "DisruptUndead" : "RayOfFrost");
            }
        }

        private static void Extend<T>(object component, string fieldName, string sample) where T : BlueprintReferenceBase, new()
        {
            var field = AccessTools.Field(component.GetType(), fieldName);
            var values = (T[])field.GetValue(component);
            if (values == null || !values.Any(r => r?.GetBlueprint()?.name == sample)) return;
            var extra = BlueprintTool.GetRef<T>(Id.Bleed);
            if (!values.Any(r => r?.GetBlueprint() == extra.GetBlueprint()))
                field.SetValue(component, values.Concat(new[] { extra }).ToArray());
        }
    }

    internal static class ClericSpells
    {
        private const string ClericClass = "67819271767a9dd4fbfd4ae700befea0";
        private const string Orisons = "e62f392949c24eb4b8fb2bc9db4345e3";
        internal static void Install()
        {
            // Oracle shares the cleric's list. Grant this particular spell to the cleric's own book.
            FeatureConfigurator.For(Orisons).AddKnownSpell(characterClass: ClericClass, spell: Id.UndeadRage, spellLevel: 2).Configure();
        }

        [HarmonyPatch(typeof(Spellbook), nameof(Spellbook.PostLoad))]
        private static class RestoreKnown
        {
            [HarmonyPostfix]
            private static void After(Spellbook __instance)
            {
                if (!Main.Ready) return;
                HighSpells.RestoreKnown(__instance);
                var book = __instance.Blueprint;
                var cantrip = Catalog.Get<BlueprintAbility>(Id.Bleed);
                if (book.SpellList?.GetSpells(0).Contains(cantrip) == true &&
                    !__instance.GetKnownSpells(0).Any(a => a.Blueprint == cantrip))
                    __instance.AddKnown(0, cantrip, false);
                if (__instance.Blueprint.CharacterClass?.AssetGuid.ToString() != ClericClass || __instance.MaxSpellLevel < 2) return;
                var spell = Catalog.Get<BlueprintAbility>(Id.UndeadRage);
                if (!__instance.GetKnownSpells(2).Any(a => a.Blueprint == spell)) __instance.AddKnown(2, spell);
            }
        }
    }
}
