using BlueprintCore.Blueprints.Configurators.Items.Ecnchantments;
using BlueprintCore.Blueprints.Configurators.UnitLogic.Properties;
using BlueprintCore.Blueprints.CustomConfigurators;
using BlueprintCore.Blueprints.CustomConfigurators.Classes;
using BlueprintCore.Blueprints.CustomConfigurators.Classes.Selection;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Abilities;
using BlueprintCore.Blueprints.CustomConfigurators.UnitLogic.Buffs;
using BlueprintCore.Utils;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Prerequisites;
using Kingmaker.Blueprints.Classes.Selection;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Ecnchantments;
using Kingmaker.Craft;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.Designers.Mechanics.Recommendations;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.RuleSystem;
using Kingmaker.UI.GenericSlot;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.AreaEffects;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.UnitLogic.Mechanics.Conditions;
using Kingmaker.UnitLogic.Mechanics.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using static Kingmaker.Armies.TacticalCombat.Grid.TacticalCombatGrid;
using static RootMotion.FinalIK.HitReactionVRIK;

namespace CruoromancerTweaks.ModifiedContent.Classes
{
    internal class LichMythic
    {
        public static void Configure()
        {
            //死灵亲和
            BlueprintFeature NecromancySpellDCBonusLichFeature =
                FeatureConfigurator.New("NecromancySpellDCBonusLichFeature", "C05CFD0B-71F6-4ADB-8BFB-C04CFF1C5D91")
                .AddIncreaseSpellSchoolDC(
                    bonusDC: 1,
                    school: Kingmaker.Blueprints.Classes.Spells.SpellSchool.Necromancy)
                .Configure();
            BlueprintFeature NecromancySpellDCBonusCheckerFeature =
                FeatureConfigurator.New("NecromancySpellDCBonusCheckerFeature", "53E4F398-1A09-46C3-91B1-039C7211EB05")
                .SetDisplayName("NecromancySpellDCBonusCheckerFeature.Name")
                .SetDescription("NecromancyAffinityLichFeature.Description")
                .AddFeatureIfHasFact(
                    checkedFact: BlueprintTool.Get<BlueprintFeature>("c7b13c8ac6d9acd4bba02ceb648e9a35"),
                    feature: NecromancySpellDCBonusLichFeature)
                .Configure();
            BlueprintFeature NegativeEnergyAffinityLichFeature =
                FeatureConfigurator.New("NegativeEnergyAffinityLichFeature", "ACA039AD-1684-465C-8532-18B608998662")
                .CopyFrom(BlueprintTool.Get<BlueprintFeature>("c7b13c8ac6d9acd4bba02ceb648e9a35"),
                component =>
                {
                    return true;
                })
                .SetDescription("NegativeEnergyAffinityLichFeature.Description")
                .Configure();
            BlueprintFeature NecromancyAffinityLichFeature =
                FeatureConfigurator.New("NecromancyAffinityLichFeature", "46DD6865-7272-4C07-9C47-F27B176595A4")
                .SetDisplayName("NecromancyAffinityLichFeature.Name")
                .SetDescription("NecromancyAffinityLichFeature.Description")
                .AddFacts(
                    facts: [
                        NecromancySpellDCBonusCheckerFeature,
                        NegativeEnergyAffinityLichFeature
                        ])
                .Configure();
            //巫妖增加死灵亲和、调整巫妖之力等级
            BlueprintFeatureSelection LichUniqueAbilitiesSelection = BlueprintTool.Get<BlueprintFeatureSelection>("1f646b820a37d3d4a8ab116a24ee0022");
            ProgressionConfigurator.For("ccec4e01b85bf5d46a3c3717471ba639")
                .RemoveFromLevelEntries(
                level:4,
                features: [LichUniqueAbilitiesSelection])
                .AddToLevelEntry(
                level: 1, 
                features: [NecromancyAffinityLichFeature])
                .AddToLevelEntry(
                level: 3,
                features: [LichUniqueAbilitiesSelection])
                .AddToLevelEntry(
                level: 5,
                features: [LichUniqueAbilitiesSelection])
                .Configure();
            //不损亡骨
            FeatureConfigurator.For("42274a4428cb43b40acf771a7f5ddfac")
                .EditComponent<AddDamageResistancePhysical>(c =>
                c.Value = 15)
                .AddContextStatBonus(
                stat: StatType.AC, 
                value: 2,
                descriptor: ModifierDescriptor.NaturalArmor)
                .AddSpellResistance(value: 10)
                .SetDescription("IndestructibleBonesFeature.Description")
                .Configure();
            //噬星之寒、操纵恐惧
            UnitPropertyConfigurator.For("4358468cba854a6db8f60909dacf8203")
                .EditComponent<SimplePropertyGetter>(c =>
                {
                    if (c.Property == UnitProperty.Level){
                        c.Settings = new PropertySettings
                        {
                            m_Progression = PropertySettings.Progression.AsIs
                        };
                    }
                })
                .Configure();
            //死亡武器
            BlueprintWeaponEnchantment WeaponOfDeathDamageEnchantment = 
                WeaponEnchantmentConfigurator.New("WeaponOfDeathDamageEnchantment", "DA479944-BCD6-42EB-A00F-1D79CE23566D")
                .AddWeaponEnergyDamageDice(
                    element: DamageEnergyType.Unholy,
                    energyDamageDice: new DiceFormula
                    {
                        m_Dice = DiceType.D6,
                        m_Rolls = 2
                    })
                .Configure();
            BuffConfigurator.For("a8c1e364f631f8a46b8ef23a5528c806")
                .AddBuffEnchantAnyWeapon(
                enchantmentBlueprint: WeaponOfDeathDamageEnchantment,
                slot: EquipSlotBase.SlotType.PrimaryHand)
                .AddBuffEnchantAnyWeapon(
                enchantmentBlueprint: WeaponOfDeathDamageEnchantment,
                slot: EquipSlotBase.SlotType.SecondaryHand)
                .Configure();
            //死灵伴兽
            BlueprintFeature UndeadMountBonusFeature =
                FeatureConfigurator.New("UndeadMountBonusFeature", "9C550445-BB2F-472A-A2A5-51E0825D75E6")
                .AddContextStatBonus(
                    stat: StatType.AdditionalAttackBonus,
                    value: 2,
                    descriptor: ModifierDescriptor.Profane)
                .AddContextStatBonus(
                    stat: StatType.AdditionalDamage,
                    value: 2,
                    descriptor: ModifierDescriptor.Profane)
                .AddContextStatBonus(
                    stat: StatType.AC,
                    value: 2,
                    descriptor: ModifierDescriptor.Profane)
                .Configure();
            BlueprintFeature UndeadMountBonusChecker =
                FeatureConfigurator.New("UndeadMountBonusChecker", "F708FC79-C78E-40C4-ADEE-F8BC6AA00873")
                .AddFeatureIfHasFact(
                    checkedFact: BlueprintTool.Get<BlueprintArchetype>("3ae8abeef5615294c85a2d0f92f592de"),
                    feature: UndeadMountBonusFeature)
                .Configure();
            FeatureConfigurator.For("a46d64cfd32fc3749a5897657247a680")
                .AddFeatureToPet(
                feature: UndeadMountBonusChecker)
                .Configure();
            //生命凋零打精神
            BuffConfigurator.For("adf9b3eb94476ea4fa12215a8465cb6c")
                .AddContextRankConfig(
                new ContextRankConfig
                {
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_BuffRankMultiplier = 1,
                    m_Max = 10,
                    m_Min = 0,
                    m_Progression = ContextRankProgression.BonusValue,
                    m_StepLevel = 0
                })
                .AddContextCalculateSharedValue(
                value: new ContextDiceValue
                {
                    BonusValue = new ContextValue
                    {
                        ValueType = ContextValueType.Rank,
                        ValueRank = AbilityRankType.Default
                    },
                    DiceCountValue = new ContextValue
                    {
                        Value = 1
                    },
                    DiceType = DiceType.One
                },
                valueType: AbilitySharedValue.Damage)
                .EditComponent<AddOutgoingDamageTrigger>(edit: c =>
                {
                    var list = c.Actions.Actions.ToList();
                    foreach (ContextActionDealDamage i in list.Cast<ContextActionDealDamage>())
                    {
                        i.Value = new ContextDiceValue
                        {
                            BonusValue = new ContextValue
                            {
                                m_AbilityParameter = AbilityParameterType.Level,
                                Property = UnitProperty.None,
                                PropertyName = ContextPropertyName.Value1,
                                Value = 0,
                                ValueType = ContextValueType.Shared,
                                ValueShared = AbilitySharedValue.Damage
                            },
                            DiceCountValue = new ContextValue
                            {
                                Value = 0
                            },
                            DiceType = DiceType.Zero
                        };
                    }
                    c.Actions.Actions = [.. list];
                })
                .Configure();
            //生命凋零打身体
            BuffConfigurator.For("014fafcdb74a7364cb5a921da7bb1722")
                .AddContextRankConfig(
                new ContextRankConfig
                {
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_BuffRankMultiplier = 1,
                    m_Max = 10,
                    m_Min = 0,
                    m_Progression = ContextRankProgression.BonusValue,
                    m_StepLevel = 0
                })
                .AddContextCalculateSharedValue(
                value: new ContextDiceValue
                {
                    BonusValue = new ContextValue
                    {
                        ValueType = ContextValueType.Rank,
                        ValueRank = AbilityRankType.Default
                    },
                    DiceCountValue = new ContextValue
                    {
                        Value = 1
                    },
                    DiceType = DiceType.One
                },
                valueType: AbilitySharedValue.Damage)
                .EditComponent<AddOutgoingDamageTrigger>(edit: c =>
                {
                    var list = c.Actions.Actions.ToList();
                    foreach (ContextActionDealDamage i in list.Cast<ContextActionDealDamage>())
                    {
                        i.Value = new ContextDiceValue
                        {
                            BonusValue = new ContextValue
                            {
                                m_AbilityParameter = AbilityParameterType.Level,
                                Property = UnitProperty.None,
                                PropertyName = ContextPropertyName.Value1,
                                Value = 0,
                                ValueType = ContextValueType.Shared,
                                ValueShared = AbilitySharedValue.Damage
                            },
                            DiceCountValue = new ContextValue
                            {
                                Value = 0
                            },
                            DiceType = DiceType.Zero
                        };
                    }
                    c.Actions.Actions = [.. list];
                })
                .Configure();
            //负向能量掌控打负向等级
            BuffConfigurator.For("c02841956a5744741a68af974789d06d")
                .AddContextRankConfig(
                new ContextRankConfig
                {
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_BuffRankMultiplier = 1,
                    m_Max = 10,
                    m_Min = 0,
                    m_Progression = ContextRankProgression.Div2,
                    m_StepLevel = 0,
                    m_Type = AbilityRankType.DamageDice
                })
                .AddContextCalculateSharedValue(
                value: new ContextDiceValue
                {
                    BonusValue = new ContextValue
                    {
                        ValueType = ContextValueType.Rank,
                        ValueRank = AbilityRankType.DamageDice
                    },
                    DiceCountValue = new ContextValue
                    {
                        Value = 1
                    },
                    DiceType = DiceType.One
                },
                valueType: AbilitySharedValue.Damage)
                .EditComponents<AddInitiatorAttackRollTrigger>(c =>
                {
                    var list = c.Action.Actions.ToList();
                    foreach (ContextActionDealDamage i in list.Cast<ContextActionDealDamage>())
                    {
                        i.Value = new ContextDiceValue
                        {
                            BonusValue = new ContextValue
                            {
                                m_AbilityParameter = AbilityParameterType.Level,
                                Property = UnitProperty.None,
                                PropertyName = ContextPropertyName.Value1,
                                Value = 0,
                                ValueType = ContextValueType.Shared,
                                ValueShared = AbilitySharedValue.Damage
                            },
                            DiceCountValue = new ContextValue
                            {
                                Value = 0
                            },
                            DiceType = DiceType.Zero
                        };
                    }
                    c.Action.Actions = [.. list];
                },
                predicate: c =>true)
                .Configure();
            //无尽死尸
            //操纵亡者资源计数
            BlueprintAbilityResource.Amount AnimateDeadAmount = new()
            {
                BaseValue = 1,
                IncreasedByLevelStartPlusDivStep = true,
                LevelStep = 2,
                m_ClassDiv = [
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7").ToReference<BlueprintCharacterClassReference>()
                ],
                PerStepIncrease = 1,
                StartingIncrease = 1,
                StartingLevel = 1
            };
            //次等操纵亡者资源
            BlueprintAbilityResource AnimateDeadLesserLichAbilityResource =
                AbilityResourceConfigurator.New("AnimateDeadLesserLichAbilityResource", "40E1E000-43BD-406F-9214-3949E84FF78B")
                .SetMax(10)
                .SetMin(0)
                .SetUseMax(false)
                .SetMaxAmount(
                    AnimateDeadAmount
                )
                .Configure();
            //次等操纵亡者资源特征
            BlueprintFeature AnimateDeadLesserLichAbilityResourceFeature =
                FeatureConfigurator.New("AnimateDeadLesserLichAbilityResourceFeature", "9DCC3F51-D26B-41F8-A4E5-4BEBD0598B71")
                .AddAbilityResources(
                    resource: AnimateDeadLesserLichAbilityResource,
                    restoreAmount: true
                )
                .SetHideInUI()
                .Configure();
            //次等操纵亡者
            BlueprintAbility AnimateDeadLesserLichAbility =
                AbilityConfigurator.New("AnimateDeadLesserLichAbility", "E7F8E424-D780-4978-82C8-E0C23E91F6D8")
                .CopyFrom(BlueprintTool.Get<BlueprintAbility>("57fcf8016cf04da4a8b33d2add14de7e"),
                component =>
                {
                    if (component is SpellListComponent | component is AbilityEffectRunAction)
                    {
                        return false;
                    }
                    else
                    {
                        return true;
                    }
                })
                .SetType(AbilityType.SpellLike)
                .AddContextRankConfig(new ContextRankConfig
                {
                    m_Type = AbilityRankType.DamageDice,
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_Progression = ContextRankProgression.AsIs,
                    m_StepLevel = 0
                })
                .AddAbilityResourceLogic(
                    amount: 1,
                    isSpendResource: true,
                    requiredResource: AnimateDeadLesserLichAbilityResource
                )
                .AddAbilityEffectRunAction(
                    actions: new ActionList
                    {
                        Actions = [
                            new ContextActionSpawnMonster{
                                m_Blueprint = BlueprintTool.Get<BlueprintUnit>("53e228ba7fe18104c93dc4b7294a1b30").ToReference<BlueprintUnitReference>(),
                                m_SummonPool = BlueprintTool.Get<BlueprintSummonPool>("d94c93e7240f10e41ae41db4c83d1cbe").ToReference<BlueprintSummonPoolReference>(),
                                CountValue = new ContextDiceValue{
                                    BonusValue = new ContextValue
                                    {
                                        Value = 1,
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.ProjectilesCount
                                    },
                                    DiceCountValue = new ContextValue
                                    {
                                        Value = 1
                                    },
                                    DiceType = DiceType.D3
                                },
                                AfterSpawn = new ActionList{
                                    Actions = [
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintBuff>("406711ebdd8f4f419e95c9b4778b5927").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("169d03bbccdbdc542ae1a57d83673d80").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        },
                                        new ContextActionApplyBuff{
                                            m_Buff = BlueprintTool.Get<BlueprintBuff>("6fcdf014694b2b542a867763b4369cb3").ToReference<BlueprintBuffReference>(),
                                            Permanent = true
                                        },
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintFeature>("d45a818a74b842f3912adc22419b2760").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("621c0d208a6e4ef4b3e2c0e50421082a").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        }
                                    ]
                                },
                                DurationValue = new ContextDurationValue
                                {
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.DamageDice
                                    },
                                    DiceCountValue = 0,
                                    DiceType = DiceType.Zero,
                                    Rate = DurationRate.TenMinutes
                                },
                                LevelValue = new ContextValue
                                {
                                    Value = 0
                                }
                            }
                        ]
                    })
                .Configure();
            //次等操纵亡者特征
            BlueprintFeature AnimateDeadLesserLichFeature =
                FeatureConfigurator.New("AnimateDeadLesserLichFeature", "B09E244E-52B2-408E-A570-8C1BE4D729B6")
                .SetDisplayName("AnimateDeadLesserLichFeature.Name")
                .SetDescription("AnimateDeadLesserLichFeature.Description")
                .AddFacts([
                    AnimateDeadLesserLichAbility,
                    AnimateDeadLesserLichAbilityResourceFeature
                ])
                .Configure();
            //操纵亡者资源
            BlueprintAbilityResource AnimateDeadLichAbilityResource =
                AbilityResourceConfigurator.New("AnimateDeadLichAbilityResource", "B18B9A01-7691-4A74-9897-13FCD479F0C1")
                .SetMax(1)
                .SetMin(0)
                .SetUseMax(false)
                .SetMaxAmount(
                    AnimateDeadAmount
                )
                .Configure();
            //操纵亡者资源特征
            BlueprintFeature AnimateDeadLichAbilityResourceFeature =
                FeatureConfigurator.New("AnimateDeadLichAbilityResourceFeature", "8E5CA1D0-A2EE-4088-9F31-0DC7530CBFBD")
                .AddAbilityResources(
                    resource: AnimateDeadLichAbilityResource,
                    restoreAmount: true
                )
                .SetHideInUI()
                .Configure();
            //操纵亡者
            BlueprintAbility AnimateDeadLichAbility =
                AbilityConfigurator.New("AnimateDeadLichAbility", "314D251D-0DAA-4A81-8383-6AFFFC97AA18")
                .CopyFrom(
                    blueprint: BlueprintTool.Get<BlueprintAbility>("4b76d32feb089ad4499c3a1ce8e1ac27"),
                    componentTypes: [ 
                        typeof(ContextRankConfig),
                        typeof(SpellComponent),
                        typeof(SpellDescriptorComponent),
                        typeof(RecommendationNoFeatFromGroup),
                        typeof(CraftInfoComponent)
                    ]
                )
                .SetType(AbilityType.SpellLike)
                .AddContextRankConfig(new ContextRankConfig
                {
                    m_Type = AbilityRankType.DamageDice,
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_Progression = ContextRankProgression.AsIs,
                    m_StepLevel = 0
                })
                .AddAbilityResourceLogic(
                    amount: 1,
                    isSpendResource: true,
                    requiredResource: AnimateDeadLesserLichAbilityResource
                )
                .AddAbilityEffectRunAction(
                    actions: new ActionList
                    {
                        Actions = [
                            new ContextActionSpawnMonster{
                                AfterSpawn = new ActionList{
                                    Actions = [
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintBuff>("406711ebdd8f4f419e95c9b4778b5927").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("169d03bbccdbdc542ae1a57d83673d80").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        },
                                        new ContextActionApplyBuff{
                                            m_Buff = BlueprintTool.Get<BlueprintBuff>("6fcdf014694b2b542a867763b4369cb3").ToReference<BlueprintBuffReference>(),
                                            Permanent = true
                                        },
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintFeature>("d45a818a74b842f3912adc22419b2760").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("621c0d208a6e4ef4b3e2c0e50421082a").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        }
                                    ]
                                },
                                CountValue = new ContextDiceValue{
                                    BonusValue = new ContextValue
                                    {
                                        Value = 2,
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.ProjectilesCount
                                    },
                                    DiceCountValue = new ContextValue
                                    {
                                        Value = 1
                                    },
                                    DiceType = DiceType.D4
                                },
                                DurationValue = new ContextDurationValue{
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.DamageDice
                                    },
                                    DiceCountValue = 0,
                                    DiceType = DiceType.Zero,
                                    Rate = DurationRate.TenMinutes
                                },
                                m_Blueprint = BlueprintTool.Get<BlueprintUnit>("53e228ba7fe18104c93dc4b7294a1b30").ToReference<BlueprintUnitReference>(),
                                m_SummonPool = BlueprintTool.Get<BlueprintSummonPool>("d94c93e7240f10e41ae41db4c83d1cbe").ToReference<BlueprintSummonPoolReference>()
                            }
                        ]
                    }
                )
                .Configure();
            //操纵亡者特征
            BlueprintFeature AnimateDeadLichFeature =
                FeatureConfigurator.New("AnimateDeadLichFeature", "0DFBE4A1-294C-482A-9DB4-6880AB628183")
                .SetDisplayName("AnimateDeadLichFeature.Name")
                .SetDescription("AnimateDeadLichFeature.Description")
                .AddFacts([
                    AnimateDeadLichAbility,
                    AnimateDeadLichAbilityResourceFeature
                ])
                .Configure();
            //唤起死灵资源
            BlueprintAbilityResource CreateUndeadBaseLichAbilityResource =
                AbilityResourceConfigurator.New("CreateUndeadBaseLichAbilityResource", "A3163976-2311-4BFB-A0E0-EC67B15526CB")
                .SetMax(1)
                .SetMin(0)
                .SetUseMax(false)
                .SetMaxAmount(
                    AnimateDeadAmount
                )
                .Configure();
            //唤起死灵资源特征
            BlueprintFeature CreateUndeadBaseLichAbilityResourceFeature =
                FeatureConfigurator.New("CreateUndeadBaseLichAbilityResourceFeature", "516D890F-4184-4A00-AAE6-DE56D794F49C")
                .AddAbilityResources(
                    resource: AnimateDeadLichAbilityResource,
                    restoreAmount: true
                )
                .SetHideInUI()
                .Configure();
            //唤起守护者盔甲
            BlueprintAbility CreateUndeadLivingArmorLichAbility =
                AbilityConfigurator.New("CreateUndeadLivingArmorLichAbility", "4DE01D81-CCD1-4151-87E0-0044F558E8B5")
                .CopyFrom(
                    blueprint: BlueprintTool.Get<BlueprintAbility>("43a1ea314c59c4a4eb2c193a1e17b805"),
                    componentTypes: [
                        typeof(ContextRankConfig),
                        typeof(SpellComponent),
                        typeof(SpellDescriptorComponent),
                        typeof(CraftInfoComponent)
                    ]
                )
                .SetType(AbilityType.SpellLike)
                .AddContextRankConfig(new ContextRankConfig
                {
                    m_Type = AbilityRankType.DamageDice,
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_Progression = ContextRankProgression.AsIs,
                    m_StepLevel = 0
                })
                .AddAbilityResourceLogic(
                    amount: 1,
                    isSpendResource: true,
                    requiredResource: CreateUndeadBaseLichAbilityResource
                )
                .AddAbilityEffectRunAction(
                    actions: new ActionList
                    {
                        Actions = [
                            new ContextActionSpawnMonster{
                                AfterSpawn = new ActionList{
                                    Actions = [
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintBuff>("406711ebdd8f4f419e95c9b4778b5927").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("169d03bbccdbdc542ae1a57d83673d80").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        },
                                        new ContextActionApplyBuff{
                                            m_Buff = BlueprintTool.Get<BlueprintBuff>("6fcdf014694b2b542a867763b4369cb3").ToReference<BlueprintBuffReference>(),
                                            Permanent = true
                                        },
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintFeature>("d45a818a74b842f3912adc22419b2760").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("621c0d208a6e4ef4b3e2c0e50421082a").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        }
                                    ]
                                },
                                CountValue = new ContextDiceValue{
                                    BonusValue = new ContextValue
                                    {
                                        Value = 1,
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.ProjectilesCount
                                    },
                                    DiceCountValue = new ContextValue
                                    {
                                        Value = 0
                                    },
                                    DiceType = DiceType.Zero
                                },
                                DurationValue = new ContextDurationValue{
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.DamageDice
                                    },
                                    DiceCountValue = 0,
                                    DiceType = DiceType.Zero,
                                    Rate = DurationRate.TenMinutes
                                },
                                m_Blueprint = BlueprintTool.Get<BlueprintUnit>("41338e460cea53742842f41a89cbb2b3").ToReference<BlueprintUnitReference>(),
                                m_SummonPool = BlueprintTool.Get<BlueprintSummonPool>("d94c93e7240f10e41ae41db4c83d1cbe").ToReference<BlueprintSummonPoolReference>()
                            }
                        ]
                    }
                )
                .Configure();
            //唤起坟墓骑士
            BlueprintAbility CreateUndeadGraveknightLichAbility =
                AbilityConfigurator.New("CreateUndeadGraveknightLichAbility", "ECBD827E-7762-4C9D-9395-72D617EE1BE7")
                .CopyFrom(
                    blueprint: BlueprintTool.Get<BlueprintAbility>("9b75cb3bd3108a24c81329a3734f2248"),
                    componentTypes: [
                        typeof(ContextRankConfig),
                        typeof(SpellComponent),
                        typeof(SpellDescriptorComponent),
                        typeof(CraftInfoComponent)
                    ]
                )
                .SetType(AbilityType.SpellLike)
                .AddContextRankConfig(new ContextRankConfig
                {
                    m_Type = AbilityRankType.DamageDice,
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_Progression = ContextRankProgression.AsIs,
                    m_StepLevel = 0
                })
                .AddAbilityResourceLogic(
                    amount: 1,
                    isSpendResource: true,
                    requiredResource: CreateUndeadBaseLichAbilityResource
                )
                .AddAbilityEffectRunAction(
                    actions: new ActionList
                    {
                        Actions = [
                            new ContextActionSpawnMonster{
                                AfterSpawn = new ActionList{
                                    Actions = [
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintBuff>("406711ebdd8f4f419e95c9b4778b5927").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("169d03bbccdbdc542ae1a57d83673d80").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        },
                                        new ContextActionApplyBuff{
                                            m_Buff = BlueprintTool.Get<BlueprintBuff>("6fcdf014694b2b542a867763b4369cb3").ToReference<BlueprintBuffReference>(),
                                            Permanent = true
                                        },
                                        new Conditional{
                                            ConditionsChecker = new ConditionsChecker{
                                                Conditions = [
                                                    new ContextConditionCasterHasFact{
                                                        m_Fact = BlueprintTool.Get<BlueprintFeature>("d45a818a74b842f3912adc22419b2760").ToReference<BlueprintUnitFactReference>(),
                                                        Not = false
                                                    }
                                                ]
                                            },
                                            IfTrue = new ActionList{
                                                Actions = [
                                                    new ContextActionApplyBuff{
                                                        m_Buff = BlueprintTool.Get<BlueprintBuff>("621c0d208a6e4ef4b3e2c0e50421082a").ToReference<BlueprintBuffReference>(),
                                                        Permanent = true
                                                    }
                                                ]
                                            },
                                            IfFalse = new ActionList{
                                                Actions = []
                                            }
                                        }
                                    ]
                                },
                                CountValue = new ContextDiceValue{
                                    BonusValue = new ContextValue
                                    {
                                        Value = 1,
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.ProjectilesCount
                                    },
                                    DiceCountValue = new ContextValue
                                    {
                                        Value = 0
                                    },
                                    DiceType = DiceType.Zero
                                },
                                DurationValue = new ContextDurationValue{
                                    BonusValue = new ContextValue
                                    {
                                        ValueType = ContextValueType.Rank,
                                        ValueRank = AbilityRankType.DamageDice
                                    },
                                    DiceCountValue = 0,
                                    DiceType = DiceType.Zero,
                                    Rate = DurationRate.TenMinutes
                                },
                                m_Blueprint = BlueprintTool.Get<BlueprintUnit>("7237a32613fe55e479d1141682f2bbd4").ToReference<BlueprintUnitReference>(),
                                m_SummonPool = BlueprintTool.Get<BlueprintSummonPool>("d94c93e7240f10e41ae41db4c83d1cbe").ToReference<BlueprintSummonPoolReference>()
                            }
                        ]
                    }
                )
                .Configure();
            //唤起死灵
            BlueprintAbility CreateUndeadBaseLichAbility =
                AbilityConfigurator.New("CreateUndeadBaseLichAbility", "C0E5AEB8-75EC-419C-9D06-2E2FC7449981")
                .CopyFrom(
                    blueprint: BlueprintTool.Get<BlueprintAbility>("76a11b460be25e44ca85904d6806e5a3"),
                    componentTypes: [
                        typeof(SpellComponent),
                        typeof(SpellDescriptorComponent),
                        typeof(RecommendationNoFeatFromGroup)
                    ]
                )
                .AddAbilityVariants([
                    CreateUndeadLivingArmorLichAbility,
                    CreateUndeadGraveknightLichAbility
                ])
                .Configure();
            //唤起死灵特征
            BlueprintFeature CreateUndeadBaseLichFeature =
                FeatureConfigurator.New("CreateUndeadBaseLichFeature", "BE9FF5CE-CCF9-4084-94A5-6E88DC950E49")
                .SetDisplayName("CreateUndeadBaseLichFeature.Name")
                .SetDescription("CreateUndeadBaseLichFeature.Description")
                .AddFacts([
                    CreateUndeadBaseLichAbility,
                    CreateUndeadBaseLichAbilityResourceFeature
                ])
                .Configure();
            //无尽死尸公共buff
            BlueprintBuff EndlessDeadLichSummonBuff =
                BuffConfigurator.New("EndlessDeadLichSummonBuff", "71B3211A-03A2-4E75-8988-F57FB42ADEDB")
                .SetFlags(BlueprintBuff.Flags.HiddenInUi)
                .AddTemporaryFeat(BlueprintTool.Get<BlueprintFeature>("d09b20029e9abfe4480b356c92095623"))
                .AddTemporaryFeat(BlueprintTool.Get<BlueprintFeature>("86669ce8759f9d7478565db69b8c19ad"))
                .Configure();
            //无尽死尸团队专长buff
            var EndlessDeadLichBuffActionList = new List<GameAction>
            {
                //公共
                new ContextActionApplyBuff
                {
                    m_Buff = EndlessDeadLichSummonBuff.ToReference<BlueprintBuffReference>(),
                    Permanent = true
                }
            };
            //无尽死尸团队专长选项列表
            var EndlessDeadLichPregrossionList = new List<BlueprintProgression>();
            var sourceSelection = BlueprintTool.Get<BlueprintFeatureSelection>("d87e2f6a9278ac04caeb0f93eff95fcb");
            var sourceFeatures = sourceSelection.AllFeatures.ToList();
            //无尽死亡团队专长
            foreach (var feat in sourceFeatures)
            {
                string CheckName = "EndlessDeadCheck" + feat.name;
                using var Checkmd5 = MD5.Create();
                byte[] Checkhash = Checkmd5.ComputeHash(Encoding.UTF8.GetBytes(CheckName));
                string CheckGUID = new Guid(Checkhash).ToString();
                string SummonBuffName = "EndlessDeadSummonBuff" + feat.name;
                using var SummonBuffmd5 = MD5.Create();
                byte[] SummonBuffhash = SummonBuffmd5.ComputeHash(Encoding.UTF8.GetBytes(SummonBuffName));
                string SummonBuffGUID = new Guid(SummonBuffhash).ToString();
                string ProgressionName = "EndlessDeadProgression" + feat.name;
                using var Progressionmd5 = MD5.Create();
                byte[] Progressionhash = Progressionmd5.ComputeHash(Encoding.UTF8.GetBytes(ProgressionName));
                string ProgressionGUID = new Guid(Progressionhash).ToString();
                //团队专长buff
                BlueprintFeature CheckFeature =
                    FeatureConfigurator.New(CheckName, CheckGUID)
                    .SetHideInUI()
                    .Configure();
                BlueprintBuff SummonBuff =
                    BuffConfigurator.New(SummonBuffName, SummonBuffGUID)
                    .SetFlags(BlueprintBuff.Flags.HiddenInUi)
                    .AddTemporaryFeat(feat)
                    .Configure();
                EndlessDeadLichBuffActionList.Add(new Conditional
                {
                    ConditionsChecker = new ConditionsChecker
                    {
                        Conditions = [new ContextConditionCasterHasFact {
                            m_Fact = CheckFeature.ToReference<BlueprintUnitFactReference>()
                        }]
                    },
                    IfTrue = new ActionList
                    {
                        Actions = [
                            new ContextActionApplyBuff{
                                m_Buff = SummonBuff.ToReference<BlueprintBuffReference>(),
                                Permanent = true,
                                
                            }
                        ]
                    },
                    IfFalse = new ActionList
                    {
                        Actions = []
                    }
                });
                //团队专长选项
                BlueprintProgression Progression =
                ProgressionConfigurator.New(ProgressionName, ProgressionGUID)
                .SetDisplayName("EndlessDead" + feat.NameForAcronym + "LichProgression.Name")
                .SetDescription("EndlessDead" + feat.NameForAcronym + "LichProgression.Description")
                .ClearGroups()
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .SetGiveFeaturesForPreviousLevels(true)
                .SetIsClassFeature(true)
                .AddToLevelEntry(
                    level: 1,
                    features: [
                        CheckFeature,
                        AnimateDeadLesserLichFeature
                    ])
                .AddToLevelEntry(
                    level: 2,
                    features: [
                        AnimateDeadLichFeature
                    ])
                .AddToLevelEntry(
                    level: 3,
                    features: [
                        CreateUndeadBaseLichFeature
                    ])
                .Configure();
                EndlessDeadLichPregrossionList.Add(Progression);
            }
            //无尽死尸范围效果
            BlueprintAbilityAreaEffect EndlessDeadLichSummonAreaEffect =
                AbilityAreaEffectConfigurator.New("EndlessDeadLichSummonAreaEffect", "96D80CB3-72E6-4464-A179-08909B637CA8")
                .SetAggroEnemies(true)
                .SetTargetType(BlueprintAbilityAreaEffect.TargetType.Ally)
                .SetShape(AreaEffectShape.Cylinder)
                .SetSize(new Kingmaker.Utility.Feet
                {
                    m_Value = 50
                })
                .AddAbilityAreaEffectRunAction(
                    unitEnter: new ActionList
                    {
                        Actions = [.. EndlessDeadLichBuffActionList]
                    })
                .Configure();
            //无尽死尸范围Buff
            BlueprintBuff EndlessDeadLichSummonAreaBuff =
                BuffConfigurator.New("EndlessDeadLichSummonAreaBuff", "05DA4D27-9A4D-4022-977A-60083141EDDE")
                .SetDisplayName("EndlessDeadLichSummonAreaBuff.Name")
                .SetDescription("EndlessDeadLichSummonAreaBuff.Description")
                .SetIcon(BlueprintTool.Get<BlueprintAbility>("24067ba8e0e69a14e83ff397826f6c6d").Icon)
                .AddAreaEffect(EndlessDeadLichSummonAreaEffect)
                .Configure();
            //无尽死尸范围特征
            BlueprintFeature EndlessDeadLichSummonAreaFeature =
                FeatureConfigurator.New("EndlessDeadLichSummonAreaFeature", "88B5CA50-B8DB-4E95-AD20-1D22E5AF8561")
                .AddFacts([
                    EndlessDeadLichSummonAreaBuff
                ])
                .SetHideInUI()
                .Configure();
            //团队专长选项加入范围特征
            foreach (var progression in EndlessDeadLichPregrossionList)
            {
                ProgressionConfigurator.For(progression)
                    .AddToLevelEntry(
                        level: 1,
                        features: [EndlessDeadLichSummonAreaFeature]
                    )
                    .Configure();
            }
            //无尽死亡选项列表
            BlueprintFeatureSelection EndlessDeadLichFeatureSelection =
                FeatureSelectionConfigurator.New("EndlessDeadLichFeatureSelection", "12FDB7FF-33EB-44C6-A2CE-EB7DAD924BE1")
                .SetIcon(BlueprintTool.Get<BlueprintAbility>("24067ba8e0e69a14e83ff397826f6c6d").Icon)
                .SetDisplayName("EndlessDeadLichFeature.Name")
                .SetDescription("EndlessDeadLichFeature.Description")
                .AddToAllFeatures([.. EndlessDeadLichPregrossionList])
                .Configure();
            FeatureSelectionConfigurator.For("1f646b820a37d3d4a8ab116a24ee0022")
                .AddToAllFeatures([
                    EndlessDeadLichFeatureSelection
                ])
                .Configure();
            //死亡领主加成
            FeatureConfigurator.For("b4153b422d02d4f48b3f8f0ceb6a10eb")
                .AddContextRankConfig(
                component: new ContextRankConfig
                {
                    m_BaseValueType = ContextRankBaseValueType.MythicLevel,
                    m_Progression = ContextRankProgression.Div2PlusStep,
                    m_StepLevel = 1
                })
                .AddContextStatBonus(
                stat: StatType.Strength,
                value: new ContextValue
                {
                    ValueType = ContextValueType.Rank,
                    ValueRank = AbilityRankType.Default
                })
                .AddContextStatBonus(
                stat: StatType.Dexterity,
                value: new ContextValue
                {
                    ValueType = ContextValueType.Rank,
                    ValueRank = AbilityRankType.Default
                })
                .AddContextStatBonus(
                stat: StatType.Intelligence,
                value: new ContextValue
                {
                    ValueType = ContextValueType.Rank,
                    ValueRank = AbilityRankType.Default
                })
                .AddContextStatBonus(
                stat: StatType.Wisdom,
                value: new ContextValue
                {
                    ValueType = ContextValueType.Rank,
                    ValueRank = AbilityRankType.Default
                })
                .AddContextStatBonus(
                stat: StatType.Charisma,
                value: new ContextValue
                {
                    ValueType = ContextValueType.Rank,
                    ValueRank = AbilityRankType.Default
                })
                .AddOutgoingPhysicalDamageProperty(
                alignment: DamageAlignment.Good | DamageAlignment.Evil | DamageAlignment.Chaotic | DamageAlignment.Lawful,
                form: PhysicalDamageForm.Bludgeoning | PhysicalDamageForm.Piercing | PhysicalDamageForm.Slashing,
                material: PhysicalDamageMaterial.ColdIron | PhysicalDamageMaterial.Silver | PhysicalDamageMaterial.Adamantite,
                reality: DamageRealityType.Ghost)
                .Configure();
            //5级增加选择领域
            BlueprintProgression DeathDomainLichProgression =
                ProgressionConfigurator.New("DeathDomainLichProgression", "79D8BB07-1339-4F7C-9153-7EBEADEBD1C6")
                .CopyFrom(BlueprintTool.Get<BlueprintProgression>("710d8c959e7036448b473ffa613cdeba"))
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .ClearUIGroups()
                .RemoveLevelEntry(8)
                .AddToLevelEntry(
                    level: 6,
                    features: [BlueprintTool.Get<BlueprintFeature>("b0acce833384b9b428f32517163c9117")])
                .Configure();
            BlueprintProgression EvilDomainLichProgression =
                ProgressionConfigurator.New("EvilDomainLichProgression", "6BF3B598-CAEA-46DE-BE0F-29000D4000E2")
                .CopyFrom(BlueprintTool.Get<BlueprintProgression>("a8936d29b6051a1418682da1878b644e"))
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .ClearUIGroups()
                .RemoveLevelEntry(8)
                .AddToLevelEntry(
                    level: 6,
                    features: [BlueprintTool.Get<BlueprintFeature>("3784df3083cb6404fbce7a585be24bcf")])
                .Configure();
            BlueprintProgression StrengthDomainLichProgression =
                ProgressionConfigurator.New("StrengthDomainLichProgression", "8F1D45F0-EFD2-4601-8844-63A5D73F3657")
                .CopyFrom(BlueprintTool.Get<BlueprintProgression>("07854f99c8d029b4cbfdf6ae6c7bc452"))
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .ClearUIGroups()
                .RemoveLevelEntry(8)
                .AddToLevelEntry(
                    level: 6,
                    features: [BlueprintTool.Get<BlueprintFeature>("3298fd30e221ef74189a06acbf376d29")])
                .Configure();
            BlueprintProgression UndeadSubdomainLichProgression =
                ProgressionConfigurator.New("UndeadSubdomainLichProgression", "1723ABE0-39A9-442B-8BE9-046FA605117A")
                .CopyFrom(BlueprintTool.Get<BlueprintProgression>("4f0332ac85174cdcb47e2d866a7948c3"))
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .ClearUIGroups()
                .RemoveLevelEntry(8)
                .AddToLevelEntry(
                    level: 6,
                    features: [BlueprintTool.Get<BlueprintFeature>("b0acce833384b9b428f32517163c9117")])
                .Configure();
            BlueprintProgression WarDomainLichProgression =
                ProgressionConfigurator.New("WarDomainLichProgression", "4498CC73-AAA1-47F3-8F15-BC1B3681B6F2")
                .CopyFrom(BlueprintTool.Get<BlueprintProgression>("8d454cbb7f25070419a1c8eaf89b5be5"))
                .SetClasses([
                    BlueprintTool.Get<BlueprintCharacterClass>("5d501618a28bdc24c80007a5c937dcb7")
                ])
                .ClearUIGroups()
                .RemoveLevelEntry(8)
                .AddToLevelEntry(
                    level: 6,
                    features: [BlueprintTool.Get<BlueprintFeatureSelection>("79c6421dbdb028c4fa0c31b8eea95f16")])
                .Configure();
            BlueprintFeatureSelection LichDisasterDomainSelection =
                FeatureSelectionConfigurator.New("LichDisasterDomainSelection", "1BCB51CB-513F-4BEF-A0BE-49F04044D271")
                .AddToAllFeatures([
                    DeathDomainLichProgression,
                    EvilDomainLichProgression,
                    StrengthDomainLichProgression,
                    UndeadSubdomainLichProgression,
                    WarDomainLichProgression
                ])
                .SetDisplayName("LichDisasterDomainSelection.Name")
                .SetDescription("LichDisasterDomainSelection.Description")
                .Configure();
            ProgressionConfigurator.For("ccec4e01b85bf5d46a3c3717471ba639")
                .AddToLevelEntry(
                level: 3,
                features: [LichDisasterDomainSelection])
                .Configure();

            //骷髅升级选项
            BlueprintFeatureSelection LichSkeletalUpgradeSelection = BlueprintTool.Get<BlueprintFeatureSelection>("a434dddab8026e947bc16eb36d18a783");
            ProgressionConfigurator.For("ccec4e01b85bf5d46a3c3717471ba639")
                .AddToLevelEntry(
                level: 4,
                features: [LichSkeletalUpgradeSelection])
                .Configure();
            ConfigureSkeletalChampionBonuses();

            //神话十骷髅属性加值
            BlueprintFeature SkeletalBonusFeature =
                FeatureConfigurator.New("SkeletalBonusFeature", "08601EB7-5D58-4888-853C-1272534824AA")
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Strength,
                    value: 2
                )
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Dexterity,
                    value: 2
                )
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Constitution,
                    value: 2
                )
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Intelligence,
                    value: 2
                )
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Wisdom,
                    value: 2
                )
                .AddStatBonus(
                    descriptor: ModifierDescriptor.Inherent,
                    stat: StatType.Charisma,
                    value: 2
                )
                .Configure();
            BlueprintFeature LichSkeletalBonusFeature =
                FeatureConfigurator.New("LichSkeletalBonusFeature", "4E77652D-4A42-4B16-873C-C40F282239DE")
                .AddFeatureToPet(
                    feature: SkeletalBonusFeature,
                    petType: PetType.MythicSkeletalChampion
                )
                .Configure();
            //骷髅增加神话能力
            //生成新的神话能力列表，实际效果改为给骷髅添加神话能力
            //奇迹领域列表
            var LichSkeletalProgressionList = new List<Blueprint<BlueprintFeatureReference>>();
            foreach (var feat in BlueprintTool.Get<BlueprintFeatureSelection>("213a8480d22206b45acbfa0619ca5aaf").AllFeatures)
            {
                string NewName = "LichSkeletal" + feat.name;
                using var md5 = MD5.Create();
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(NewName));
                string NewGUID = new Guid(hash).ToString();
                if (feat.GetType() == typeof(BlueprintProgression))
                {
                    BlueprintProgression NewProgression =
                        ProgressionConfigurator.New(NewName, NewGUID)
                        .CopyFrom(feat)
                        .ClearGroups()
                        .AddFeatureToPet(
                            feature: feat,
                            petType: PetType.MythicSkeletalChampion
                        )
                        .SetHideInUI()
                        .Configure();
                    LichSkeletalProgressionList.Add(NewProgression.ToReference<BlueprintFeatureReference>());
                }
            }
            //奇迹领域神话能力列表
            BlueprintFeatureSelection LichSkeletalExtraDomainMythicFeatureSelection =
                FeatureSelectionConfigurator.New("LichSkeletalExtraDomainMythicFeatureSelection", "6C5172E7-DD2C-4084-8731-AD51EB45C12B")
                .CopyFrom(BlueprintTool.Get<BlueprintFeatureSelection>("213a8480d22206b45acbfa0619ca5aaf"))
                .AddToAllFeatures([.. LichSkeletalProgressionList])
                .Configure();
            //骷髅神话能力列表
            BlueprintFeatureSelection LichSkeletalMythicAbilitySelection =
                FeatureSelectionConfigurator.New("LichSkeletalMythicAbilitySelection", "B962FBB3-693E-4D76-907F-F5663EC14E57")
                .AddToAllFeatures([
                    LichSkeletalExtraDomainMythicFeatureSelection
                ])
                .Configure();
            foreach (var feat in BlueprintTool.Get<BlueprintFeatureSelection>("ba0e5a900b775be4a99702f1ed08914d").AllFeatures)
            {
                string NewName = "LichSkeletal" + feat.name;
                using var md5 = MD5.Create();
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(NewName));
                string NewGUID = new Guid(hash).ToString();
                if (feat.GetType() == typeof(BlueprintFeature) && feat.GetComponent<PrerequisiteFeature>() == null)
                {
                    BlueprintFeature NewFeature =
                        FeatureConfigurator.New(NewName, NewGUID)
                        .CopyFrom(BlueprintTool.Get<BlueprintFeature>(feat.AssetGuid.ToString()))
                        .ClearGroups()
                        .AddFeatureToPet(
                            feature: feat,
                            petType: PetType.MythicSkeletalChampion
                        )
                        .SetHideInUI()
                        .AddToFeatureSelection(LichSkeletalMythicAbilitySelection)
                        .Configure();
                }
            }
            //骷髅盔甲专攻神话专长
            BlueprintFeatureSelection LichSkeletalArmorFocusMythicFeatureSelection =
                FeatureSelectionConfigurator.New("LichSkeletalArmorFocusMythicFeatureSelection", "83ABFDA0-5CEC-461A-9CA0-F50CB12BB2F4")
                .Configure();
            foreach (var feat in BlueprintTool.Get<BlueprintFeatureSelection>("068f833e8aea4cd58df003543e11b207").AllFeatures)
            {
                string NewName = "LichSkeletal" + feat.name;
                using var md5 = MD5.Create();
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(NewName));
                string NewGUID = new Guid(hash).ToString();
                if (feat.GetType() == typeof(BlueprintFeature))
                {
                    BlueprintFeature NewFeature =
                        FeatureConfigurator.New(NewName, NewGUID)
                        .CopyFrom(BlueprintTool.Get<BlueprintFeature>(feat.AssetGuid.ToString()))
                        .ClearGroups()
                        .AddFeatureToPet(
                            feature: feat,
                            petType: PetType.MythicSkeletalChampion
                        )
                        .SetHideInUI()
                        .AddToFeatureSelection(LichSkeletalArmorFocusMythicFeatureSelection)
                        .Configure();
                }
            }
            //生成新的神话专长列表，实际效果改为给骷髅添加专长
            BlueprintFeatureSelection LichSkeletalMythicFeatureSelection =
                FeatureSelectionConfigurator.New("LichSkeletalMythicFeatureSelection", "C778F1B1-7C23-4EF2-8BF7-DEAD346C2943")
                .AddToAllFeatures(LichSkeletalArmorFocusMythicFeatureSelection)
                .Configure();
            foreach (var feat in BlueprintTool.Get<BlueprintFeatureSelection>("9ee0f6745f555484299b0a1563b99d81").AllFeatures)
            {
                string NewName = "LichSkeletal" + feat.name;
                using var md5 = MD5.Create();
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(NewName));
                string NewGUID = new Guid(hash).ToString();
                if (feat.GetType() == typeof(BlueprintFeature))
                {
                    BlueprintFeature NewFeature =
                        FeatureConfigurator.New(NewName, NewGUID)
                        .CopyFrom(BlueprintTool.Get<BlueprintFeature>(feat.AssetGuid.ToString()))
                        .ClearGroups()
                        .AddFeatureToPet(
                            feature: feat,
                            petType: PetType.MythicSkeletalChampion
                        )
                        .SetHideInUI()
                        .AddToFeatureSelection(LichSkeletalMythicFeatureSelection)
                        .Configure();
                }
            }

            ProgressionConfigurator.For("ccec4e01b85bf5d46a3c3717471ba639")
                .AddToLevelEntry(
                level: 2,
                features: [LichSkeletalMythicAbilitySelection])
                .AddToLevelEntry(
                level: 4,
                features: [LichSkeletalMythicFeatureSelection])
                .AddToLevelEntry(
                level: 6,
                features: [LichSkeletalMythicAbilitySelection])
                .AddToLevelEntry(
                level: 8,
                features: [LichSkeletalMythicFeatureSelection])
                .Configure();
        }
        private static void ConfigureSkeletalChampionBonuses()
        {
            AddSkeletalChampionBonuses("d4583662450245446ae3a56e07232e6f",
                "SkeletalAssassinInherentBonuses", "8939e8f6-08ff-4266-a8cf-607a92e3fd71",
                (StatType.Dexterity, 4));

            AddSkeletalChampionBonuses("f984e621943c532478d9df0e79c49a78",
                "SkeletalExecutionerInherentBonuses", "651b8b65-4cd1-4e50-b9ad-385e6a04cb6f",
                (StatType.Strength, 4));

            AddSkeletalChampionBonuses("048456cce79943f4c9c9eec1aa5ce9a0",
                "SkeletalVanguardInherentBonuses", "6f46922f-24f2-4a95-80ba-5666961726db",
                (StatType.AC, 4));

            AddSkeletalChampionBonuses("0cebe3b375b6397438909ac9752d9792",
                "SkeletalMarksmanInherentBonuses", "110d24c1-e113-4eee-9dc2-09d9a85b21f0",
                (StatType.Strength, 2), (StatType.Dexterity, 2));

            AddSkeletalChampionBonuses("0bc53f33005d08146b916b1c400998d6",
                "SkeletalBardInherentBonuses", "fcdb4169-d47e-457a-bae8-1f5db75c2a60",
                (StatType.Charisma, 6));

            AddSkeletalChampionBonuses("f9f5e55cbf4026b47a5f622e3f06fb5f",
                "SkeletalInquisitorInherentBonuses", "1d190096-2420-4d96-a69d-7a2ca0703f9e",
                (StatType.Strength, 2), (StatType.Wisdom, 4));

            AddSkeletalChampionBonuses("b398a2ac41ea6c94683efd968b928595",
                "SkeletalFighterInherentBonuses", "91be795a-b046-4b5b-91ef-bcae4e7bcf16",
                (StatType.Strength, 2), (StatType.Dexterity, 2), (StatType.Charisma, 2));

            AddSkeletalChampionBonuses("4033008a4c7fc814aad708e80cf50c37",
                "SkeletalClericInherentBonuses", "d5cc2b51-daf0-48dd-9143-9071d74eee32",
                (StatType.Wisdom, 6));

            AddSkeletalChampionBonuses("e2ae828e848a30d4d9471a0dd393435e",
                "SkeletalBarbarianInherentBonuses", "4b579996-28f4-4109-abd4-34887d47f4c1",
                (StatType.Strength, 4), (StatType.Charisma, 2));

            AddSkeletalChampionBonuses("1192b090d635b74448eceb313435d437",
                "SkeletalMagusInherentBonuses", "6b3234ef-c691-4a22-9dd4-2928992bf557",
                (StatType.Strength, 2), (StatType.Intelligence, 4));
        }

        private static void AddSkeletalChampionBonuses(
            string selectionGuid, string featureName, string featureGuid,
            params (StatType Stat, int Value)[] bonuses)
        {
            var bonusFeature = FeatureConfigurator.New(featureName, featureGuid)
                .SetHideInUI();
            foreach (var (stat, value) in bonuses)
            {
                bonusFeature.AddStatBonus(descriptor: ModifierDescriptor.Inherent, stat: stat, value: value);
            }

            FeatureConfigurator.For(selectionGuid)
                .AddFeatureToPet(feature: bonusFeature.Configure(), petType: PetType.MythicSkeletalChampion)
                .Configure();
        }
    }
}
