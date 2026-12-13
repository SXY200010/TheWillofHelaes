using System.Linq;
using Kingmaker.ResourceLinks;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.Visual.Particles;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Sound;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.Utility;
using Kingmaker.View.MapObjects;
using Kingmaker.Visual.Animation.Kingmaker.Actions;
using Kingmaker.Visual.Particles.FxSpawnSystem;
using Kingmaker.Visual.Sound;
using UnityEngine;

namespace TheWillofHelaesSpells
{
    internal static class HexChant
    {
        private static readonly BlueprintGuid Hex = BlueprintGuid.Parse(Id.HexVulnerability);
        private static bool IsHex(AbilityData ability) => ability?.Blueprint.AssetGuid == Hex;

        [HarmonyPatch(typeof(AbilityData), "get_VoiceIntensity")]
        private static class Voice
        {
            [HarmonyPostfix]
            private static void After(AbilityData __instance, ref AbilityData.VoiceIntensityType __result)
            {
                if (IsHex(__instance)) __result = AbilityData.VoiceIntensityType.Medium;
            }
        }

        [HarmonyPatch(typeof(UnitUseAbility), "OnStart")]
        private static class MissingPrecastVoice
        {
            [HarmonyPostfix]
            private static void After(UnitUseAbility __instance, UnitAnimationActionCastSpell.SpecialBehaviourType ___m_Special)
            {
                var ability = __instance.Ability;
                if (!IsHex(ability)) return;
                var caster = __instance.Executor;
                if (caster.SilentCaster || caster.View == null) return;
                var source = ability.SpellSource;
                if (___m_Special != UnitAnimationActionCastSpell.SpecialBehaviourType.NoPrecast &&
                    source != SpellSource.None && ability.SpellLevel > 0) return; // SpawnPrecastFx already posted it.
                var voice = source == SpellSource.Divine ? SpellSource.Divine : SpellSource.Arcane;
                SoundEventsManager.PostEvent($"{voice}_{ability.SpellSchool}_{ability.VoiceIntensity}_{caster.Gender}", caster.View.gameObject);
            }
        }
    }

    internal static class TargetEffects
    {
        private static PrefabLink cold, burst, scream, rage;
        private static bool shriekBank, zombieBank;

        internal static void Configure()
        {
            cold = Impact(Native.FrigidTouch);
            burst = Impact(Native.SoundBurst);
            scream = Impact(Native.EarPiercingScream);
            rage = Catalog.Get<BlueprintBuff>(Native.DemonRageBuff).GetComponent<AddFactContextActions>()
                .Activated.Actions.OfType<ContextActionSpawnFx>().First().PrefabLink;
        }

        private static PrefabLink Impact(string spell) => Catalog.Get<BlueprintAbility>(spell)
            .GetComponents<AbilitySpawnFx>().First(f => f.Time == AbilitySpawnFxTime.OnApplyEffect).PrefabLink;

        private static void OnUnit(PrefabLink link, MechanicsContext c, UnitEntityData u)
        {
            var prefab = link.Load();
            if (prefab != null) FxHelper.SpawnFxOnUnit(prefab, u.View, c.MaybeCaster.IsPlayerFaction,
                priority: FxPriority.Important);
        }

        internal static void OnTarget(Effect effect, MechanicsContext c, UnitEntityData u)
        {
            if (c.DisableFx || u.View == null) return;
            switch (effect)
            {
                case Effect.NegativeRay:
                    OnUnit(cold, c, u);
                    break;
                case Effect.Agony:
                    var pulse = burst.Load();
                    if (pulse != null) FxHelper.SpawnFxOnPoint(pulse, u.Position, c.MaybeCaster.IsPlayerFaction,
                        Quaternion.identity, FxPriority.Important);
                    OnUnit(scream, c, u);
                    BankVoice("CRE_ImmMandragora", "ImmMandragora_Shriek_Voice", ref shriekBank, u);
                    break;
                case Effect.Rage:
                    OnUnit(rage, c, u);
                    var asks = u.View.Asks;
                    var cry = asks?.Aggro?.Entries?.FirstOrDefault(e => !string.IsNullOrEmpty(e?.AkEvent) && !e.Locked);
                    if (cry == null || SoundEventsManager.PostEvent(cry.AkEvent, u.View.gameObject) == 0)
                        BankVoice("CRE_Zombie", "Zombie_Aggro_Voice", ref zombieBank, u);
                    break;
            }
        }

        private static void BankVoice(string bank, string sound, ref bool loaded, UnitEntityData target)
        {
            // Keep one bank reference for the mod lifetime. Targets can disappear while a one-shot is playing.
            if (!loaded) { SoundBanksManager.LoadBankSync(bank); loaded = true; }
            SoundEventsManager.PostEvent(sound, target.View.gameObject);
        }
    }

    // AreaEffectView normally updates world-placed FX only. Unit-attached areas rely on
    // the prefab's snap locator, which the stench cloud does not reliably follow.
    [HarmonyPatch(typeof(AreaEffectView), nameof(AreaEffectView.SpawnFxs))]
    internal static class DoomVisual
    {
        private static readonly BlueprintGuid Field = BlueprintGuid.Parse(Id.DoomField);

        [HarmonyPostfix]
        private static void After(AreaEffectView __instance, BlueprintAbilityAreaEffectReference ___m_Blueprint,
            TargetWrapper ___m_Target, IFxHandle ___m_SpawnedFx)
        {
            if (___m_Blueprint?.Guid != Field || ___m_SpawnedFx == null || !__instance.OnUnit) return;
            var follow = __instance.GetComponent<DoomCloudFollow>() ?? __instance.gameObject.AddComponent<DoomCloudFollow>();
            follow.Bind(___m_SpawnedFx, ___m_Target.Unit);
        }
    }

    public sealed class DoomCloudFollow : MonoBehaviour
    {
        private IFxHandle handle;
        private UnitEntityData carrier;
        private GameObject cloud;
        private ParticleSystem[] anchored;

        internal void Bind(IFxHandle current, UnitEntityData unit)
        {
            if (current == handle && unit == carrier) return;
            Restore();
            handle = current;
            carrier = unit;
        }

        private void LateUpdate()
        {
            if (handle == null || handle.IsDestroyed || !handle.IsSpawned || carrier?.View == null) return;
            var spawned = handle.SpawnedObject;
            if (spawned == null) return;
            spawned.transform.position = carrier.View.transform.position;
            if (spawned == cloud) return;
            Restore();
            cloud = spawned;
            anchored = cloud.GetComponentsInChildren<ParticleSystem>(true)
                .Where(system => system.main.simulationSpace == ParticleSystemSimulationSpace.World).ToArray();
            foreach (var system in anchored)
            {
                var main = system.main;
                system.Clear(false);
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (anchored != null)
                foreach (var system in anchored)
                    if (system != null)
                    {
                        var main = system.main;
                        main.simulationSpace = ParticleSystemSimulationSpace.World;
                    }
            anchored = null;
            cloud = null;
        }
    }
}
