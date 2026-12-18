using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public sealed partial class GameSession
    {
        // ==================== 1. 卡牌升级 / 符文升级 / 8 卡编队 / 一键克制换阵 ====================

        public bool CanUpgradeCard(int cardId)
        {
            var oc = Progress.GetOwnedCard(cardId);
            if (!oc.Unlocked || oc.Level >= 30) return false;
            return Progress.Coins >= EconomyService.CardUpgradeCoinCost(oc.Level)
                && oc.Fragments >= EconomyService.CardUpgradeFragCost(oc.Level);
        }

        public bool TryUpgradeCard(int cardId, out string msg)
        {
            CheckDailyReset();
            var oc = Progress.GetOwnedCard(cardId);
            var def = MasterCatalog.GetCard(cardId);
            if (!oc.Unlocked) { msg = $"尚未解锁【{def.Name}】，前往坊市或推进战役获取碎片！"; return false; }
            if (oc.Level >= 30) { msg = $"【{def.Name}】已达满级巅峰 Lv.30！"; return false; }
            int coinCost = EconomyService.CardUpgradeCoinCost(oc.Level);
            int fragCost = EconomyService.CardUpgradeFragCost(oc.Level);
            if (oc.Fragments < fragCost) { msg = $"碎片不足（需 {fragCost}，当前 {oc.Fragments}）"; return false; }
            if (Progress.Coins < coinCost) { msg = $"军饷铜钱不足（需 {coinCost}）"; return false; }

            Progress.Coins -= coinCost;
            oc.Fragments -= fragCost;
            oc.Level++;
            // 到达符文解锁级数时自动激活 Lv.1 符文，零门槛立享爽感！
            for (int r = 0; r < 4; r++)
                if (oc.Level >= def.Runes[r].UnlockCardLevel && oc.RuneLevels[r] == 0)
                    oc.RuneLevels[r] = 1;

            Progress.TotalCardsUpgraded++;
            BumpDailyQuest(QuestGoalType.UpgradeCard, 1);
            CommitMutation(MutationFlags.All);
            msg = $"★ 【{def.Name}】升至 Lv.{oc.Level}！全军战力 {CurrentPower:N0}";
            return true;
        }

        public bool TryUpgradeRune(int cardId, int runeSlot, out string msg)
        {
            CheckDailyReset();
            var oc = Progress.GetOwnedCard(cardId);
            var def = MasterCatalog.GetCard(cardId);
            if (runeSlot < 0 || runeSlot >= 4) { msg = "符文槽位无效"; return false; }
            var rdef = def.Runes[runeSlot];
            if (!oc.Unlocked || oc.Level < rdef.UnlockCardLevel)
            {
                msg = $"需将【{def.Name}】升至 Lv.{rdef.UnlockCardLevel} 解锁【{rdef.Name}】";
                return false;
            }
            if (oc.RuneLevels[runeSlot] >= 10) { msg = $"符文【{rdef.Name}】已满级 Lv.10"; return false; }
            int cost = EconomyService.RuneUpgradeScrollCost(oc.RuneLevels[runeSlot]);
            if (Progress.Scrolls < cost) { msg = $"兵法残卷不足（需 {cost}，演武与活跃宝箱可得）"; return false; }

            Progress.Scrolls -= cost;
            oc.RuneLevels[runeSlot]++;
            Progress.TotalCardsUpgraded++;
            BumpDailyQuest(QuestGoalType.UpgradeCard, 1);
            CommitMutation(MutationFlags.All);
            msg = $"★ 符文【{rdef.Name}】升至 Lv.{oc.RuneLevels[runeSlot]}！";
            return true;
        }

        public bool TrySelectDeckPreset(int presetIdx)
        {
            if (presetIdx < 0 || presetIdx >= 3) return false;
            Progress.ActiveDeckPreset = presetIdx;
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool TrySetDeckSlot(int slotIdx, int cardId, out string msg)
        {
            if (slotIdx < 0 || slotIdx >= 8) { msg = "槽位越界"; return false; }
            var def = MasterCatalog.GetCard(cardId);
            var oc = Progress.GetOwnedCard(cardId);
            if (!oc.Unlocked) { msg = $"尚未拥有【{def.Name}】"; return false; }
            if (slotIdx == 0 && !def.IsGranary) { msg = "1 号槽固定为经济粮仓"; return false; }
            if (slotIdx == 1 && !def.IsTower) { msg = "2 号槽固定为防御塔"; return false; }
            if (slotIdx >= 2 && (def.IsGranary || def.IsTower)) { msg = "3–8 号槽需配置武将兵营"; return false; }

            var deck = Progress.ActiveDeck;
            for (int i = 0; i < 8; i++)
                if (i != slotIdx && deck.CardIds[i] == cardId)
                {
                    // 互换位置
                    deck.CardIds[i] = deck.CardIds[slotIdx];
                    break;
                }
            deck.CardIds[slotIdx] = cardId;
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            msg = $"已上阵【{def.Name}】！";
            return true;
        }

        /// <summary>关前 Boss 情报卡「一键切换克制阵容」：按推荐阵营与宝物自动组建最优已解锁 8 卡。</summary>
        public string ApplyRecommendedCounterDeck(CampaignStageDef stage)
        {
            if (stage == null) return "";
            var deck = Progress.ActiveDeck;
            deck.CardIds[0] = 11; // 屯田粮仓
            // 按章节挑最优防御塔
            int bestTower = stage.RecommendedCamp == CampKind.Wu && Progress.GetOwnedCard(17).Unlocked ? 17
                          : stage.RecommendedCamp == CampKind.Qun && Progress.GetOwnedCard(23).Unlocked ? 23
                          : 16;
            deck.CardIds[1] = bestTower;

            var candidates = new List<int>();
            for (int i = 0; i < MasterCatalog.Cards.Length; i++)
            {
                var c = MasterCatalog.Cards[i];
                if (c.IsGranary || c.IsTower || !Progress.OwnedCards[i].Unlocked) continue;
                candidates.Add(i);
            }
            candidates.Sort((a, b) =>
            {
                var ca = MasterCatalog.Cards[a];
                var cb = MasterCatalog.Cards[b];
                int sa = (ca.Camp == stage.RecommendedCamp ? 1000 : 0) + (int)ca.Rarity * 120 + Progress.OwnedCards[a].Level * 15;
                int sb = (cb.Camp == stage.RecommendedCamp ? 1000 : 0) + (int)cb.Rarity * 120 + Progress.OwnedCards[b].Level * 15;
                return sb.CompareTo(sa);
            });
            for (int s = 0; s < 6 && s < candidates.Count; s++)
                deck.CardIds[2 + s] = candidates[s];

            if (Progress.ArtifactLevels[(int)stage.RecommendedArtifact] > 0)
                Progress.ActiveArtifactId = (int)stage.RecommendedArtifact;

            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return $"已一键切换【{MasterCatalog.CampName(stage.RecommendedCamp)}克制阵容】与【{MasterCatalog.GetArtifact((ArtifactId)Progress.ActiveArtifactId).Name}】！";
        }

        // ==================== 2. 主公宝物馆（6 宝物切换与升级） ====================

        public bool TryEquipArtifact(ArtifactId id, out string msg)
        {
            int idx = (int)id;
            var def = MasterCatalog.GetArtifact(id);
            if (Progress.ArtifactLevels[idx] <= 0) { msg = $"尚未解锁【{def.Name}】({def.UnlockHint})"; return false; }
            Progress.ActiveArtifactId = idx;
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            msg = $"已装配主公宝物【{def.Name}】！";
            return true;
        }

        public bool TryUpgradeArtifact(ArtifactId id, out string msg)
        {
            CheckDailyReset();
            int idx = (int)id;
            var def = MasterCatalog.GetArtifact(id);
            int lv = Progress.ArtifactLevels[idx];
            if (lv <= 0) { msg = $"尚未解锁【{def.Name}】"; return false; }
            if (lv >= 20) { msg = $"【{def.Name}】已满级 Lv.20"; return false; }
            int cost = EconomyService.ArtifactUpgradeScrollCost(lv);
            if (Progress.Scrolls < cost) { msg = $"兵法残卷不足（需 {cost}）"; return false; }

            Progress.Scrolls -= cost;
            Progress.ArtifactLevels[idx] = lv + 1;
            Progress.TotalCardsUpgraded++;
            BumpDailyQuest(QuestGoalType.UpgradeCard, 1);
            CommitMutation(MutationFlags.All);
            msg = $"★ 【{def.Name}】升至 Lv.{lv + 1}！{def.AuraLabel} +{((lv + 1) * def.AuraPerLevelPct):F1}%";
            return true;
        }

        // ==================== 3. 60 格九州领地 + 离线挂机 2× + 王城扩建吞吐阀 ====================

        public bool TryUnlockNextTerritoryTile(out RewardBundle mysteryBonus, out string msg)
        {
            CheckDailyReset();
            mysteryBonus = null;
            if (Progress.TerritoryTilesUnlocked >= 60)
            {
                msg = "九州 60 格已全境光复！可消耗木材进行【王城扩建】继续飙升战力！";
                return false;
            }
            int cost = EconomyService.TerritoryTileWoodCost(Progress.TerritoryTilesUnlocked);
            if (Progress.Wood < cost) { msg = $"建城木材不足（需 {cost}，战后双倍木材与军匣可得）"; return false; }

            Progress.Wood -= cost;
            var tile = MasterCatalog.TerritoryTiles[Progress.TerritoryTilesUnlocked];
            Progress.TerritoryTilesUnlocked++;
            BumpDailyQuest(QuestGoalType.UnlockTerritory, 1);

            // 第 36 格自动解锁传奇宝物【传国玉玺】
            if (Progress.TerritoryTilesUnlocked >= 36 && Progress.ArtifactLevels[(int)ArtifactId.ImperialSeal] <= 0)
                Progress.ArtifactLevels[(int)ArtifactId.ImperialSeal] = 1;

            if (tile.Kind == TerritoryTileKind.MysteryVault)
            {
                int cid = (tile.Index * 7) % MasterCatalog.Cards.Length;
                mysteryBonus = new RewardBundle
                {
                    Jade = 60 + tile.RegionIndex * 20,
                    Scrolls = 25 + tile.RegionIndex * 10,
                    CardId = cid,
                    CardFragments = 5,
                    Summary = tile.Name,
                };
                GrantReward(RewardSource.IdleTerritory, mysteryBonus);
            }
            else
            {
                CommitMutation(MutationFlags.All);
            }
            msg = $"★ 拓土成功：【{tile.Name}】已点亮（{tile.AuraDesc}）！";
            return true;
        }

        public bool TryRoyalExpansion(out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (Progress.TerritoryTilesUnlocked < 60) { msg = "需先光复全部 60 格九州领地"; return false; }
            int cost = EconomyService.RoyalExpansionWoodCost(Progress.RoyalExpansionRank);
            if (Progress.Wood < cost) { msg = $"建城木材不足（需 {cost}）"; return false; }

            Progress.Wood -= cost;
            Progress.RoyalExpansionRank++;
            reward = new RewardBundle { Jade = 80, Scrolls = 60, Summary = $"王城扩建第 {Progress.RoyalExpansionRank} 阶" };
            GrantReward(RewardSource.RoyalExpansion, reward);
            msg = $"★ 王城扩建至第 {Progress.RoyalExpansionRank} 阶！全军攻血 +2% 并获 80 玉璧 + 60 残卷！";
            return true;
        }

        public bool TryClaimIdleTerritory(bool doubledByAd, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            int maxH = LiveOps != null && LiveOps.tuning != null ? Math.Max(4, LiveOps.tuning.offlineMaxHours) : 12;
            reward = EconomyService.ComputeIdleTerritoryRewards(Progress, NowUtcSec, maxH);
            if (reward.IsEmpty) { msg = "领地刚结算过，稍后再来收取丰厚挂机军饷！"; return false; }
            if (doubledByAd)
            {
                if (Progress.DailyOffline2xCount >= 2) doubledByAd = false;
                else
                {
                    Progress.DailyOffline2xCount++;
                    reward.Coins *= 2;
                    reward.Wood *= 2;
                    reward.Scrolls *= 2;
                    RecordAdWatched("offline_territory_2x");
                }
            }
            Progress.LastIdleClaimUtcSec = NowUtcSec;
            GrantReward(RewardSource.IdleTerritory, reward);
            msg = doubledByAd
                ? $"★ 领地挂机双倍征收：+{reward.Coins} 铜钱 · +{reward.Wood} 木材！"
                : $"领地征收完成：+{reward.Coins} 铜钱 · +{reward.Wood} 木材！";
            return true;
        }

        // ==================== 4. 4 槽真实倒计时军匣 ====================

        public bool TryStartChestUnlock(int slotIdx, out string msg)
        {
            if (slotIdx < 0 || slotIdx >= 4) { msg = "槽位无效"; return false; }
            var slot = Progress.TimedChests[slotIdx];
            if (slot.IsEmpty) { msg = "空军匣槽"; return false; }
            if (slot.IsCounting) { msg = "该军匣正在解锁倒计时中"; return false; }
            // 同时允许 1 个军匣倒计时（经典皇室战争/占城大师定时回访钩子）
            for (int i = 0; i < 4; i++)
                if (Progress.TimedChests[i].IsCounting && !Progress.TimedChests[i].IsReady(NowUtcSec))
                {
                    msg = "已有军匣正在开启中，可观礼减免 30 分钟立开！";
                    return false;
                }
            int dur = slot.DurationSec > 0 ? slot.DurationSec : EconomyService.ChestDurationSec(slot.Tier);
            slot.DurationSec = dur;
            slot.UnlockAtUtcSec = NowUtcSec + dur;
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            msg = $"开始解锁【{EconomyService.ChestTierName(slot.Tier)}】！";
            return true;
        }

        public bool TrySpeedupChestViaAd(int slotIdx, out string msg)
        {
            CheckDailyReset();
            if (slotIdx < 0 || slotIdx >= 4) { msg = "槽位无效"; return false; }
            var slot = Progress.TimedChests[slotIdx];
            if (slot.IsEmpty) { msg = "空军匣槽"; return false; }
            if (!slot.IsCounting)
                slot.UnlockAtUtcSec = NowUtcSec + (slot.DurationSec > 0 ? slot.DurationSec : EconomyService.ChestDurationSec(slot.Tier));
            slot.UnlockAtUtcSec = Math.Max(NowUtcSec - 1L, slot.UnlockAtUtcSec - 1800L); // 每次减 30 分钟（青铜/白银直接秒开！）
            RecordAdWatched("chest_speedup");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            msg = slot.IsReady(NowUtcSec) ? $"★ 【{EconomyService.ChestTierName(slot.Tier)}】已秒开就绪！" : "★ 军匣时间减免 30 分钟！";
            return true;
        }

        public bool TryOpenTimedChest(int slotIdx, bool doubledByAd, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (slotIdx < 0 || slotIdx >= 4) { msg = "槽位无效"; return false; }
            var slot = Progress.TimedChests[slotIdx];
            if (slot.IsEmpty) { msg = "空军匣槽 · 赢得对战即可掉落军匣！"; return false; }
            if (!slot.IsReady(NowUtcSec)) { msg = "军匣尚未就绪，可看激励视频立即减免 30 分钟！"; return false; }

            reward = EconomyService.ComputeChestRewards(slot.Tier, Math.Max(1, Progress.HighestCampaignStage), _rng);
            if (doubledByAd && Progress.DailyDoubleChestCount < 3)
            {
                Progress.DailyDoubleChestCount++;
                reward.Coins *= 2;
                reward.Wood *= 2;
                reward.Scrolls *= 2;
                reward.CardFragments *= 2;
                RecordAdWatched("chest_double");
            }
            Progress.TimedChests[slotIdx] = new ChestSlotData();
            Progress.TotalChestsOpened++;
            BumpDailyQuest(QuestGoalType.OpenChest, 1);
            GrantReward(RewardSource.TimedChest, reward);
            msg = $"开启【{reward.Summary}】：+{reward.Coins}币 +{reward.Wood}木 +{reward.CardFragments}片！";
            return true;
        }

        public bool TryAwardVictoryChest(int stageOrTier)
        {
            for (int i = 0; i < 4; i++)
            {
                if (Progress.TimedChests[i].IsEmpty)
                {
                    int tier = stageOrTier >= 30 && _rng.NextDouble() < 0.14 ? 4
                             : stageOrTier >= 12 && _rng.NextDouble() < 0.30 ? 3
                             : stageOrTier >= 4  && _rng.NextDouble() < 0.48 ? 2 : 1;
                    int dur = EconomyService.ChestDurationSec(tier);
                    // 首个槽空闲且场上无正在倒计时的箱子时，顺手帮玩家自动开启倒计时体验更丝滑！
                    bool anyCounting = false;
                    for (int j = 0; j < 4; j++)
                        if (Progress.TimedChests[j].IsCounting && !Progress.TimedChests[j].IsReady(NowUtcSec)) anyCounting = true;
                    Progress.TimedChests[i] = new ChestSlotData
                    {
                        Tier = tier,
                        DurationSec = dur,
                        UnlockAtUtcSec = anyCounting ? 0L : NowUtcSec + dur
                    };
                    CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                    return true;
                }
            }
            return false;
        }

        // ==================== 5. 坊市 / 抽卡 / 每日观影阶梯宝箱 ====================

        public bool TryBuyShopSlot(int slotIdx, out string msg)
        {
            CheckDailyReset();
            if (slotIdx < 0 || slotIdx >= Progress.ShopOffers.Length) { msg = "货架无效"; return false; }
            var offer = Progress.ShopOffers[slotIdx];
            if (offer.Purchased) { msg = "今日该货架已售罄"; return false; }
            if (offer.PriceCoins > 0 && Progress.Coins < offer.PriceCoins) { msg = $"军饷铜钱不足（需 {offer.PriceCoins}）"; return false; }
            if (offer.PriceJade > 0 && Progress.Jade < offer.PriceJade) { msg = $"玉璧不足（需 {offer.PriceJade}）"; return false; }

            Progress.Coins -= offer.PriceCoins;
            Progress.Jade -= offer.PriceJade;
            offer.Purchased = true;
            if (offer.IsFreeIcebreaker) Progress.ShopFreeIcebreakerClaimed = true;
            BumpDailyQuest(QuestGoalType.ClaimShop, 1);

            var def = MasterCatalog.GetCard(offer.CardId);
            GrantReward(RewardSource.ShopPurchase, new RewardBundle
            {
                CardId = offer.CardId,
                CardFragments = offer.Fragments,
                Summary = def.Name
            });
            msg = $"购得【{def.Name}】碎片 ×{offer.Fragments}！";
            return true;
        }

        public bool TryRefreshShopViaAd(out string msg)
        {
            CheckDailyReset();
            if (Progress.DailyShopRefreshCount >= 3) { msg = "今日坊市免费刷新次数已用完（上限 3 次）"; return false; }
            Progress.DailyShopRefreshCount++;
            Progress.ShopOffers = EconomyService.BuildDailyShopOffers(Progress, _rng);
            RecordAdWatched("shop_refresh");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            msg = "★ 坊市已进新货！6 格精选碎片全部焕新！";
            return true;
        }

        public bool TryGachaPull(bool isArtifactBanner, int count, out List<GachaPullItem> items, out string msg)
        {
            CheckDailyReset();
            items = null;
            int cost = count >= 10 ? EconomyService.GachaTenJadeCost : EconomyService.GachaSingleJadeCost;
            int actualCount = count >= 10 ? 10 : 1;
            if (Progress.Jade < cost) { msg = $"玉璧不足（需 {cost}，完成成就/7日目标/活跃宝箱可得）"; return false; }

            Progress.Jade -= cost;
            items = EconomyService.RollGacha(Progress, isArtifactBanner, actualCount, _rng);
            BumpDailyQuest(QuestGoalType.ClaimShop, 1);
            CommitMutation(MutationFlags.All);
            msg = $"★ 招贤成功！共得 {actualCount} 项名将珍宝！";
            return true;
        }

        public bool TryClaimDailyAdMilestone(int tierIdx, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (tierIdx < 0 || tierIdx >= MasterCatalog.DailyAdMilestones.Length) { msg = "档位无效"; return false; }
            int need = MasterCatalog.DailyAdMilestones[tierIdx];
            if ((Progress.DailyAdMilestoneMask & (1 << tierIdx)) != 0) { msg = "今日该观影礼已领取"; return false; }
            if (Progress.DailyAdWatchCount < need) { msg = $"今日累计观礼需达 {need} 次（当前 {Progress.DailyAdWatchCount}）"; return false; }

            Progress.DailyAdMilestoneMask |= (1 << tierIdx);
            float scale = EconomyService.GetStageEconomyScale(Math.Max(1, Progress.HighestCampaignStage));
            reward = new RewardBundle
            {
                Coins = (int)Math.Round((260 + tierIdx * 220) * scale),
                Wood = (int)Math.Round((110 + tierIdx * 90) * scale),
                Scrolls = 25 + tierIdx * 20,
                Jade = 40 + tierIdx * 35,
                // 第 1 次破冰即送 10 片史诗名将关羽/张飞碎片！
                CardId = tierIdx == 0 ? 4 : (tierIdx == 3 ? 5 : 9),
                CardFragments = tierIdx == 0 ? 10 : (tierIdx == 3 ? 6 : 8),
                Summary = $"观影 {need} 次阶梯箱",
            };
            GrantReward(RewardSource.DailyAdMilestone, reward);
            msg = $"★ 领取【观影 {need} 次阶梯箱】成功！";
            return true;
        }

        // ==================== 6. 军务（每日活跃 5 宝箱 / 真 7 日 / 16 成就 / 24 奖杯 / 兑换码） ====================

        public bool TryClaimDailyQuest(int idx, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (idx < 0 || idx >= MasterCatalog.DailyQuests.Length) { msg = "任务无效"; return false; }
            var q = MasterCatalog.DailyQuests[idx];
            if ((Progress.DailyQuestClaimedMask & (1 << idx)) != 0) { msg = "今日已领取"; return false; }
            if (Progress.DailyQuestProgress[idx] < q.Target) { msg = $"尚未达成（{Progress.DailyQuestProgress[idx]}/{q.Target}）"; return false; }

            Progress.DailyQuestClaimedMask |= (1 << idx);
            Progress.DailyActivePoints += q.ActivePoints;
            float scale = EconomyService.GetStageEconomyScale(Math.Max(1, Progress.HighestCampaignStage));
            reward = new RewardBundle
            {
                Coins = (int)Math.Round(q.BaseCoins * scale),
                Wood = (int)Math.Round(q.BaseWood * scale),
                Scrolls = q.Scrolls,
                Summary = q.Title
            };
            GrantReward(RewardSource.DailyQuest, reward);
            GrantSeasonExp(30);
            msg = $"完成【{q.Title}】，活跃 +{q.ActivePoints} · 赛季军功 +30！";
            return true;
        }

        public bool TryClaimDailyActiveChest(int tierIdx, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (tierIdx < 0 || tierIdx >= MasterCatalog.DailyActiveThresholds.Length) { msg = "宝箱无效"; return false; }
            int need = MasterCatalog.DailyActiveThresholds[tierIdx];
            if ((Progress.DailyActiveChestMask & (1 << tierIdx)) != 0) { msg = "已领取"; return false; }
            if (Progress.DailyActivePoints < need) { msg = $"活跃度需达 {need}（当前 {Progress.DailyActivePoints}）"; return false; }

            Progress.DailyActiveChestMask |= (1 << tierIdx);
            float scale = EconomyService.GetStageEconomyScale(Math.Max(1, Progress.HighestCampaignStage));
            reward = new RewardBundle
            {
                Coins = (int)Math.Round((220 + tierIdx * 180) * scale),
                Wood = (int)Math.Round((100 + tierIdx * 75) * scale),
                Scrolls = tierIdx >= 2 ? (30 + tierIdx * 18) : 15,
                Jade = 30 + tierIdx * 25,
                ArenaTickets = (tierIdx == 1 || tierIdx == 3) ? 2 : 0,
                CardId = tierIdx == 4 ? 5 : -1,
                CardFragments = tierIdx == 4 ? 5 : 0,
                Summary = $"每日活跃 {need} 宝箱",
            };
            GrantReward(RewardSource.DailyActiveChest, reward);
            GrantSeasonExp(35);
            msg = $"★ 领取【每日活跃 {need} 宝箱】！赛季军功 +35";
            return true;
        }

        public bool TryClaimSevenDayTask(int idx, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (idx < 0 || idx >= MasterCatalog.SevenDayTasks.Length) { msg = "目标无效"; return false; }
            var t = MasterCatalog.SevenDayTasks[idx];
            if (t.UnlockDay > Progress.LoginDays) { msg = $"第 {t.UnlockDay} 天开放领取（当前第 {Progress.LoginDays} 天）"; return false; }
            if ((Progress.SevenDayClaimedMask & (1 << idx)) != 0) { msg = "已领取"; return false; }
            int cur = QuestGoalRegistry.ReadCumulative(Progress, t.Goal);
            if (cur < t.Target) { msg = $"进度 {cur}/{t.Target}"; return false; }

            Progress.SevenDayClaimedMask |= (1 << idx);
            reward = new RewardBundle
            {
                Coins = t.CoinsReward,
                Wood = t.WoodReward,
                Jade = t.JadeReward,
                CardId = t.BonusCardId,
                CardFragments = t.BonusCardFrags,
                UnlockArtifactId = t.BonusArtifactId,
                Summary = t.Title,
            };
            GrantReward(RewardSource.SevenDayGoal, reward);
            msg = $"★ 领取开国七日礼【{t.Title}】！";
            return true;
        }

        public bool TryClaimAchievement(int idx, out RewardBundle reward, out string msg)
        {
            reward = null;
            if (idx < 0 || idx >= MasterCatalog.Achievements.Length) { msg = "成就无效"; return false; }
            var a = MasterCatalog.Achievements[idx];
            if ((Progress.AchievementClaimedMask & (1 << idx)) != 0) { msg = "已领取"; return false; }
            int cur = QuestGoalRegistry.ReadCumulative(Progress, a.Goal);
            if (cur < a.Target) { msg = $"进度 {cur}/{a.Target}"; return false; }

            Progress.AchievementClaimedMask |= (1 << idx);
            reward = new RewardBundle { Jade = a.JadeReward, Scrolls = a.ScrollsReward, Summary = a.Title };
            GrantReward(RewardSource.Achievement, reward);
            msg = $"★ 达成千秋成就【{a.Title}】！";
            return true;
        }

        public bool TryClaimTrophyMilestone(int idx, out RewardBundle reward, out string msg)
        {
            reward = null;
            if (idx < 0 || idx >= MasterCatalog.TrophyMilestones.Length) { msg = "里程碑无效"; return false; }
            var m = MasterCatalog.TrophyMilestones[idx];
            if ((Progress.TrophyClaimedMask & (1 << idx)) != 0) { msg = "已领取"; return false; }
            if (Progress.Trophies < m.RequiredTrophies) { msg = $"奖杯需达 {m.RequiredTrophies}"; return false; }

            Progress.TrophyClaimedMask |= (1 << idx);
            reward = new RewardBundle
            {
                Coins = m.Coins,
                Wood = m.Wood,
                Scrolls = m.Scrolls,
                Jade = m.Jade,
                CardId = m.UnlockCardId,
                CardFragments = m.UnlockCardFrags,
                Summary = m.Title,
            };
            GrantReward(RewardSource.TrophyRoad, reward);
            msg = $"★ 领取奖杯之路【{m.Title}】！";
            return true;
        }

        public bool TryRedeemGiftCode(string rawCode, out string msg)
        {
            string code = (rawCode ?? "").Trim().ToUpperInvariant();
            for (int i = 0; i < MasterCatalog.GiftCodes.Length; i++)
            {
                var gc = MasterCatalog.GiftCodes[i];
                if (gc.Code == code)
                {
                    if ((Progress.GiftCodeMask & (1 << i)) != 0) { msg = "该密令已兑换过"; return false; }
                    Progress.GiftCodeMask |= (1 << i);
                    GrantReward(RewardSource.GiftCode, new RewardBundle
                    {
                        Coins = gc.Coins, Wood = gc.Wood, Jade = gc.Jade, Scrolls = gc.Scrolls, Summary = gc.Title
                    });
                    msg = $"★ 兑换【{gc.Title}】成功：+{gc.Coins}币 +{gc.Wood}木 +{gc.Jade}玉！";
                    return true;
                }
            }
            // 2. 检查 CloudBase 远程热更密令（无需发新客户端即可发节日/渠道/达人专属兑换码）
            if (LiveOpsEvaluator.TryFindRemoteGiftCode(LiveOps, code, NowUtcSec, out var rg))
            {
                if (Progress.ClaimedRemoteGiftCodes == null) Progress.ClaimedRemoteGiftCodes = new List<string>();
                if (Progress.ClaimedRemoteGiftCodes.Contains(code)) { msg = "该远程密令已兑换过"; return false; }
                Progress.ClaimedRemoteGiftCodes.Add(code);
                int c = Math.Max(0, Math.Min(LiveOpsEvaluator.MaxSafeRewardQty, rg.coins));
                int w = Math.Max(0, Math.Min(LiveOpsEvaluator.MaxSafeRewardQty, rg.wood));
                int j = Math.Max(0, Math.Min(LiveOpsEvaluator.MaxSafeRewardQty, rg.jade));
                int s = Math.Max(0, Math.Min(LiveOpsEvaluator.MaxSafeRewardQty, rg.scrolls));
                GrantReward(RewardSource.GiftCode, new RewardBundle
                {
                    Coins = c, Wood = w, Jade = j, Scrolls = s, Summary = string.IsNullOrEmpty(rg.title) ? "活动密令礼" : rg.title
                });
                msg = $"★ 兑换【{rg.title}】成功：+{c}币 +{w}木 +{j}玉！";
                return true;
            }
            msg = "密令无效，请核对后重试";
            return false;
        }

        // ==================== 6b. 长线 14 日纯 IAA 赛季演武战令 ====================

        public void GrantSeasonExp(int baseExp)
        {
            if (baseExp <= 0) return;
            SeasonPassService.EnsureSeasonSynced(Progress, LiveOps);
            float mult = LiveOpsEvaluator.GetEffectiveBattlePassExpScale(LiveOps);
            int delta = Math.Max(1, (int)Math.Round(baseExp * mult));
            int maxExp = SeasonPassService.MaxTiers * SeasonPassService.GetExpPerTier(LiveOps);
            Progress.SeasonPassExp = Math.Min(maxExp, Progress.SeasonPassExp + delta);
        }

        public bool TryUnlockSeasonPassAdvanceViaAd(out string msg)
        {
            CheckDailyReset();
            SeasonPassService.EnsureSeasonSynced(Progress, LiveOps);
            if (Progress.SeasonPassAdvUnlocked)
            {
                msg = "本季赤壁进阶战令已激活！";
                return false;
            }
            Progress.SeasonPassAdvUnlocked = true;
            RecordAdWatched("season_pass_unlock");
            CommitMutation(MutationFlags.All);
            msg = $"★ 已激活【{SeasonPassService.GetActiveSeasonTitle(LiveOps)}】进阶战令！十阶赤壁豪礼全解锁！";
            return true;
        }

        public bool TryClaimSeasonPassTier(int tier1Based, bool advanced, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            SeasonPassService.EnsureSeasonSynced(Progress, LiveOps);
            reward = null;
            if (tier1Based < 1 || tier1Based > SeasonPassService.MaxTiers) { msg = "战令档位无效"; return false; }
            int reached = SeasonPassService.EvaluateReachedTier(Progress.SeasonPassExp, LiveOps);
            if (tier1Based > reached) { msg = $"军功未达第 {tier1Based} 阶（当前第 {reached} 阶）"; return false; }
            int bit = 1 << (tier1Based - 1);
            if (advanced)
            {
                if (!Progress.SeasonPassAdvUnlocked) { msg = "请先通过观礼激活进阶赤壁战令！"; return false; }
                if ((Progress.SeasonPassAdvMask & bit) != 0) { msg = "该阶进阶奖励已领取"; return false; }
                Progress.SeasonPassAdvMask |= bit;
                reward = SeasonPassService.Tiers[tier1Based - 1].AdvReward;
            }
            else
            {
                if ((Progress.SeasonPassFreeMask & bit) != 0) { msg = "该阶免费奖励已领取"; return false; }
                Progress.SeasonPassFreeMask |= bit;
                reward = SeasonPassService.Tiers[tier1Based - 1].FreeReward;
            }
            GrantReward(RewardSource.SeasonPass, reward);
            msg = $"★ 领取【战令第 {tier1Based} 阶{(advanced ? "进阶" : "免费")}礼】！";
            return true;
        }

        // ==================== 7. 演武令扣券 / 战役扫荡 / 当日倍速特权 / 战斗结算 / 战败破壁诊断 ====================

        public bool TryConsumeArenaTicket(out string msg)
        {
            CheckDailyReset();
            if (Progress.ArenaTickets <= 0)
            {
                msg = "演武令已用完！完成活跃宝箱或观礼可补 3 枚演武令！";
                return false;
            }
            Progress.ArenaTickets--;
            Progress.TotalArenaTicketsSpent++;
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            msg = $"消耗 1 枚演武令（剩余 {Progress.ArenaTickets}）";
            return true;
        }

        public bool TryRefillArenaTicketsViaAd(out string msg)
        {
            CheckDailyReset();
            if (Progress.DailyTicketRefillCount >= 2) { msg = "今日演武令补给已达上限（2 次）"; return false; }
            Progress.DailyTicketRefillCount++;
            Progress.ArenaTickets += 3;
            RecordAdWatched("arena_ticket_refill");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            msg = $"★ 获赠 +3 枚演武令（当前 {Progress.ArenaTickets}）！";
            return true;
        }

        public bool TrySweepCampaignStage(int stageNum1Based, out RewardBundle reward, out string msg)
        {
            CheckDailyReset();
            reward = null;
            if (stageNum1Based < 1 || stageNum1Based > Progress.HighestCampaignStage)
            {
                msg = "仅可扫荡已通关的九州名城关卡";
                return false;
            }
            if (Progress.ArenaTickets <= 0)
            {
                msg = "扫荡需消耗 1 枚演武令（当前 0 枚，可观礼补给）";
                return false;
            }
            Progress.ArenaTickets--;
            Progress.TotalArenaTicketsSpent++;
            Progress.DailySweepsUsed++;
            reward = EconomyService.ComputeStageRewards(stageNum1Based, false, true, LiveOps, NowUtcSec);
            GrantReward(RewardSource.CampaignSweep, reward);
            msg = $"★ 扫荡第 {stageNum1Based} 关：+{reward.Coins}币 +{reward.Wood}木 +{reward.Scrolls}残卷！";
            return true;
        }

        /// <summary>当日阶梯封顶倍速特权：第 1 次 RV = 20 分钟；第 2 次 RV = 今日全天（UTC+8 0 点重置，零永久漏水！）。</summary>
        public string ActivateDailySpeedPrivilegeViaAd()
        {
            CheckDailyReset();
            Progress.SpeedPrivilegeDayKey = TodayDayKey;
            Progress.DailySpeedRvCount++;
            RecordAdWatched("battle_speed_daily");
            if (Progress.DailySpeedRvCount >= 2)
            {
                Progress.SpeedPrivilegeUntilUtcSec = NowUtcSec + 86400L;
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                return "★ 已解锁【今日全天 1.5× 极速征战】（次日零点重置）！";
            }
            Progress.SpeedPrivilegeUntilUtcSec = NowUtcSec + 1200L; // 20 分钟
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return "★ 已开启 20 分钟【1.5× 极速征战】（今日再观礼 1 次即全天畅享）！";
        }

        public RewardBundle RecordBattleOutcome(bool isArena, int stageNum1Based, bool won, int merges, int ultCasts, bool isWeekendFair = false)
        {
            CheckDailyReset();
            Progress.TotalBattles++;
            Progress.MatchesPlayed++;
            Progress.TotalMerges += Math.Max(0, merges);
            Progress.TotalUltimatesCast += Math.Max(0, ultCasts);
            Progress.FriendAssistActiveForNextMatch = false;
            BumpDailyQuest(QuestGoalType.PlayBattle, 1);
            if (merges > 0) BumpDailyQuest(QuestGoalType.MergeBarracks, merges);
            if (ultCasts > 0) BumpDailyQuest(QuestGoalType.CastUltimate, ultCasts);

            RewardBundle reward;
            if (won)
            {
                GrantSeasonExp(45);
                Progress.MatchesWon++;
                Progress.WinStreak++;
                if (Progress.WinStreak > Progress.BestWinStreak) Progress.BestWinStreak = Progress.WinStreak;
                BumpDailyQuest(QuestGoalType.WinBattle, 1);
                if (isArena)
                {
                    Progress.Trophies += 28;
                    if (Progress.Trophies >= 980 && Progress.ArtifactLevels[(int)ArtifactId.ZhugeThunderDrum] <= 0)
                        Progress.ArtifactLevels[(int)ArtifactId.ZhugeThunderDrum] = 1;
                    reward = EconomyService.ComputeArenaWinRewards(Progress.HighestCampaignStage, Progress.Trophies, isWeekendFair);
                    GrantReward(RewardSource.ArenaVictory, reward);
                }
                else
                {
                    bool firstClear = stageNum1Based > Progress.HighestCampaignStage;
                    if (firstClear)
                    {
                        if (stageNum1Based <= 60) Progress.HighestCampaignStage = stageNum1Based;
                        else Progress.EndlessFloor = Math.Max(Progress.EndlessFloor, stageNum1Based);
                    }
                    if (stageNum1Based > 60)
                        Progress.WeeklyEndlessScore += 120 + (stageNum1Based - 60) * 18;
                    else if (isWeekendFair)
                        Progress.WeeklyEndlessScore += 80;
                    // 章节通关自动解锁标志性宝物
                    if (Progress.HighestCampaignStage >= 10 && Progress.ArtifactLevels[(int)ArtifactId.QingnangWood] <= 0)
                        Progress.ArtifactLevels[(int)ArtifactId.QingnangWood] = 1;
                    if (Progress.HighestCampaignStage >= 20 && Progress.ArtifactLevels[(int)ArtifactId.QimenTeleport] <= 0)
                        Progress.ArtifactLevels[(int)ArtifactId.QimenTeleport] = 1;

                    reward = EconomyService.ComputeStageRewards(stageNum1Based, firstClear, false, LiveOps, NowUtcSec);
                    GrantReward(RewardSource.CampaignVictory, reward);
                    Events.EmitStageCleared(stageNum1Based, firstClear);
                }
                TryAwardVictoryChest(isArena ? Math.Max(1, Progress.HighestCampaignStage) : stageNum1Based);
            }
            else
            {
                GrantSeasonExp(20);
                Progress.WinStreak = 0;
                if (isArena) Progress.Trophies = Math.Max(800, Progress.Trophies - 14);
                float scale = EconomyService.GetStageEconomyScale(Math.Max(1, stageNum1Based));
                reward = new RewardBundle
                {
                    Coins = (int)Math.Round(65f * scale),
                    Wood = (int)Math.Round(28f * scale),
                    Summary = "败战军饷补贴"
                };
                GrantReward(RewardSource.CampaignVictory, reward);
            }
            CommitMutation(MutationFlags.All);
            return reward;
        }

        /// <summary>v1.0.7「军衔殿堂」官职晋升（高阶铜钱吞吐阀：永久 +1.5% 全军攻血 + 三国官职称号）。</summary>
        public bool TryPromoteMilitaryRank(out string msg)
        {
            CheckDailyReset();
            if (Progress.MilitaryRank >= 30)
            {
                msg = "主公已加封【九锡汉中王】最高军衔！";
                return false;
            }
            int cost = EconomyService.MilitaryRankCoinCost(Progress.MilitaryRank);
            if (Progress.Coins < cost)
            {
                msg = $"铜钱不足（晋升需 {cost:N0} 铜钱）";
                return false;
            }
            Progress.Coins -= cost;
            Progress.MilitaryRank++;
            string title = EconomyService.MilitaryRankTitle(Progress.MilitaryRank);
            CommitMutation(MutationFlags.All);
            msg = $"★ 册封晋升【{title}】({Progress.MilitaryRank}阶)！全军攻血永久 +1.5%！";
            return true;
        }

        /// <summary>v1.0.7 每日首次微信群炫耀战报领取 +120 玉璧社交裂变礼。</summary>
        public bool TryClaimDailyBattleReportShare(out string msg)
        {
            CheckDailyReset();
            if (Progress.DailyShareRewardClaimed)
            {
                msg = "战报已发至微信群！今日首享 120 玉璧已入账。";
                return false;
            }
            Progress.DailyShareRewardClaimed = true;
            GrantReward(RewardSource.DailyQuest, new RewardBundle { Jade = 120, Summary = "微信群战报首享礼" });
            msg = "★ 战报已分享微信群！立获 +120 玉璧社交嘉奖！";
            return true;
        }

        /// <summary>v1.0.7 每日好友助战借将（激活下局 +10% 友军士气攻血光环 + 互赠 150 铜钱）。</summary>
        public bool TryActivateFriendAssist(string friendName, out string msg)
        {
            CheckDailyReset();
            if (Progress.DailyFriendAssistClaimed)
            {
                msg = Progress.FriendAssistActiveForNextMatch
                    ? "好友助战光环已就绪，下局出征立即生效 +10% 全军攻血！"
                    : "今日好友助战借将次数已用完，明日 0 点刷新！";
                return false;
            }
            Progress.DailyFriendAssistClaimed = true;
            Progress.FriendAssistActiveForNextMatch = true;
            GrantReward(RewardSource.DailyQuest, new RewardBundle { Coins = 150, Summary = "好友助战军饷礼" });
            string fn = string.IsNullOrEmpty(friendName) ? "盟友" : friendName;
            msg = $"★ 已借调【{fn}】精锐助战！下局全军攻血 +10% 并获 +150 铜钱！";
            return true;
        }

        public bool TryClaimVictoryDoubleWoodViaAd(int baseWood, out int bonusWood, out string msg)
        {
            CheckDailyReset();
            bonusWood = Math.Max(45, baseWood);
            if (Progress.DailyDoubleWoodCount >= 5) { msg = "今日双倍木材次数已满（上限 5 次）"; return false; }
            Progress.DailyDoubleWoodCount++;
            RecordAdWatched("victory_double_wood");
            GrantReward(RewardSource.RewardedAdBonus, new RewardBundle { Wood = bonusWood, Summary = "双倍建城木材" });
            msg = $"★ 双倍木材入库：+{bonusWood} 建城木材！";
            return true;
        }

        /// <summary>战败破壁诊断：动态检出当前性价比最高的 Top-2 提战捷径（带精准直达路由），严禁只弹冰冷失败窗！</summary>
        public List<DefeatRescueSuggestion> DiagnoseDefeatRescue(int failedStageNum1Based)
        {
            var list = new List<DefeatRescueSuggestion>(4);
            // 1. 检出当前立刻可升级的主力卡
            var deck = Progress.ActiveDeck;
            for (int i = 0; i < deck.CardIds.Length; i++)
            {
                int cid = deck.CardIds[i];
                if (CanUpgradeCard(cid))
                {
                    var def = MasterCatalog.GetCard(cid);
                    var oc = Progress.GetOwnedCard(cid);
                    list.Add(new DefeatRescueSuggestion
                    {
                        Title = $"强化主力【{def.Name}】至 Lv.{oc.Level + 1}",
                        SubDesc = "全军攻血立即上涨 +4.5%，性价比第一！",
                        ActionLabel = "前往升卡",
                        TargetFeature = FeatureId.Deck,
                        TargetEntityId = cid,
                        EstimatedPowerGain = 75
                    });
                    break;
                }
            }
            // 2. 检出九州领地可开荒地块
            if (Progress.TerritoryTilesUnlocked < 60 && Progress.Wood >= EconomyService.TerritoryTileWoodCost(Progress.TerritoryTilesUnlocked))
            {
                var tile = MasterCatalog.TerritoryTiles[Progress.TerritoryTilesUnlocked];
                list.Add(new DefeatRescueSuggestion
                {
                    Title = $"点亮领地【{tile.Name}】",
                    SubDesc = $"消耗 {EconomyService.TerritoryTileWoodCost(Progress.TerritoryTilesUnlocked)} 木材 · {tile.AuraDesc}",
                    ActionLabel = "前往拓土",
                    TargetFeature = FeatureId.Territory,
                    TargetEntityId = tile.Index,
                    EstimatedPowerGain = 65
                });
            }
            // 3. 检出可升级宝物或符文
            for (int i = 0; i < Progress.ArtifactLevels.Length; i++)
            {
                int lv = Progress.ArtifactLevels[i];
                if (lv > 0 && lv < 20 && Progress.Scrolls >= EconomyService.ArtifactUpgradeScrollCost(lv))
                {
                    var adef = MasterCatalog.Artifacts[i];
                    list.Add(new DefeatRescueSuggestion
                    {
                        Title = $"升级宝物【{adef.Name}】至 Lv.{lv + 1}",
                        SubDesc = $"{adef.AuraLabel} 永久强化 +2%！",
                        ActionLabel = "前往宝物",
                        TargetFeature = FeatureId.ArtifactHall,
                        TargetEntityId = i,
                        EstimatedPowerGain = 120
                    });
                    break;
                }
            }
            // 4. 兜底：若资源刚好差一点，引导坊市免费礼或克制换阵
            if (list.Count < 2)
            {
                var st = MasterCatalog.GetCampaignStage(failedStageNum1Based);
                list.Add(new DefeatRescueSuggestion
                {
                    Title = $"一键切换【{MasterCatalog.CampName(st.RecommendedCamp)}克制阵容】",
                    SubDesc = st.BossHint,
                    ActionLabel = "前往编队",
                    TargetFeature = FeatureId.Deck,
                    TargetEntityId = -1,
                    EstimatedPowerGain = 150
                });
            }
            if (list.Count < 2)
            {
                list.Add(new DefeatRescueSuggestion
                {
                    Title = "前往坊市领每日免费碎片 / 观礼破冰箱",
                    SubDesc = "首观立送 10 片史诗名将碎片，快速突破战力瓶颈！",
                    ActionLabel = "前往坊市",
                    TargetFeature = FeatureId.Shop,
                    TargetEntityId = 0,
                    EstimatedPowerGain = 90
                });
            }
            if (list.Count > 2) list.RemoveRange(2, list.Count - 2);
            return list;
        }

        // ==================== 8. GM 内部验收指令执行 ====================

        public string ExecuteGmCommand(string cmd, int arg)
        {
            switch (cmd)
            {
                case "grant_coins": Progress.Coins += Math.Max(100, arg); break;
                case "grant_wood": Progress.Wood += Math.Max(100, arg); break;
                case "grant_scrolls": Progress.Scrolls += Math.Max(50, arg); break;
                case "grant_jade": Progress.Jade += Math.Max(100, arg); break;
                case "unlock_all_cards":
                    for (int i = 0; i < Progress.OwnedCards.Length; i++)
                    {
                        Progress.OwnedCards[i].Unlocked = true;
                        Progress.OwnedCards[i].Fragments += 25;
                    }
                    break;
                case "unlock_all_artifacts":
                    for (int i = 0; i < Progress.ArtifactLevels.Length; i++)
                        if (Progress.ArtifactLevels[i] <= 0) Progress.ArtifactLevels[i] = 1;
                    break;
                case "advance_stage":
                    Progress.HighestCampaignStage = Math.Min(60, Progress.HighestCampaignStage + Math.Max(1, arg));
                    break;
                case "unlock_all_ftue":
                    foreach (FeatureId f in Enum.GetValues(typeof(FeatureId)))
                        Progress.UnlockFeature(f);
                    Progress.TutorialDone = true;
                    break;
                case "force_next_day":
                    Progress.LastResetDayKey = 0;
                    DailyResetService.EnsureDailyReset(Progress, NowUtcSec, _rng);
                    break;
            }
            CommitMutation(MutationFlags.All);
            return $"GM 指令已生效：{cmd} ({arg})";
        }
    }
}
