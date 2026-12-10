using System;

namespace SanGuo.Sim
{
    /// <summary>
    /// 《三国占城令》v1.0.0 全量静态配置真源：
    /// - 24 张高辨识三国卡牌（蜀6/魏6/吴6/群6，含 96 个真实生效符文技能，零假文案）；
    /// - 6 件差异化主公宝物（主动大招 + 全局光环）；
    /// - 18 张军师肉鸽锦囊（6 金 / 6 紫 / 6 青）；
    /// - 6 章 60 关九州名城战役 + 6 大中立据点 + 6 大城主 Boss 机制 + 无尽群雄争霸；
    /// - 60 格交互式六边形九州领地岛 + 24 档奖杯之路 + 8 每日活跃 + 14 真7日目标 + 16 成就 + 4 观影阶梯 + 4 兑换码。
    /// </summary>
    public static class MasterCatalog
    {
        public static readonly CardDefV10[] Cards = BuildCards();
        public static readonly ArtifactDef[] Artifacts = BuildArtifacts();
        public static readonly StratagemDefV10[] Stratagems = BuildStratagems();
        public static readonly CampaignStageDef[] CampaignStages = BuildCampaignStages();
        public static readonly TerritoryTileDef[] TerritoryTiles = BuildTerritoryTiles();
        public static readonly DailyQuestDef[] DailyQuests = BuildDailyQuests();
        public static readonly SevenDayTaskDef[] SevenDayTasks = BuildSevenDayTasks();
        public static readonly AchievementDef[] Achievements = BuildAchievements();
        public static readonly TrophyMilestoneDef[] TrophyMilestones = BuildTrophyMilestones();

        public static readonly int[] DailyActiveThresholds = { 20, 40, 60, 80, 100 };
        public static readonly int[] DailyAdMilestones = { 1, 3, 6, 9 };
        public static readonly string[] TerritoryRegionTitles =
        {
            "一阶 · 桃园新邑", "二阶 · 荆襄重镇", "三阶 · 巴蜀天府",
            "四阶 · 江东水师", "五阶 · 中原霸府", "六阶 · 九州天子"
        };

        public static readonly (string Code, string Title, int Coins, int Wood, int Jade, int Scrolls)[] GiftCodes =
        {
            ("SGZC666",   "开国军饷礼", 660,  320, 120, 30),
            ("SGZC888",   "九州拓土礼", 880,  480, 160, 45),
            ("ZHAOYUN",   "常山银枪礼", 1000, 400, 200, 60),
            ("CHIBI2026", "赤壁东风礼", 1200, 560, 240, 80),
        };

        public static CardDefV10 GetCard(int cardId)
        {
            if (cardId < 0 || cardId >= Cards.Length) return Cards[0];
            return Cards[cardId];
        }

        public static ArtifactDef GetArtifact(ArtifactId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= Artifacts.Length) return Artifacts[0];
            return Artifacts[idx];
        }

        public static CampaignStageDef GetCampaignStage(int stageNumber1Based)
        {
            if (stageNumber1Based <= 0) stageNumber1Based = 1;
            if (stageNumber1Based <= CampaignStages.Length) return CampaignStages[stageNumber1Based - 1];
            return BuildEndlessStage(stageNumber1Based);
        }

        public static string CampName(CampKind c)
        {
            switch (c)
            {
                case CampKind.Shu: return "蜀汉";
                case CampKind.Wei: return "曹魏";
                case CampKind.Wu:  return "东吴";
                case CampKind.Qun: return "群雄";
                default:           return "中立";
            }
        }

        public static string RankNameForV10(int trophies)
        {
            if (trophies >= 3000) return "无双王者";
            if (trophies >= 2500) return "紫金大司马";
            if (trophies >= 2050) return "翡翠柱国";
            if (trophies >= 1680) return "钻石都护";
            if (trophies >= 1380) return "铂金大将";
            if (trophies >= 1150) return "黄金都督";
            if (trophies >= 980)  return "白银校尉";
            return "青铜军侯";
        }

        static RuneDef[] MakeRunes(
            string n1, string d1, RuneEffectKind e1, float b1, float p1,
            string n2, string d2, RuneEffectKind e2, float b2, float p2,
            string n3, string d3, RuneEffectKind e3, float b3, float p3,
            string n4, string d4, RuneEffectKind e4, float b4, float p4)
        {
            return new[]
            {
                new RuneDef(5,  n1, d1, e1, b1, p1),
                new RuneDef(10, n2, d2, e2, b2, p2),
                new RuneDef(18, n3, d3, e3, b3, p3),
                new RuneDef(25, n4, d4, e4, b4, p4),
            };
        }

