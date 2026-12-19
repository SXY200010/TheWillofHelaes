using Kingmaker.UnitLogic.Abilities.Blueprints;
using System;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Controllers.Units;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Newtonsoft.Json;
using static TheWillofHelaesSpells.GameRules;

namespace TheWillofHelaesSpells
{
    [TypeId("f3ea9df7234f4486a897cb122adc138e")]
    public sealed class AgonyRules : UnitBuffComponentDelegate,
        IInitiatorRulebookHandler<RuleCalculateWeaponStats>, IInitiatorRulebookHandler<RuleCastSpell>
    {
        public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
        {
            if (evt.Weapon?.Blueprint.IsMelee == true) evt.AddDamageModifier(-2, Fact, ModifierDescriptor.Penalty);
        }
        public void OnEventAboutToTrigger(RuleCastSpell evt)
        {
            if (evt.Spell.Blueprint.Type != AbilityType.Spell || evt.IsDuplicateSpellApplied || evt.IsCutscene) return;
            var check = new RuleCheckConcentration(Owner, evt.Spell) { CustomDC = Context.Params.DC, AddTwiceSpellLevel = false };
            if (!Context.TriggerRule(check).Success) evt.ForceFail = true;
        }
        public void OnEventDidTrigger(RuleCastSpell evt) { }
        public void OnEventDidTrigger(RuleCalculateWeaponStats evt) { }
    }

    // Persistent state belongs to the individual buff on the unit.
    public sealed class StageData
    {
        [JsonProperty] public int Stage;
        internal int AdvanceOnFailedSave(bool saved)
        {
            if (saved) return 0;
            return ++Stage;
        }
    }
    [TypeId("53df988f9be14b839b7071f2e9a9a11a")]
    public sealed class AgeClock : UnitBuffComponentDelegate<StageData>, ITickEachRound
    {
        private static readonly string[] stages = { Id.Age1, Id.Age2, Id.Age3 };
        internal void StartAging() { if (Data.Stage == 0) Advance(); }
        public void OnNewRound() { if (Data.Stage < stages.Length) Advance(); }
        private void Advance()
        {
            var next = Apply(Owner, stages[Data.Stage], Context, Buff.TimeLeft);
            if (next == null) return;
            if (Data.Stage > 0) ByCaster(Owner, stages[Data.Stage - 1], Context.MaybeCaster)?.Remove();
            Buff.StoreFact(next);
            Data.Stage++;
        }
    }

    public sealed class RotData
    {
        [JsonProperty] public int DC;
        [JsonProperty] public int ConsecutiveSaves;
        [JsonProperty] public UnitReference Carrier;
        internal bool RecordSave(bool saved)
        {
            ConsecutiveSaves = saved ? ConsecutiveSaves + 1 : 0;
            return ConsecutiveSaves >= 2;
        }
    }

    [TypeId("364397269a0345a3bb04920a9f11ddc5")]
    public sealed class PlagueAttacks : UnitBuffComponentDelegate, IInitiatorRulebookHandler<RuleAttackWithWeapon>
    {
        public void OnEventAboutToTrigger(RuleAttackWithWeapon evt) { }
        public void OnEventDidTrigger(RuleAttackWithWeapon evt)
        {
            var target = evt.Target;
            if (evt.AttackRoll?.IsHit != true || evt.Weapon?.Blueprint.Type.IsNatural != true || target.State.IsDead) return;
            Apply(target, Id.AcidImpact, Context, TimeSpan.FromSeconds(1));
            if (Undead(target) || Construct(target) || IsMapObject(target)) return;
            var dc = 10 + Owner.Progression.CharacterLevel / 2 + Owner.Stats.Constitution.Bonus;
            if (target.State.HasCondition(UnitCondition.Fatigued))
                Apply(target, Native.Exhausted, Context, Buff.TimeLeft);
            if (Save(Context, target, SavingThrowType.Fortitude, dc)) return;
            var active = target.Buffs.GetBuff(BuffType(Id.Rot));
            if (active != null) return;
            var rot = Apply(target, Id.Rot, Context, null);
            rot?.CallComponents<RotDisease>(d => d.SetCarrier(Owner, dc));
        }
    }

    [TypeId("6f7ea5a9882f4139b1c385eb547de5a0")]
    public sealed class RotDisease : UnitBuffComponentDelegate<RotData>, ITickEachRound
    {
        public void SetCarrier(UnitEntityData carrier, int dc) { Data.Carrier = carrier; Data.DC = dc; }
        public void OnNewRound()
        {
            if (Data.DC == 0) return;
            bool saved = Save(Context, Owner, SavingThrowType.Fortitude, Data.DC);
            if (Data.RecordSave(saved)) Buff.Remove();
            if (saved) return;
            if (!Owner.State.HasCondition(UnitCondition.Fatigued) && !Owner.State.HasCondition(UnitCondition.Exhausted))
            {
                var fatigue = Apply(Owner, Native.Fatigued, Context, null);
                if (fatigue != null) Buff.StoreFact(fatigue);
            }
            var source = (UnitEntityData)Data.Carrier ?? Owner;
            Context.TriggerRule(new RuleDealStatDamage(source, Owner, StatType.Constitution, Kingmaker.RuleSystem.DiceFormula.Zero, 1) { Reason = Context });
        }
    }

    [TypeId("ea18ebd8cf824c48ac90ce615b419bb4")]
    public sealed class SuffocationClock : UnitBuffComponentDelegate<StageData>, ITickEachRound
    {
        public void OnNewRound()
        {
            if (!Breathes(Owner)) { Buff.Remove(); return; }
            var next = Data.AdvanceOnFailedSave(Save(Context, Owner, SavingThrowType.Fortitude));
            if (next == 0) return;
            if (next == 1)
            {
                if (Owner.HPLeft > 1) SetHp(Owner, 1);
            }
            else
            {
                using (Context.GetDataScope(Owner)) new ContextActionKill().RunAction();
                Buff.Remove();
            }
        }
    }
}
