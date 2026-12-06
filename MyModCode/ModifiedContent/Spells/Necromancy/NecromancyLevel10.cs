using BlueprintCore.Actions.Builder;
using BlueprintCore.Actions.Builder.ContextEx;
using BlueprintCore.Blueprints.Configurators;
using BlueprintCore.Blueprints.Configurators.UnitLogic.ActivatableAbilities;
using BlueprintCore.Blueprints.CustomConfigurators;
using BlueprintCore.Blueprints.CustomConfigurators.Classes;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Buffs;
using BlueprintCore.Utils;
using BlueprintCore.Utils.Types;
using CruoromancerTweaks.Utils;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Designers.Mechanics.Buffs;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.ResourceLinks;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.AreaEffects;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Abilities.Components.CasterCheckers;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.UnitLogic.Mechanics.Conditions;
using Kingmaker.UnitLogic.Mechanics.Properties;
using Kingmaker.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Kingmaker.EntitySystem.Properties.BaseGetter.PropertyContextAccessor;

namespace CruoromancerTweaks.ModifiedContent.Spells.Necromancy
{
    internal class NecromancyLevel10
    {
        private static readonly string DeathRealmDescription = "DeathRealm.Description";
        private static readonly string PitOfDespairDescription = "PitOfDespair.Description";
        private static readonly string DoomOfServitudeDescription = "DoomOfServitude.Description";
        private static readonly string AbsoluteDeathDescription = "AbsoluteDeath.Description";

        public static void Configure()
        {
            BlueprintAbility DeathRealm = BlueprintTool.Get<BlueprintAbility>("16c3fe873538010459a8a3fd61304825");

            AbilityConfigurator.For(DeathRealm)
                .SetDescription(DeathRealmDescription)
                // 塑能系 → 死灵系
                .EditComponent<SpellComponent>(c =>
                {
                    c.School = SpellSchool.Necromancy;
                })
                .EditComponent<AbilityEffectRunAction>(c =>
                {
                    // 截图中负向等级是根动作列表里的 ContextActionDealDamage。
                    // 不递归搜索，避免修改强韧豁免成功时的伤害。
                    var negativeLevelAction = c.Actions.Actions
                        .OfType<ContextActionDealDamage>()
                        .FirstOrDefault();

                    if (negativeLevelAction != null)
                    {
                        negativeLevelAction.Value = new ContextDiceValue
                        {
                            DiceType = DiceType.D4,
                            DiceCountValue = 2,
                            BonusValue = 0
                        };
                    }
                })
                .Configure();

            BlueprintAbility PitOfDespair = BlueprintTool.Get<BlueprintAbility>("cc74245ba989480488925214dd925100");
            BlueprintAbilityAreaEffect PitOfDespairArea = BlueprintTool.Get<BlueprintAbilityAreaEffect>("b905a3c987f22cb49a246f0ab211f34c");
            BlueprintBuff PitOfDespairImmunity = BlueprintTool.Get<BlueprintBuff>("ab6c12dbb08530843aade6df0ba0101d");
            BlueprintUnit SummonedNightcrawlerLich = BlueprintTool.Get<BlueprintUnit>("2158490973a84fe38291089163cb4fa4");
            BlueprintFeature UndeadType = BlueprintTool.Get<BlueprintFeature>("734a29b693e9ec346ba2951b27987e33");

            // 保留旧版存档中已存在的 Buff 引用。
            BuffConfigurator.New(
                    "PitOfDespairMobileNightcrawlerUnburrowed", "81dc80dc294b445aaeb4cf574e184419")
                .SetFlags(BlueprintBuff.Flags.HiddenInUi)
                .Configure();
            BlueprintGuid CantMoveBuffGuid = BlueprintGuid.Parse("fcdb9249b94bd924aae64d2de58e21e3");

            BlueprintBuff NightcrawlerFollowBuff = BuffConfigurator.New(
                    "PitOfDespairNightcrawlerFollow", PitOfDespairFollow.FollowBuffId)
                .SetFlags(BlueprintBuff.Flags.HiddenInUi)
                .Configure();

            AbilityConfigurator.For(PitOfDespair)
                .SetDescription(PitOfDespairDescription)
                // 学派改为死灵学派
                .EditComponent<SpellComponent>(c =>
                {
                    c.School = SpellSchool.Necromancy;
                })

                // 范围预览只显示敌方目标
                .EditComponent<AbilityAoERadius>(c =>
                {
                    c.m_TargetType =
                        Kingmaker.UnitLogic.Abilities.Components.TargetType.Enemy;
                })

                // 陷坑和巨虫夜影持续时间改为每施法者等级分钟
                .EditComponent<AbilityEffectRunAction>(c =>
                {
                    foreach (var rootAction in c.Actions.Actions)
                    {
                        ActionTreeUtils.Walk(rootAction, action =>
                        {
                            if (action is ContextActionSpawnAreaEffect spawnArea)
                                spawnArea.DurationValue.Rate = DurationRate.Minutes;

                            if (action is ContextActionSpawnMonster spawnMonster)
                            {
                                spawnMonster.DurationValue.Rate = DurationRate.Minutes;
                                if (spawnMonster.m_Blueprint.Guid == SummonedNightcrawlerLich.AssetGuid)
                                {
                                    // 原版召唤后会永久施加禁止移动的状态，保留其余召唤动作。
                                    spawnMonster.AfterSpawn.Actions = spawnMonster.AfterSpawn.Actions
                                        .Where(a => !(a is ContextActionApplyBuff applyBuff &&
                                            applyBuff.m_Buff.Guid == CantMoveBuffGuid))
                                        .Append<GameAction>(new ContextActionApplyBuff
                                        {
                                            m_Buff = NightcrawlerFollowBuff.ToReference<BlueprintBuffReference>(),
                                            Permanent = true
                                        })
                                        .ToArray();
                                }
                            }
                        });
                    }
                })
                .Configure();


            AbilityAreaEffectConfigurator.For(PitOfDespairArea)
                // 自带甄选：区域只影响敌人
                .SetTargetType(BlueprintAbilityAreaEffect.TargetType.Enemy)

                // 坠落时受到20D6钝击伤害
                .EditComponent<AreaEffectPit>(c =>
                {
                    // 原版超过MaxUnitSize的生物会自动避开坑，无须豁免。
                    // 允许所有体型参加正常的坠坑/反射豁免流程。
                    c.MaxUnitSize = Kingmaker.Enums.Size.Colossal;

                    var originalActions =
                        c.OnFallAction?.Actions ?? Array.Empty<GameAction>();

                    var fallDamage = new ContextActionDealDamage
                    {
                        DamageType = DamageTypes.Physical(
                            form: PhysicalDamageForm.Bludgeoning
                        ),
                        Value = new ContextDiceValue
                        {
                            DiceType = DiceType.D6,
                            DiceCountValue = 20,
                            BonusValue = 0
                        },
                        IsAoE = false,
                        IgnoreCritical = true
                    };

                    c.OnFallAction = new ActionList
                    {
                        Actions = originalActions
                            .Append<GameAction>(fallDamage)
                            .ToArray()
                    };
                })
                .Configure();


            BuffConfigurator.For(PitOfDespairImmunity)
                .EditComponent<AddFactContextActions>(c =>
                {
                    // 原版已经是每轮执行一次。
                    // 将其中的负能量伤害明确设为每施法者等级1D6。
                    bool damageChanged = false;

                    foreach (var rootAction in c.NewRound.Actions)
                    {
                        ActionTreeUtils.Walk(rootAction, action =>
                        {
                            if (!damageChanged &&
                                action is ContextActionDealDamage dealDamage)
                            {
                                dealDamage.Value = new ContextDiceValue
                                {
                                    DiceType = DiceType.D6,
                                    DiceCountValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank
                                    },
                                    BonusValue = 0
                                };

                                dealDamage.IsAoE = true;
                                damageChanged = true;
                            }
                        });
                    }
                })
                .Configure();