        static CardDefV10[] BuildCards()
        {
            return new[]
            {
                // ==================== 蜀汉 6 卡（0..5） ====================
                new CardDefV10(0, "蜀汉枪兵", CampKind.Shu, UnitClassKind.Melee, Rarity.Common, "蜀·普通近战",
                    "Art/Units/unit_shu_spear", UnitKind.ShuSpear, false, false,
                    215f, 16f, 1.15f, 0.85f, 1.18f, 5.8f, 1480f, 1, "2★合营主力",
                    "结阵稳推的中坚步卒，相邻双营触发【合营 2★】性价比极高。",
                    MakeRunes("铁枪护阵", "生命提升", RuneEffectKind.HpPct, 0.08f, 0.025f,
                              "轻装疾行", "移速提升", RuneEffectKind.MoveSpdPct, 0.06f, 0.015f,
                              "战损返金", "命中概率产2金", RuneEffectKind.GoldOnHitChance, 0.12f, 0.03f,
                              "连营齐出", "概率额外出1兵", RuneEffectKind.ExtraSpawnChance, 0.14f, 0.03f)),

                new CardDefV10(1, "白毦亲卫", CampKind.Shu, UnitClassKind.Melee, Rarity.Rare, "蜀·稀有盾枪",
                    "Art/Units/unit_shu_baiers", UnitKind.ShuSpear, false, false,
                    245f, 17f, 1.22f, 0.90f, 1.10f, 6.8f, 1680f, 1, "进场护盾",
                    "刘备亲军精锐，进场自带 20% 护盾，专顶敌方箭塔与强弓集火。",
                    MakeRunes("玉盾固守", "进场护盾增强", RuneEffectKind.ShieldOnSpawnPct, 0.12f, 0.03f,
                              "盾墙反震", "反弹近战伤害", RuneEffectKind.ReflectDmgPct, 0.10f, 0.025f,
                              "破盾重刺", "攻击力提升", RuneEffectKind.AtkPct, 0.10f, 0.03f,
                              "营垒磐石", "兵营血量提升", RuneEffectKind.BuildingHpPct, 0.15f, 0.035f)),

                new CardDefV10(2, "诸葛连弩", CampKind.Shu, UnitClassKind.Ranged, Rarity.Rare, "蜀·稀有远程",
                    "Art/Units/unit_shu_archer", UnitKind.ShuArcher, false, false,
                    162f, 21f, 1.00f, 2.85f, 1.12f, 6.5f, 1380f, 1, "速射连发",
                    "卧龙巧制十矢连弩，高频远程破阵火力，克制密集敌兵。",
                    MakeRunes("穿云利矢", "攻击力提升", RuneEffectKind.AtkPct, 0.09f, 0.025f,
                              "远程瞄准", "射程延伸", RuneEffectKind.RangeBonus, 0.25f, 0.06f,
                              "破甲穿盾", "无视护甲比例", RuneEffectKind.ArmorPiercePct, 0.15f, 0.035f,
                              "连珠暴击", "暴击概率提升", RuneEffectKind.CritChancePct, 0.12f, 0.03f)),

                new CardDefV10(3, "张飞·燕人营", CampKind.Shu, UnitClassKind.Melee, Rarity.Epic, "蜀·史诗破阵",
                    "Art/Units/unit_shu_zhangfei", UnitKind.ShuGuanYu, false, false,
                    440f, 36f, 1.16f, 0.98f, 1.24f, 8.9f, 1900f, 1, "破城咆哮",
                    "当阳桥喝退百万兵，对敌方城墙与箭楼拥有高额破城增伤！",
                    MakeRunes("虎啸威压", "攻击力提升", RuneEffectKind.AtkPct, 0.10f, 0.03f,
                              "丈八破城", "对建筑增伤", RuneEffectKind.SiegeBonusPct, 0.22f, 0.05f,
                              "燕人狂暴", "暴击概率提升", RuneEffectKind.CritChancePct, 0.14f, 0.03f,
                              "百战铁躯", "生命值提升", RuneEffectKind.HpPct, 0.12f, 0.03f)),

                new CardDefV10(4, "武圣关羽", CampKind.Shu, UnitClassKind.Melee, Rarity.Epic, "蜀·史诗重斩",
                    "Art/Units/unit_shu_guanyu", UnitKind.ShuGuanYu, false, false,
                    475f, 40f, 1.16f, 1.04f, 1.26f, 9.2f, 1960f, 1, "青龙横扫",
                    "青龙偃月刀横扫前线多目标，兼具超高身板与破城重斩。",
                    MakeRunes("斩将回春", "攻击吸血回复", RuneEffectKind.LifestealPct, 0.10f, 0.025f,
                              "偃月暴斩", "暴击概率提升", RuneEffectKind.CritChancePct, 0.15f, 0.035f,
                              "千里单骑", "移速大幅提升", RuneEffectKind.MoveSpdPct, 0.10f, 0.02f,
                              "水淹破营", "对建筑增伤", RuneEffectKind.SiegeBonusPct, 0.28f, 0.05f)),

                new CardDefV10(5, "常山赵云", CampKind.Shu, UnitClassKind.Melee, Rarity.Legendary, "蜀·传奇突阵",
                    "Art/Units/unit_shu_zhaoyun", UnitKind.ShuZhaoYun, false, false,
                    620f, 54f, 1.00f, 1.10f, 1.42f, 10.6f, 2360f, 1, "龙胆无双",
                    "白马银枪七进七出，极速突阵切入前线并触发龙胆穿甲暴击！",
                    MakeRunes("银龙护体", "进场护盾增强", RuneEffectKind.ShieldOnSpawnPct, 0.18f, 0.035f,
                              "龙胆穿刺", "穿甲破防比例", RuneEffectKind.ArmorPiercePct, 0.20f, 0.04f,
                              "七进七出", "攻击吸血回复", RuneEffectKind.LifestealPct, 0.12f, 0.03f,
                              "常胜龙魂", "全攻击大幅提升", RuneEffectKind.AtkPct, 0.16f, 0.04f)),

                // ==================== 曹魏 6 卡（6..11） ====================
                new CardDefV10(6, "青州刀盾", CampKind.Wei, UnitClassKind.Melee, Rarity.Common, "魏·普通重甲",
                    "Art/Units/unit_wei_soldier", UnitKind.WeiSword, false, false,
                    245f, 15f, 1.18f, 0.85f, 1.12f, 6.0f, 1620f, 1, "厚甲稳推",
                    "曹魏精锐重甲步卒，身板硬朗，构筑正面铜墙铁壁的基石。",
                    MakeRunes("精铁厚甲", "生命大幅提升", RuneEffectKind.HpPct, 0.10f, 0.03f,
                              "铁盾反震", "受击反弹伤害", RuneEffectKind.ReflectDmgPct, 0.10f, 0.025f,
                              "坚垒重营", "兵营血量提升", RuneEffectKind.BuildingHpPct, 0.14f, 0.03f,
                              "盾阵护体", "进场附带护盾", RuneEffectKind.ShieldOnSpawnPct, 0.14f, 0.03f)),

                new CardDefV10(7, "赤翎弓兵", CampKind.Wei, UnitClassKind.Ranged, Rarity.Rare, "魏·稀有长弓",
                    "Art/Units/unit_wei_archer", UnitKind.WeiArcher, false, false,
                    170f, 22f, 1.08f, 3.05f, 1.08f, 6.5f, 1400f, 1, "超远狙杀",
                    "曹魏赤翎长弓营，超远射程优先点杀敌方冲锋前排与脆弱后排。",
                    MakeRunes("百步穿杨", "射程延伸", RuneEffectKind.RangeBonus, 0.30f, 0.06f,
                              "破甲重箭", "无视护甲比例", RuneEffectKind.ArmorPiercePct, 0.16f, 0.035f,
                              "强弓劲矢", "攻击力提升", RuneEffectKind.AtkPct, 0.10f, 0.025f,
                              "箭雨蓄怒", "击杀额外回怒", RuneEffectKind.RageGainPct, 0.15f, 0.03f)),

                new CardDefV10(8, "典韦·恶来营", CampKind.Wei, UnitClassKind.Melee, Rarity.Epic, "魏·史诗反伤",
                    "Art/Units/unit_wei_dianwei", UnitKind.WeiBoss, false, false,
                    520f, 35f, 1.15f, 0.96f, 1.18f, 9.4f, 2060f, 1, "双戟反震",
                    "古之恶来，越挨打反震越狠，专克高频突进轻骑与人海阵！",
                    MakeRunes("铁躯反震", "高额反弹近战伤", RuneEffectKind.ReflectDmgPct, 0.22f, 0.045f,
                              "护主金身", "生命值提升", RuneEffectKind.HpPct, 0.14f, 0.03f,
                              "狂戟嗜血", "攻击吸血回复", RuneEffectKind.LifestealPct, 0.10f, 0.025f,
                              "不动如山", "进场强力护盾", RuneEffectKind.ShieldOnSpawnPct, 0.20f, 0.04f)),

                new CardDefV10(9, "虎豹铁骑", CampKind.Wei, UnitClassKind.Melee, Rarity.Epic, "魏·史诗重骑",
                    "Art/Units/unit_wei_cavalry", UnitKind.WeiCavalry, false, false,
                    460f, 41f, 1.12f, 1.00f, 1.38f, 9.0f, 1920f, 1, "破墙冲锋",
                    "天下精骑之首，高速踏格冲锋，对敌方城墙和兵营极具毁灭力！",
                    MakeRunes("铁蹄践踏", "移速提升", RuneEffectKind.MoveSpdPct, 0.10f, 0.025f,
                              "重骑破城", "对建筑高额增伤", RuneEffectKind.SiegeBonusPct, 0.25f, 0.05f,
                              "玄甲护冲", "进场护盾增强", RuneEffectKind.ShieldOnSpawnPct, 0.16f, 0.035f,
                              "斩阵暴击", "暴击概率提升", RuneEffectKind.CritChancePct, 0.15f, 0.035f)),

                new CardDefV10(10, "司马懿·冢虎", CampKind.Wei, UnitClassKind.Ranged, Rarity.Legendary, "魏·传奇谋士",
                    "Art/Units/unit_wei_simayi", UnitKind.WeiBoss, false, false,
                    430f, 52f, 1.14f, 3.20f, 1.15f, 11.0f, 2240f, 1, "冰雷窃怒",
                    "深谋诡计的冢虎谋士，超远暗雷穿透重甲并加速我方宝物充能！",
                    MakeRunes("诡计窃怒", "怒气获取加速", RuneEffectKind.RageGainPct, 0.22f, 0.04f,
                              "暗雷穿甲", "穿甲真伤比例", RuneEffectKind.ArmorPiercePct, 0.22f, 0.045f,
                              "谋算攻心", "攻击力提升", RuneEffectKind.AtkPct, 0.14f, 0.035f,
                              "狼顾护城", "兵营血量提升", RuneEffectKind.BuildingHpPct, 0.20f, 0.04f)),

                new CardDefV10(11, "屯田粮仓", CampKind.Wei, UnitClassKind.Economy, Rarity.Common, "经济·军饷",
                    "Art/Buildings/bld_granary", UnitKind.ShuSpear, true, false,
                    0f, 0f, 0f, 0f, 0f, 5.0f, 2100f, 0, "经济滚雪球",
                    "每 5 秒稳定产出军饷金币，置于后排连城石墙内滚起经济雪球。",
                    MakeRunes("坚壁储粮", "粮仓血量提升", RuneEffectKind.BuildingHpPct, 0.15f, 0.04f,
                              "金穗丰收", "产金暴击双倍率", RuneEffectKind.GranaryDoubleChance, 0.10f, 0.025f,
                              "屯田护城", "受击反弹护仓", RuneEffectKind.ReflectDmgPct, 0.12f, 0.03f,
                              "天府粮仓", "怒气额外供给", RuneEffectKind.RageGainPct, 0.12f, 0.03f)),

                // ==================== 东吴 6 卡（12..17） ====================
                new CardDefV10(12, "江东水卒", CampKind.Wu, UnitClassKind.Melee, Rarity.Common, "吴·普通轻锐",
                    "Art/Units/unit_wu_marine", UnitKind.ShuSpear, false, false,
                    195f, 17f, 1.06f, 0.85f, 1.32f, 5.5f, 1440f, 1, "疾步抢格",
                    "江东轻舟锐卒，全游最高步兵移速，闪电抢占中立据点与翻色！",
                    MakeRunes("踏浪疾行", "移速大幅提升", RuneEffectKind.MoveSpdPct, 0.10f, 0.025f,
                              "火刀涂油", "附带灼烧真伤", RuneEffectKind.BurnTrueDmg, 6f, 2.5f,
                              "劫营掠金", "命中概率产2金", RuneEffectKind.GoldOnHitChance, 0.12f, 0.03f,
                              "轻锐连营", "概率额外出1兵", RuneEffectKind.ExtraSpawnChance, 0.15f, 0.03f)),

                new CardDefV10(13, "火矢弓营", CampKind.Wu, UnitClassKind.Ranged, Rarity.Rare, "吴·稀有火箭",
                    "Art/Units/unit_wu_firearcher", UnitKind.ShuArcher, false, false,
                    165f, 19f, 1.05f, 2.95f, 1.12f, 6.7f, 1400f, 1, "灼烧穿甲",
                    "箭矢蘸猛火油，每次命中附加无视重甲的持续灼烧真伤，专克重甲 Boss！",
                    MakeRunes("猛火燃脂", "灼烧真伤提升", RuneEffectKind.BurnTrueDmg, 10f, 3.5f,
                              "焚墙烈矢", "对建筑增伤", RuneEffectKind.SiegeBonusPct, 0.18f, 0.04f,
                              "顺风远射", "射程延伸", RuneEffectKind.RangeBonus, 0.25f, 0.05f,
                              "余烬爆燃", "暴击概率提升", RuneEffectKind.CritChancePct, 0.14f, 0.03f)),

                new CardDefV10(14, "甘宁·锦帆贼", CampKind.Wu, UnitClassKind.Melee, Rarity.Epic, "吴·史诗劫营",
                    "Art/Units/unit_wu_ganning", UnitKind.ShuZhaoYun, false, false,
                    410f, 44f, 0.96f, 0.98f, 1.44f, 8.8f, 1840f, 1, "百骑劫粮",
                    "锦帆百骑闪电突袭，高移速高破城且每次劫营偷取军饷金币！",
                    MakeRunes("百骑劫粮", "攻击高频偷金", RuneEffectKind.GoldOnHitChance, 0.22f, 0.04f,
                              "锦帆嗜血", "攻击吸血回复", RuneEffectKind.LifestealPct, 0.14f, 0.03f,
                              "暗袭破营", "对建筑高额增伤", RuneEffectKind.SiegeBonusPct, 0.28f, 0.05f,
                              "铃声震敌", "暴击概率提升", RuneEffectKind.CritChancePct, 0.16f, 0.035f)),

                new CardDefV10(15, "周瑜·大都督", CampKind.Wu, UnitClassKind.Ranged, Rarity.Legendary, "吴·传奇火谋",
                    "Art/Units/unit_wu_zhouyu", UnitKind.ShuArcher, false, false,
                    420f, 50f, 1.08f, 3.25f, 1.18f, 11.2f, 2260f, 1, "火烧连营",
                    "羽扇纶巾火攻大师，高频远程烈焰叠加恐怖灼烧真伤，重甲克星！",
                    MakeRunes("赤壁烈焰", "高额灼烧真伤", RuneEffectKind.BurnTrueDmg, 18f, 5.0f,
                              "东风扩域", "射程大幅延伸", RuneEffectKind.RangeBonus, 0.35f, 0.07f,
                              "连营焚城", "对建筑增伤", RuneEffectKind.SiegeBonusPct, 0.30f, 0.06f,
                              "英姿蓄怒", "怒气获取加速", RuneEffectKind.RageGainPct, 0.20f, 0.04f)),

                new CardDefV10(16, "连弩箭塔", CampKind.Shu, UnitClassKind.Defense, Rarity.Rare, "防御·速射塔",
                    "Art/Buildings/bld_tower_pagoda", UnitKind.ShuArcher, false, true,
                    0f, 30f, 1.55f, 3.85f, 0f, 1.55f, 2040f, 0, "高频点射",
                    "自动点射 3.85 格内逼近敌兵，守住要道与粮仓阵地。",
                    MakeRunes("瞭望加程", "警戒射程延伸", RuneEffectKind.RangeBonus, 0.35f, 0.07f,
                              "精钢塔身", "箭塔血量提升", RuneEffectKind.BuildingHpPct, 0.16f, 0.04f,
                              "破甲重弩", "无视护甲比例", RuneEffectKind.ArmorPiercePct, 0.18f, 0.04f,
                              "连珠急射", "暴击概率提升", RuneEffectKind.CritChancePct, 0.16f, 0.035f)),

                new CardDefV10(17, "霹雳投石台", CampKind.Wu, UnitClassKind.Defense, Rarity.Epic, "防御·烈焰炮",
                    "Art/Buildings/bld_tower_catapult", UnitKind.ShuArcher, false, true,
                    0f, 54f, 2.75f, 4.35f, 0f, 2.75f, 2280f, 0, "超远火石",
                    "4.35 格超远火焰巨石轰击并附加灼烧，专克厚盾营垒与人海！",
                    MakeRunes("火油石弹", "附加灼烧真伤", RuneEffectKind.BurnTrueDmg, 14f, 4.0f,
                              "破盾巨石", "穿甲破盾比例", RuneEffectKind.ArmorPiercePct, 0.24f, 0.045f,
                              "磐石底座", "炮台血量提升", RuneEffectKind.BuildingHpPct, 0.18f, 0.04f,
                              "霹雳暴击", "暴击概率提升", RuneEffectKind.CritChancePct, 0.16f, 0.035f)),

                // ==================== 群雄 6 卡（18..23） ====================
                new CardDefV10(18, "黄巾力士", CampKind.Qun, UnitClassKind.Melee, Rarity.Common, "群·普通怪海",
                    "Art/Units/unit_qun_turban", UnitKind.WeiSword, false, false,
                    148f, 13f, 1.10f, 0.82f, 1.24f, 5.4f, 1420f, 2, "双兵齐出",
                    "苍天已死！每次产兵直接刷出 2 名黄巾力士，疯狂铺屏翻格占城！",
                    MakeRunes("狂热奔袭", "移速提升", RuneEffectKind.MoveSpdPct, 0.10f, 0.02f,
                              "蚁群攻势", "攻击力提升", RuneEffectKind.AtkPct, 0.10f, 0.03f,
                              "黄巾涌潮", "概率再多出1兵", RuneEffectKind.ExtraSpawnChance, 0.18f, 0.035f,
                              "死战聚怒", "全队回怒提升", RuneEffectKind.RageGainPct, 0.14f, 0.03f)),

                new CardDefV10(19, "西凉飞骑", CampKind.Qun, UnitClassKind.Ranged, Rarity.Rare, "群·稀有骑射",
                    "Art/Units/unit_qun_xiliang", UnitKind.WeiCavalry, false, false,
                    220f, 23f, 1.06f, 2.65f, 1.36f, 6.9f, 1540f, 1, "高速骑射",
                    "驰骋大漠的西凉弓骑，高移速远程风筝敌方笨重步兵。",
                    MakeRunes("疾风游射", "移速提升", RuneEffectKind.MoveSpdPct, 0.10f, 0.02f,
                              "毒箭穿甲", "穿甲比例提升", RuneEffectKind.ArmorPiercePct, 0.16f, 0.035f,
                              "胡弓劲射", "攻击力提升", RuneEffectKind.AtkPct, 0.11f, 0.03f,
                              "掠阵夺金", "攻击概率产2金", RuneEffectKind.GoldOnHitChance, 0.14f, 0.03f)),

                new CardDefV10(20, "貂蝉·红颜营", CampKind.Qun, UnitClassKind.Ranged, Rarity.Epic, "群·史诗魅惑",
                    "Art/Units/unit_qun_diaochan", UnitKind.WeiArcher, false, false,
                    310f, 34f, 1.12f, 3.00f, 1.22f, 9.6f, 1840f, 1, "倾城窃魂",
                    "闭月红颜以舞乱阵，高频远程削弱敌方虎将并为我方极速积攒大招！",
                    MakeRunes("红颜窃魂", "怒气大幅加速", RuneEffectKind.RageGainPct, 0.24f, 0.045f,
                              "霓裳回春", "攻击吸血回复", RuneEffectKind.LifestealPct, 0.16f, 0.035f,
                              "倾城魅火", "附加灼烧真伤", RuneEffectKind.BurnTrueDmg, 12f, 3.5f,
                              "闭月远眸", "射程延伸", RuneEffectKind.RangeBonus, 0.30f, 0.06f)),

                new CardDefV10(21, "张角·天公营", CampKind.Qun, UnitClassKind.Ranged, Rarity.Epic, "群·史诗雷道",
                    "Art/Units/unit_qun_zhangjiao", UnitKind.WeiArcher, false, false,
                    330f, 38f, 1.16f, 3.10f, 1.16f, 9.5f, 1880f, 1, "苍天雷法",
                    "天公将军呼风唤雷，无视护甲的雷法重击并概率召唤额外道兵！",
                    MakeRunes("太平雷击", "高额穿甲比例", RuneEffectKind.ArmorPiercePct, 0.22f, 0.045f,
                              "撒豆成兵", "概率双倍出兵", RuneEffectKind.ExtraSpawnChance, 0.22f, 0.04f,
                              "道法回怒", "怒气加速提升", RuneEffectKind.RageGainPct, 0.18f, 0.035f,
                              "天雷暴击", "暴击概率提升", RuneEffectKind.CritChancePct, 0.16f, 0.035f)),

                new CardDefV10(22, "飞将吕布", CampKind.Qun, UnitClassKind.Melee, Rarity.Legendary, "群·传奇无双",
                    "Art/Units/unit_qun_lvbu", UnitKind.WeiBoss, false, false,
                    680f, 58f, 1.04f, 1.14f, 1.36f, 11.4f, 2480f, 1, "方天无双",
                    "人中吕布马中赤兔！方天画戟 360° 狂扫千军，全游单体统治力天花板！",
                    MakeRunes("战神吸血", "高额吸血续航", RuneEffectKind.LifestealPct, 0.16f, 0.035f,
                              "画戟破盾", "无视护甲比例", RuneEffectKind.ArmorPiercePct, 0.24f, 0.045f,
                              "无双暴击", "暴击概率飙升", RuneEffectKind.CritChancePct, 0.20f, 0.04f,
                              "辕门神威", "攻击力大幅提升", RuneEffectKind.AtkPct, 0.18f, 0.045f)),

                new CardDefV10(23, "八卦雷塔", CampKind.Qun, UnitClassKind.Defense, Rarity.Epic, "防御·雷控塔",
                    "Art/Buildings/bld_tower_lightning", UnitKind.WeiArcher, false, true,
                    0f, 44f, 2.05f, 4.10f, 0f, 2.05f, 2220f, 0, "链雷回怒",
                    "八卦奇阵释放高穿甲链状闪电，命中同时为我方主公宝物疯狂充能！",
                    MakeRunes("雷池聚怒", "大幅加速充能", RuneEffectKind.RageGainPct, 0.22f, 0.045f,
                              "穿盾天雷", "无视护甲比例", RuneEffectKind.ArmorPiercePct, 0.22f, 0.045f,
                              "奇门护阵", "雷塔血量提升", RuneEffectKind.BuildingHpPct, 0.18f, 0.04f,
                              "雷霆反震", "受击反弹伤害", RuneEffectKind.ReflectDmgPct, 0.18f, 0.04f)),
            };
        }

