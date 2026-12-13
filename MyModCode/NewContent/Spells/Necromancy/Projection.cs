using System;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.Mechanics;
using Newtonsoft.Json;
using UnityEngine;
using static TheWillofHelaesSpells.GameRules;

namespace TheWillofHelaesSpells
{
    public sealed class ProjectionData { [JsonProperty] public UnitReference Shadow; }

    internal static class Projection
    {
        private const string UndeadClass = "19a2d9e58d916d04db4cd7ad2c7a3ee2";
        internal static void Start(MechanicsContext c)
        {
            var caster = c.MaybeCaster;
            if (Has(caster, Id.ShadowBody)) return;
            var template = Catalog.Get<BlueprintUnit>(Native.CR3_Shadow);
            // This is a projection, not a summoned monster: vanilla summons die if their caster falls unconscious.
            var direction = caster.OrientationDirection;
            Kingmaker.View.FreePlaceSelector.PlaceSpawnPlaces(1, 0.6f, caster.Position + direction * (caster.Corpulence + 0.65f));
            var position = Kingmaker.View.FreePlaceSelector.GetRelaxedPosition(0, true);
            var shadow = Game.Instance.EntityCreator.SpawnUnit(template, position, Quaternion.identity, caster.HoldingState);
            if (shadow == null) return;
            Buff body = null;
            try
            {
                shadow.GiveExperienceOnDeath = false;
                shadow.SwitchFactions(caster.Faction, true);
                shadow.GroupId = caster.GroupId;
                shadow.UpdateGroup();
                int delta = caster.Progression.CharacterLevel - shadow.Progression.CharacterLevel;
                var undead = Catalog.Get<BlueprintCharacterClass>(UndeadClass);
                if (delta < 0)
                {
                    shadow.Progression.RemoveClassLevels(undead, -delta);
                    AccessTools.PropertySetter(typeof(UnitProgressionData), "CharacterLevel")
                        .Invoke(shadow.Progression, new object[] { caster.Progression.CharacterLevel });
                }
                for (int i = 0; i < delta; i++) shadow.Progression.AddClassLevel(undead);
                shadow.Stats.HitPoints.BaseValue += caster.MaxHP - shadow.MaxHP;
                SetHp(shadow, caster.HPLeft);
                var link = Apply(shadow, Id.ShadowLink, c, null);
                if (link == null) { shadow.MarkForDestroy(); return; }
                link.IsNotDispelable = true;
                body = Apply(caster, Id.ShadowBody, c, SpellMetamagic.Duration(c, Rounds(Math.Max(1, c.Params.CasterLevel))));
                if (body == null) { shadow.MarkForDestroy(); return; }
                body.CallComponents<ProjectionBody>(b => b.Bind(shadow));
                TransferSelection(caster, shadow);
            }
            catch
            {
                body?.Remove();
                shadow.MarkForDestroy();
                throw;
            }
        }

        internal static void TransferSelection(UnitEntityData from, UnitEntityData to)
        {
            var selection = Game.Instance.UI?.SelectionManager;
            if (selection != null && to.View != null && to.IsDirectlyControllable && selection.IsSelected(from))
                selection.ReplaceSelection(from, to);
        }

        [HarmonyPatch(typeof(UnitEntityData), "get_IsDirectlyControllable")]
        private static class PlayerControl
        {
            [HarmonyPostfix]
            private static void After(UnitEntityData __instance, ref bool __result)
            {
                if (!Main.Ready || __result || !__instance.IsInGame || !__instance.IsPlayerFaction || __instance.IsDetached || __instance.State.IsPanicked || __instance.PreventDirectControl) return;
                var link = __instance.Buffs?.GetBuff(BuffType(Id.ShadowLink));
                if (link != null && !__instance.State.IsDead && link.Context.MaybeCaster?.IsPlayerFaction == true) __result = true;
            }
        }
    }

    [TypeId("173e37ec73db46f68435713b32288bc9")]
    public sealed class ProjectionBody : UnitBuffComponentDelegate<ProjectionData>, IUnitLifeStateChanged, IUnitHandler, IAreaHandler
    {
        public void Bind(UnitEntityData shadow) { Data.Shadow = shadow; }
        public void HandleUnitLifeStateChanged(UnitEntityData unit, UnitLifeState previous)
        {
            if (unit.State.IsDead) HandleUnitDeath(unit);
        }
        public void HandleUnitDeath(UnitEntityData unit)
        {
            if (Data.Shadow != unit || unit == null) return;
            Projection.TransferSelection(unit, Owner);
            Data.Shadow = default;
            if (!Owner.State.IsDead) SetHp(Owner, -1);
            Buff.Remove();
            unit.MarkForDestroy();
        }
        public void HandleUnitSpawned(UnitEntityData unit) { }
        public void HandleUnitDestroyed(UnitEntityData unit)
        {
            if (Data.Shadow != unit || unit == null) return;
            Data.Shadow = default;
            Buff.Remove();
        }
        public void OnAreaBeginUnloading() => Buff.Remove();
        public void OnAreaDidLoad() { }
        public override void OnRemoved()
        {
            var shadow = (UnitEntityData)Data.Shadow;
            Data.Shadow = default;
            if (shadow != null && !shadow.IsDisposed && !shadow.DestroyMark)
            {
                Projection.TransferSelection(shadow, Owner);
                shadow.MarkForDestroy();
            }
        }
    }
}