            UnitConfigurator.For(SummonedNightcrawlerLich)
                // 只修改专用的召唤巨虫夜影蓝图，基础移速40英尺。
                .SetSpeed(40.Feet())
                // 复用原版巨虫夜影 AI 的钻地和出土能力。
                .AddToAddFacts(
                    UndeadType,
                    BlueprintTool.Get<BlueprintAbility>("06501fbe848142008b21b2065c4c7fbc"),
                    BlueprintTool.Get<BlueprintAbility>("8e053f50e795427a82afa5e4cc381c85"))
                .Configure();

            BlueprintAbility DoomOfServitude = BlueprintTool.Get<BlueprintAbility>( "24067ba8e0e69a14e83ff397826f6c6d");

            BlueprintBuff DoomOfServitudeBuff =
                BlueprintTool.Get<BlueprintBuff>(
                    "b7043130aeffe094285c8c74cd0ff576"
                );


            // 施法时造成的伤害
            AbilityConfigurator.For(DoomOfServitude)
                .SetDescription(DoomOfServitudeDescription)
                .EditComponents<ContextRankConfig>(
                    c =>
                    {
                        // DamageDice Rank = 施法者等级 × 6
                        c.m_Progression = ContextRankProgression.MultiplyByModifier;
                        c.m_StepLevel = 6;
                    },
                    c => c.m_Type == AbilityRankType.DamageDice
                )
                .EditComponent<AbilityEffectRunAction>(c =>
                {
                    foreach (var rootAction in c.Actions.Actions)
                    {
                        ActionTreeUtils.Walk(rootAction, action =>
                        {
                            if (action is ContextActionDealDamage dealDamage)
                            {
                                dealDamage.Value = new ContextDiceValue
                                {
                                    DiceType = DiceType.Zero,
                                    DiceCountValue = 0,
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.DamageDice
                                    }
                                };
                            }
                        });
                    }
                })
                .Configure();