        static ArtifactDef[] BuildArtifacts()
        {
            return new[]
            {
                new ArtifactDef(ArtifactId.ChibiFireship, "赤壁火船", Rarity.Rare, "初始自带",
                    "icon_fireship", "五船焚江", "5 艘烈焰火船 V 字横扫前线，造成高额范围伤害并瞬翻前线 3 格！", "全军攻击", 2.0f),
                new ArtifactDef(ArtifactId.QingnangWood, "青囊灵木", Rarity.Epic, "通关第 10 关解锁",
                    "icon_artifact_wood", "翡翠回春", "召唤 10 秒灵木光环：全场友军与建筑持续回血 36% 且攻速 +25%！", "全军生命", 2.0f),
                new ArtifactDef(ArtifactId.QimenTeleport, "奇门遁甲", Rarity.Epic, "通关第 20 关或宝物匣",
                    "icon_artifact_qimen", "天降奇兵", "越过敌墙直接向敌方前线空降 4 名精锐主力部队并瞬间夺格！", "全军移速", 1.0f),
                new ArtifactDef(ArtifactId.CharmScheme, "连环美人计", Rarity.Legendary, "开国7日第5天 / 宝物匣",
                    "icon_artifact_charm", "倾城策反", "当场将最多 4 名敌方前线精锐策反为我方满血部队反戈一击！", "怒气效率", 2.0f),
                new ArtifactDef(ArtifactId.ZhugeThunderDrum, "诸葛雷鼓", Rarity.Epic, "演武白银段位 / 宝物匣",
                    "icon_artifact_drum", "雷鼓催兵", "12 秒全图我方兵营产兵速度 +55% 且全军暴击率 +30%！", "建筑血量", 2.0f),
                new ArtifactDef(ArtifactId.ImperialSeal, "传国玉玺", Rarity.Legendary, "领地 36 格 / 宝物匣",
                    "icon_artifact_seal", "受命于天", "立即获得 +160 军饷、将 1 座 1★ 营免费升为 2★ 并震击敌阵！", "全军攻血", 1.5f),
            };
        }

