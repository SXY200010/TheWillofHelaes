using BlueprintCore.Utils;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Commands;
using System.Linq;
using System;
using UnityEngine;

namespace CruoromancerTweaks.Utils
{
    [HarmonyPatch(typeof(Game), nameof(Game.Tick))]
    internal static class PitOfDespairFollow
    {
        private static readonly BlueprintGuid Nightcrawler = BlueprintGuid.Parse("2158490973a84fe38291089163cb4fa4");
        internal const string FollowBuffId = "cbd157826f26435ca7b42a64e765ac34";
        private static readonly BlueprintGuid FollowBuff = BlueprintGuid.Parse(FollowBuffId);
        private static readonly BlueprintGuid Burrowed = BlueprintGuid.Parse("c568b045991644c89c58667c6a17180d");
        private static readonly BlueprintGuid Burrow = BlueprintGuid.Parse("06501fbe848142008b21b2065c4c7fbc");
        private static readonly BlueprintGuid Unburrow = BlueprintGuid.Parse("8e053f50e795427a82afa5e4cc381c85");
        private static readonly LogWrapper Logger = LogWrapper.Get(nameof(PitOfDespairFollow));
        private static float nextUpdate;

        private static void Postfix(Game __instance)
        {
            if (!Main.Enabled || __instance.IsPaused || __instance.Player?.IsInCombat != false ||
                Time.realtimeSinceStartup < nextUpdate)
                return;

            nextUpdate = Time.realtimeSinceStartup + 0.5f;
            var state = __instance.State;
            if (state == null)
                return;

            try
            {
                foreach (var entity in state.Units)
                {
                    if (entity is UnitEntityData unit && unit.Blueprint.AssetGuid == Nightcrawler &&
                        unit.IsInGame && !unit.Descriptor.State.IsDead &&
                        !unit.CombatState.IsInCombat && unit.Commands.Standard == null)
                        UpdateFollower(unit);
                }
            }
            catch (Exception exception)
            {
                Logger.Error("Failed to update Pit of Despair followers.", exception);
            }
        }

        private static void UpdateFollower(UnitEntityData unit)
        {
            UnitEntityData caster = null;
            bool underground = false;
            foreach (var buff in unit.Buffs)
            {
                if (buff.Blueprint.AssetGuid == FollowBuff)
                    caster = buff.Context?.MaybeCaster ?? caster;
                if (buff.Blueprint.AssetGuid == Burrowed)
                    underground = true;
            }

            if (caster == null || !caster.IsInGame || caster.Descriptor.State.IsDead ||
                !Game.Instance.Player.PartyAndPets.Contains(caster))
                return;

            float distance = Vector3.Distance(unit.Position, caster.Position);
            if (!underground)
            {
                if (distance > 8f)
                    Cast(unit, Burrow, unit);
                return;
            }

            if (distance <= 3f)
                Cast(unit, Unburrow, caster);
            else
                unit.Commands.Run(new UnitMoveTo(caster.Position, 2f));
        }

        private static void Cast(UnitEntityData unit, BlueprintGuid abilityId, UnitEntityData target)
        {
            foreach (var ability in unit.Abilities)
            {
                if (ability.Blueprint.AssetGuid == abilityId)
                {
                    unit.Commands.Run(new UnitUseAbility(ability.Data, target));
                    return;
                }
            }
        }
    }
}
