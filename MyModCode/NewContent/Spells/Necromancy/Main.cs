using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Kingmaker.Localization;
using Newtonsoft.Json.Linq;
using UnityModManagerNet;

namespace TheWillofHelaesSpells
{
    public static class Main
    {
        internal static UnityModManager.ModEntry Entry;
        internal static bool Ready { get; private set; }
        private static JObject[] strings;

        internal static void Configure(UnityModManager.ModEntry entry)
        {
            Entry = entry;
            try
            {
                strings = JArray.Parse(File.ReadAllText(Path.Combine(entry.Path, "LocalizedStrings.json")))
                    .OfType<JObject>()
                    .Where(item => ((string)item["Key"])?.StartsWith("Helaes.", StringComparison.Ordinal) == true)
                    .ToArray();
            }
            catch (Exception error) { entry.Logger.Error(error.ToString()); }
        }

        [HarmonyPatch(typeof(LocalizationManager), "OnLocaleChanged")]
        private static class Translation
        {
            [HarmonyPostfix, HarmonyPriority(Priority.Last)]
            internal static void Apply()
            {
                var pack = LocalizationManager.CurrentPack;
                if (pack == null || strings == null) return;
                var language = pack.Locale.ToString();
                foreach (var item in strings)
                    pack.PutString((string)item["Key"], (string)item[language] ?? (string)item["enGB"]);
            }
        }

        internal static class Initialize
        {
            private static bool started;
            internal static void AfterInit()
            {
                if (started) return;
                started = true;
                try
                {
                    Translation.Apply();
                    Catalog.Configure();
                    Catalog.VerifyRegistration();
                    NecromancerIntegration.ApplyQueuedLists();
                    Ready = true;
                    Entry.Logger.Log("Verified 19 necromancy spells, 2 corpse-shaping variants and class spell-list assignments.");
                }
                catch (Exception error) { Entry.Logger.Error("Necromancy spell registration failed: " + error); }
            }
        }
    }
}