            // Buff每轮造成的伤害
            BuffConfigurator.For(DoomOfServitudeBuff)
                .SetDescription(DoomOfServitudeDescription)
                .EditComponents<ContextRankConfig>(
                    c =>
                    {
                        // Default Rank = 施法者等级 × 6
                        c.m_Progression = ContextRankProgression.MultiplyByModifier;
                        c.m_StepLevel = 6;
                    },
                    c => c.m_Type == AbilityRankType.Default
                )
                .EditComponent<AddFactContextActions>(c =>
                {
                    foreach (var rootAction in c.NewRound.Actions)
                    {
                        ActionTreeUtils.Walk(rootAction, action =>
                        {
                            if (action is ContextActionDealDamage dealDamage)
                            {
                                dealDamage.Value = new ContextDiceValue
                                {
                                    DiceType = DiceType.Zero,
                                    DiceCountValue = 0,
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.Default
                                    }
                                };
                            }
                        });
                    }
                })
                .Configure();

            BlueprintAbility AbsoluteDeath = BlueprintTool.Get<BlueprintAbility>(
                "7d721be6d74f07f4d952ee8d6f8f44a0");

            // 独立创建，避免依赖八环法术的配置顺序。
            BlueprintBuff AbsoluteDeathHorrifiedBuff = BuffConfigurator.New(
                    "AbsoluteDeathHorrifiedBuff", "6C5E0A9D12B44A849F1C7D3E8B20A671")
                .AddCondition(Kingmaker.UnitLogic.UnitCondition.Frightened)
                .AddCondition(Kingmaker.UnitLogic.UnitCondition.MovementBan)
                .SetFlags(BlueprintBuff.Flags.HiddenInUi)
                .Configure();

            AbilityConfigurator.For(AbsoluteDeath)
                .SetDescription(AbsoluteDeathDescription)
                // 专门配置伤害数值，明确为CL×10，不依赖原版Rank的类型。
                .RemoveComponents(c => c is ContextRankConfig rank &&
                    rank.m_Type == AbilityRankType.DamageBonus)
                .AddComponent<ContextRankConfig>(c =>
                {
                    c.m_Type = AbilityRankType.DamageBonus;
                    c.m_BaseValueType = ContextRankBaseValueType.CasterLevel;
                    c.m_Progression = ContextRankProgression.MultiplyByModifier;
                    c.m_StepLevel = 10;
                    c.m_UseMin = false;
                    c.m_UseMax = false;
                })
                .EditComponent<AbilityEffectRunAction>(c =>
                {
                    c.SavingThrowType = SavingThrowType.Will;
                    // 完整替换效果树，避免只搜索最外层失败后静默跳过。
                    c.Actions = new ActionList
                    {
                        Actions = new GameAction[]
                        {
                            new ContextActionConditionalSaved
                            {
                                Failed = new ActionList
                                {
                                    Actions = new GameAction[] { new ContextActionKill() }
                                },
                                Succeed = new ActionList
                                {
                                    Actions = new GameAction[]
                                    {
                                        new ContextActionSavingThrow
                                        {
                                            Type = SavingThrowType.Fortitude,
                                            UseDCFromContextSavingThrow = true,
                                            Actions = new ActionList
                                            {
                                                Actions = new GameAction[]
                                                {
                                                    new ContextActionConditionalSaved
                                                    {
                                                        Failed = new ActionList
                                                        {
                                                            Actions = new GameAction[]
                                                            {
                                                                new ContextActionKill()
                                                            }
                                                        },
                                                        Succeed = new ActionList
                                                        {
                                                            Actions = new GameAction[]
                                                            {
                                                                new ContextActionDealDamage
                                                                {
                                                                    DamageType = new DamageTypeDescription
                                                                    {
                                                                        Type = DamageType.Energy,
                                                                        Energy = DamageEnergyType.Unholy
                                                                    },
                                                                    Value = new ContextDiceValue
                                                                    {
                                                                        DiceType = DiceType.Zero,
                                                                        DiceCountValue = 0,
                                                                        BonusValue = new ContextValue
                                                                        {
                                                                            ValueType = ContextValueType.Rank,
                                                                            ValueRank = AbilityRankType.DamageBonus
                                                                        }
                                                                    },
                                                                    HalfIfSaved = false,
                                                                    IgnoreCritical = true
                                                                },
                                                                new ContextActionApplyBuff
                                                                {
                                                                    m_Buff = AbsoluteDeathHorrifiedBuff
                                                                        .ToReference<BlueprintBuffReference>(),
                                                                    ToCaster = false,
                                                                    DurationValue = new ContextDurationValue
                                                                    {
                                                                        Rate = DurationRate.Rounds,
                                                                        DiceType = DiceType.Zero,
                                                                        DiceCountValue = 0,
                                                                        BonusValue = 1
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    };
                })
                .Configure();
        }
    }
}