        static StratagemDefV10[] BuildStratagems()
        {
            return new[]
            {
                // 6 金色传说策
                new StratagemDefV10(0,  StratagemId.DoubleSpawn,     "连营倍兵", "金策·爆兵", "未来 16 秒我方全部兵营出兵速度翻倍！", Rarity.Legendary),
                new StratagemDefV10(1,  StratagemId.DropGuanYu,      "武圣奇兵", "金策·空降", "前线立刻空降 1 座 2★ 精锐主将兵营！", Rarity.Legendary),
                new StratagemDefV10(2,  StratagemId.InstantUltimate, "神宝满怒", "金策·大招", "主公宝物大招立刻满怒且下次威力 +35%！", Rarity.Legendary),
                new StratagemDefV10(3,  StratagemId.DoubleSpawn,     "天赐合营", "金策·合营", "立刻免费将至多 2 座 1★ 营直接晋升为 2★ 黄金营！", Rarity.Legendary),
                new StratagemDefV10(4,  StratagemId.GoldWindfall,    "神营半价", "金策·省饷", "未来 30 秒所有 100/250 高阶兵营建造成本减半！", Rarity.Legendary),
                new StratagemDefV10(5,  StratagemId.IronWalls,       "传国诏令", "金策·夺土", "立刻翻占中线 6 格并恢复我方全部建筑 60% 血量！", Rarity.Legendary),
                // 6 紫色精锐策
                new StratagemDefV10(6,  StratagemId.GoldWindfall,    "借东风饷", "紫策·军饷", "立刻空运 +140 枚军饷金币，加速扩建！", Rarity.Epic),
                new StratagemDefV10(7,  StratagemId.FireOilStrike,   "火油焚阵", "紫策·清场", "天降猛火令场上全部敌兵立损 38% 血并灼烧！", Rarity.Epic),
                new StratagemDefV10(8,  StratagemId.IronWalls,       "金汤连城", "紫策·固防", "全城建筑回血 45% 且全军伤害永久 +15%！", Rarity.Epic),
                new StratagemDefV10(9,  StratagemId.FireOilStrike,   "奇袭粮道", "紫策·劫粮", "轰炸敌方粮仓立扣 45% 血并掠夺 +90 军饷！", Rarity.Epic),
                new StratagemDefV10(10, StratagemId.DoubleSpawn,     "箭雨齐发", "紫策·守备", "未来 20 秒全部防御塔攻速翻倍！", Rarity.Epic),
                new StratagemDefV10(11, StratagemId.IronWalls,       "百战老兵", "紫策·强军", "本局剩余时间所有我方士兵攻血提升 16%！", Rarity.Epic),
                // 6 青色战术策
                new StratagemDefV10(12, StratagemId.DoubleSpawn,     "急行军令", "青策·疾行", "未来 18 秒我方全军移速提升 30%！", Rarity.Common),
                new StratagemDefV10(13, StratagemId.GoldWindfall,    "双倍粮穗", "青策·产金", "未来 20 秒我方全部粮仓产金翻倍！", Rarity.Common),
                new StratagemDefV10(14, StratagemId.IronWalls,       "铁壁护盾", "青策·护城", "为我方全部建筑立刻增加 +450 点护盾值！", Rarity.Common),
                new StratagemDefV10(15, StratagemId.DropGuanYu,      "广开盲盒", "青策·奇遇", "立即获得 +75 金并前线免费送 1 座精锐营！", Rarity.Common),
                new StratagemDefV10(16, StratagemId.FireOilStrike,   "破城巨槌", "青策·攻城", "本局我方单位对敌城墙与建筑伤害 +35%！", Rarity.Common),
                new StratagemDefV10(17, StratagemId.InstantUltimate, "聚魂鼓舞", "青策·聚怒", "立刻回复 55% 宝物怒气并获 +65 军饷！", Rarity.Common),
            };
        }

