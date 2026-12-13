using BlueprintCore.Blueprints.Configurators.Root;
using BlueprintCore.Utils;
using CruoromancerTweaks.Feats;
using CruoromancerTweaks.ModifiedContent;
using CruoromancerTweaks.ModifiedContent.BugFix;
using CruoromancerTweaks.ModifiedContent.Classes;
using CruoromancerTweaks.ModifiedContent.Feats;
using CruoromancerTweaks.ModifiedContent.Spells.Conjuration;
using CruoromancerTweaks.ModifiedContent.Spells.Necromancy;
using HarmonyLib;
using Kingmaker.Blueprints.JsonSystem;
using System;
using UnityModManagerNet;

namespace CruoromancerTweaks
{
    public static class Main
    {
        public static bool Enabled;
        private static readonly LogWrapper Logger = LogWrapper.Get("CruoromancerTweaks");

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            try
            {
                modEntry.OnToggle = OnToggle;
                TheWillofHelaesSpells.Main.Configure(modEntry);
                var harmony = new Harmony(modEntry.Info.Id);
                harmony.PatchAll();
                Logger.Info("Finished patching.");
            }
            catch (Exception e)
            {
                Logger.Error("Failed to patch", e);
            }
            return true;
        }

        public static bool OnToggle(UnityModManager.ModEntry modEntry, bool value)
        {
            Enabled = value;
            return true;
        }

        [HarmonyPatch(typeof(BlueprintsCache))]
        static class BlueprintsCaches_Patch
        {
            private static bool Initialized = false;

            [HarmonyPriority(Priority.First)]
            [HarmonyPatch(nameof(BlueprintsCache.Init)), HarmonyPostfix]
            static void Init()
            {
                try
                {
                    if (Initialized)
                    {
                        Logger.Info("Already configured blueprints.");
                        return;
                    }
                    Initialized = true;

                    Logger.Info("Configuring blueprints.");

                    //MyFeat.Configure();
                    PerfectInfusion.Configure();
                    FocusedInfusion.Configure();
                    SickeningInfusion.Configure();
                    CommandingInfusion.Configure();
                    ProfaneInfusion.Configure();
                    Cruoromancer.Configure();
                    Necromancy.Configure();
                    BloodLine.Configure();
                    DhampirRace.Configure();
                    FingerOfDeath.Configure();
                    GebianNecromancer.Configure();
                    NecromancyLevel1.Configure();
                    NecromancyLevel2.Configure();
                    ContagionAggravationBuffs.Configure();
                    NecromancyLevel4.Configure();
                    NecromancyLevel5.Configure();
                    NecromancyLevel6.Configure();
                    NecromancyLevel7.Configure();
                    NecromancyLevel8.Configure();
                    NecromancyLevel9.Configure();
                    NecromancyLevel10.Configure();
                    ConjurationLv7.Configure();
                    MagusBuff.Configure();
                    OracleRevelation.Configure();
                    DirgeBard.Configure();
                    Warpriest.Configure();
                    Alchemist.Configure();
                    BloodSeeker.Configure();
                    Cleric.Configure();
                    DeathTouched.Configure();
                    LichMythic.Configure();
                    TheWillofHelaesSpells.Main.Initialize.AfterInit();
                }
                catch (Exception e)
                {
                    Logger.Error("Failed to configure blueprints.", e);
                }
            }
        }

        [HarmonyPatch(typeof(StartGameLoader))]
        static class StartGameLoader_Patch
        {
            private static bool Initialized = false;

            [HarmonyPatch(nameof(StartGameLoader.LoadPackTOC)), HarmonyPostfix]
            static void LoadPackTOC()
            {
                try
                {
                    if (Initialized)
                    {
                        Logger.Info("Already configured delayed blueprints.");
                        return;
                    }
                    Initialized = true;

                    RootConfigurator.ConfigureDelayedBlueprints();
                }
                catch (Exception e)
                {
                    Logger.Error("Failed to configure delayed blueprints.", e);
                }
            }
        }
    }
}