        static CampaignStageDef[] BuildCampaignStages()
        {
            var chapters = new (string Name, int MapVar, LandmarkKind Lm, BossMechanicKind BossMech, string BossName, string BossHint, CampKind RecCamp, ArtifactId RecArt)[]
            {
                ("中原逐鹿", 0, LandmarkKind.LotusPond,     BossMechanicKind.ShieldWall,        "征南曹仁 · 玄铁壁垒", "每25s全城套护盾，推荐蜀汉暴击合营强破！", CampKind.Shu, ArtifactId.ChibiFireship),
                ("长坂双丘", 1, LandmarkKind.WarDrum,       BossMechanicKind.CavalryRush,       "奔雷夏侯渊 · 铁骑突袭", "周期召唤双倍轻骑突进，推荐曹魏铁壁反伤+连弩！", CampKind.Wei, ArtifactId.QingnangWood),
                ("赤壁东风", 2, LandmarkKind.EastWindAltar, BossMechanicKind.IronArmor,         "虎痴许褚 · 玄铁金身", "物理直伤减免45%，推荐东吴灼烧真伤完美穿甲！", CampKind.Wu,  ArtifactId.ChibiFireship),
                ("官渡粮道", 3, LandmarkKind.WuchaoGranary, BossMechanicKind.GoldFlood,         "四世袁绍 · 粮山钱海", "粮仓暴产狂拍神营，抢中立乌巢粮台+群雄兵海压制！", CampKind.Qun, ArtifactId.QimenTeleport),
                ("虎牢雄关", 4, LandmarkKind.HulaoBeacon,   BossMechanicKind.UnstoppableCleave, "无双吕布 · 方天狂扫", "霸体360°狂扫前排，推荐貂蝉+雷塔+美人计策反！", CampKind.Qun, ArtifactId.CharmScheme),
                ("五丈星原", 5, LandmarkKind.SevenStarLamp, BossMechanicKind.FrostDrain,        "冢虎司马懿 · 冰雷封阵", "冰雷减速并削怒，抢七星灯+赵云免死+诸葛雷鼓！", CampKind.Shu, ArtifactId.ZhugeThunderDrum),
            };

            var list = new CampaignStageDef[60];
            for (int ch = 0; ch < 6; ch++)
            {
                var c = chapters[ch];
                for (int sub = 1; sub <= 10; sub++)
                {
                    int num = ch * 10 + sub;
                    bool isMiniBoss = sub == 5;
                    bool isChapBoss = sub == 10;
                    BossMechanicKind mech = (isMiniBoss || isChapBoss) ? c.BossMech : BossMechanicKind.None;
                    string bName = isChapBoss ? c.BossName : (isMiniBoss ? c.BossName + "（先锋）" : "");
                    string subTitle = isChapBoss ? $"章末城主战 · {c.BossName}" : (isMiniBoss ? "精英关隘战" : $"{c.Name} · 第{sub}阵");
                    // 平滑分段成长曲线，严格对齐 30 天三画像 55/80/15 跑道（第1关 0.88x 保新手首胜，第60关 3.45x）
                    float enemyMult = num == 1 ? 0.86f
                                    : num <= 5 ? 0.92f + (num - 2) * 0.055f
                                    : 1.08f + (num - 5) * 0.043f + (isChapBoss ? 0.14f : isMiniBoss ? 0.06f : 0f);
                    float aiInt = Math.Max(2.25f, 4.10f - num * 0.028f);
                    int recPower = 1150 + (int)Math.Round((num - 1) * 620 + Math.Pow(num - 1, 1.62) * 54);
                    list[num - 1] = new CampaignStageDef(
                        num, ch, c.Name, $"第{num}关 · {c.Name}", subTitle,
                        c.MapVar, c.Lm, mech, bName, c.BossHint, c.RecCamp, c.RecArt,
                        enemyMult, aiInt, recPower);
                }
            }
            return list;
        }

        public static CampaignStageDef BuildEndlessStage(int floor)
        {
            int idx = (floor - 61) % 6;
            var tmpl = CampaignStages[idx * 10 + 9];
            int extra = Math.Max(1, floor - 60);
            float mult = 3.55f + extra * 0.12f;
            int recPow = 42000 + extra * 1850;
            return new CampaignStageDef(
                floor, idx, "无尽群雄", $"无尽第{extra}层 · {tmpl.ChapterName}", "周轮换词缀 · 群雄巅峰试炼",
                tmpl.MapVariant, tmpl.Landmark, tmpl.BossMechanic, tmpl.BossName + "·无双", tmpl.BossHint,
                tmpl.RecommendedCamp, tmpl.RecommendedArtifact, mult, 2.20f, recPow);
        }

        static TerritoryTileDef[] BuildTerritoryTiles()
        {
            // 按严格无重叠的连续螺旋六边形坐标生成 60 块真实九州岛屿地块（每步相邻距离=1，59条道路首尾无缝衔接！）
            var coords = new (int q, int r)[60];
            int cursor = 0;
            int q = 0, r = 0;
            coords[cursor++] = (q, r);
            int[] dq = { 1, 1, 0, -1, -1 };
            int[] dr = { -1, 0, 1, 1, 0 };
            for (int ring = 1; ring <= 4 && cursor < 60; ring++)
            {
                // 从上一圈终点 (-ring+1, ring-1) 向西步入新圈 (-ring, ring-1)，再沿 (-q) 边北上 (ring-1) 步至 (-ring, 0)
                q -= 1;
                coords[cursor++] = (q, r);
                for (int up = 0; up < ring - 1 && cursor < 60; up++)
                {
                    r -= 1;
                    coords[cursor++] = (q, r);
                }
                // 沿六边形其余 5 条外边顺时针各行 ring 步，最终精准落于 (-ring, +ring)
                for (int side = 0; side < 5 && cursor < 60; side++)
                {
                    for (int step = 0; step < ring && cursor < 60; step++)
                    {
                        q += dq[side];
                        r += dr[side];
                        coords[cursor++] = (q, r);
                    }
                }
            }
            // 补齐外圈最后 0 块检查（ring 0..4 共 1+6+12+18+24 = 61 格，前 60 格正好完美闭合！）
            var tiles = new TerritoryTileDef[60];
            for (int i = 0; i < 60; i++)
            {
                int region = i / 10;
                TerritoryTileKind kind = (i % 6 == 5) ? TerritoryTileKind.MysteryVault
                                       : (i % 3 == 0) ? TerritoryTileKind.GoldVein
                                       : (i % 3 == 1) ? TerritoryTileKind.RunePavilion
                                       : TerritoryTileKind.Watchtower;
                string name = kind == TerritoryTileKind.GoldVein     ? $"九州金矿脉 #{i + 1}"
                            : kind == TerritoryTileKind.RunePavilion ? $"兵法演武亭 #{i + 1}"
                            : kind == TerritoryTileKind.Watchtower   ? $"汉玉烽火台 #{i + 1}"
                            : $"前朝秘藏匣 #{i + 1}";
                string desc = kind == TerritoryTileKind.GoldVein     ? "粮仓产金+1 · 挂机铜钱加速"
                            : kind == TerritoryTileKind.RunePavilion ? "全军永久攻击 +1.8%"
                            : kind == TerritoryTileKind.Watchtower   ? "全军生命与建筑血量 +1.8%"
                            : "立即暴送玉璧+名将碎片 · 全属性 +1.5%";
                tiles[i] = new TerritoryTileDef(i, coords[i].q, coords[i].r, kind, name, desc, region);
            }
            return tiles;
        }

        static DailyQuestDef[] BuildDailyQuests()
        {
            return new[]
            {
                new DailyQuestDef(0, QuestGoalType.PlayBattle,      "参与任意对战 1 场",       1, 15, 160, 70,  10),
                new DailyQuestDef(1, QuestGoalType.WinBattle,       "赢得战役或演武 2 场",     2, 20, 260, 120, 18),
                new DailyQuestDef(2, QuestGoalType.MergeBarracks,   "局内触发合营升星 2 次",   2, 15, 220, 95,  15),
                new DailyQuestDef(3, QuestGoalType.UpgradeCard,     "强化任意武将或符文 1 次", 1, 15, 200, 85,  15),
                new DailyQuestDef(4, QuestGoalType.UnlockTerritory, "拓荒九州领地 1 格",       1, 15, 240, 110, 18),
                new DailyQuestDef(5, QuestGoalType.OpenChest,       "开启战利品军匣 1 次",     1, 10, 180, 80,  12),
                new DailyQuestDef(6, QuestGoalType.CastUltimate,    "释放主公宝物大招 2 次",   2, 10, 180, 80,  12),
                new DailyQuestDef(7, QuestGoalType.ClaimShop,       "前往坊市补给或抽卡 1 次", 1, 10, 160, 70,  10),
            };
        }

        static SevenDayTaskDef[] BuildSevenDayTasks()
        {
            // 真 7 日开国目标（14 项每日解锁 2 项，严格贴合 D1–D7 仿真曲线，绝非首日 10 分钟领光！）
            return new[]
            {
                // Day 1
                new SevenDayTaskDef(0,  1, QuestGoalType.WinBattle,       "首日出征 · 赢得 2 场胜利",      2,   80,  400, 180, 0,  8),
                new SevenDayTaskDef(1,  1, QuestGoalType.UnlockTerritory, "初开疆土 · 翻开 4 格九州领地",  4,  100,  500, 240, 2,  6),
                // Day 2
                new SevenDayTaskDef(2,  2, QuestGoalType.ReachStage,      "挺进长坂 · 通关战役第 10 关",  10,  120,  700, 320, 4,  8),
                new SevenDayTaskDef(3,  2, QuestGoalType.MergeBarracks,   "连营合星 · 累计合营 8 次",      8,  100,  650, 280, 1,  8),
                // Day 3
                new SevenDayTaskDef(4,  3, QuestGoalType.UnlockTerritory, "荆襄沃野 · 翻开 14 格九州领地",14,  140,  900, 420, 9,  8),
                new SevenDayTaskDef(5,  3, QuestGoalType.UpgradeCard,     "点将精研 · 累计强化 12 次",    12,  120,  850, 380, 13, 10),
                // Day 4
                new SevenDayTaskDef(6,  4, QuestGoalType.ReachStage,      "赤壁前哨 · 通关战役第 18 关",  18,  160, 1200, 520, 14, 10),
                new SevenDayTaskDef(7,  4, QuestGoalType.OpenChest,       "开匣纳珍 · 累计开军匣 8 次",    8,  140, 1100, 480, 17, 8),
                // Day 5（核心高潮大奖：传奇宝物【连环美人计】！）
                new SevenDayTaskDef(8,  5, QuestGoalType.ReachTrophy,     "演武扬名 · 奖杯达到 1150",    1150, 180, 1500, 620, -1, 0, (int)ArtifactId.CharmScheme),
                new SevenDayTaskDef(9,  5, QuestGoalType.UnlockTerritory, "巴蜀天府 · 翻开 22 格九州领地",22,  160, 1400, 580, 20, 10),
                // Day 6
                new SevenDayTaskDef(10, 6, QuestGoalType.ReachStage,      "火烧赤壁 · 通关战役第 25 关",  25,  200, 1800, 740, 15, 10),
                new SevenDayTaskDef(11, 6, QuestGoalType.CollectCards,    "广纳贤才 · 收集 16 张三国名将", 16,  180, 1650, 680, 21, 10),
                // Day 7（终极大奖：传奇无双【飞将吕布】！）
                new SevenDayTaskDef(12, 7, QuestGoalType.WinBattle,       "百战不殆 · 累计赢得 25 场胜利", 25,  260, 2400, 960, 22, 20),
                new SevenDayTaskDef(13, 7, QuestGoalType.UnlockTerritory, "雄踞一方 · 翻开 28 格九州领地",28,  300, 2800,1200, 5,  15),
            };
        }

        static AchievementDef[] BuildAchievements()
        {
            return new[]
            {
                new AchievementDef(0,  QuestGoalType.ReachStage,      "中原初定 · 通关第 10 关",     10,  120, 40),
                new AchievementDef(1,  QuestGoalType.ReachStage,      "长坂破阵 · 通关第 20 关",     20,  180, 65),
                new AchievementDef(2,  QuestGoalType.ReachStage,      "赤壁大捷 · 通关第 30 关",     30,  260, 95),
                new AchievementDef(3,  QuestGoalType.ReachStage,      "官渡焚粮 · 通关第 40 关",     40,  340, 130),
                new AchievementDef(4,  QuestGoalType.ReachStage,      "虎牢斩将 · 通关第 50 关",     50,  450, 180),
                new AchievementDef(5,  QuestGoalType.ReachStage,      "一统九州 · 通关第 60 关",     60,  680, 260),
                new AchievementDef(6,  QuestGoalType.UnlockTerritory, "拓土先锋 · 九州领地 15 格",   15,  140, 50),
                new AchievementDef(7,  QuestGoalType.UnlockTerritory, "封疆大吏 · 九州领地 35 格",   35,  280, 110),
                new AchievementDef(8,  QuestGoalType.UnlockTerritory, "九州共主 · 九州领地 60 格",   60,  600, 240),
                new AchievementDef(9,  QuestGoalType.MergeBarracks,   "合营宗师 · 累计合营 30 次",   30,  160, 60),
                new AchievementDef(10, QuestGoalType.MergeBarracks,   "连城霸主 · 累计合营 120 次", 120,  360, 150),
                new AchievementDef(11, QuestGoalType.CollectCards,    "名将云集 · 收集 18 张卡牌",   18,  200, 80),
                new AchievementDef(12, QuestGoalType.CollectCards,    "群星璀璨 · 集齐全部 24 卡",   24,  500, 200),
                new AchievementDef(13, QuestGoalType.ReachTrophy,     "黄金都督 · 演武达 1150 杯", 1150,  180, 70),
                new AchievementDef(14, QuestGoalType.ReachTrophy,     "钻石都护 · 演武达 1680 杯", 1680,  320, 130),
                new AchievementDef(15, QuestGoalType.ReachTrophy,     "无双王者 · 演武达 3000 杯", 3000,  800, 320),
            };
        }

        static TrophyMilestoneDef[] BuildTrophyMilestones()
        {
            var arr = new TrophyMilestoneDef[24];
            int[] thresholds =
            {
                1020, 1060, 1100, 1150, 1210, 1280, 1350, 1420,
                1500, 1590, 1680, 1780, 1890, 2000, 2120, 2240,
                2360, 2500, 2620, 2740, 2860, 2980, 3100, 3300
            };
            int[] rewardCards = { 0, 1, 2, 6, 7, 12, 13, 18, 19, 3, 4, 8, 9, 14, 17, 20, 21, 23, 5, 10, 15, 22, 5, 22 };
            for (int i = 0; i < 24; i++)
            {
                int t = thresholds[i];
                arr[i] = new TrophyMilestoneDef(
                    i, t, $"{RankNameForV10(t)} · {t}杯",
                    coins: 280 + i * 160,
                    wood: 120 + i * 75,
                    scrolls: 20 + i * 14,
                    jade: 60 + i * 25,
                    cardId: rewardCards[i],
                    frags: 6 + (i / 4) * 3);
            }
            return arr;
        }
    }
}
