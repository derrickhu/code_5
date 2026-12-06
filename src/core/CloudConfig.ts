import {
  DEFAULT_CLOUDBASE_ORIGIN,
  FALLBACK_CLOUDBASE_ORIGIN,
} from '@gp/publish-sdk';

/**
 * 《奶油捏捏消》(code_5 / gameKey: naiyou) 游戏专属云端与发行配置
 * - 独立微信小游戏 AppID：wxea7d98de649f5f58（AppSecret 严格仅驻留服务端 CloudBase publish-auth / game-analysis 环境变量）
 * - 通用 CloudBase 主备域名、publish-auth、analytics-ingest 与 GameManage 协议全部由统一包 @gp/publish-sdk 维护。
 */
export const APP_BUILD_VERSION = '2.0.1';
export const GAME_DISPLAY_NAME = '奶油捏捏消';
export const COPYRIGHT_OWNER = '深圳幸运呱科技有限公司';

/** 独立云端与本地主备双槽存档命名空间 */
export const SAVE_NAMESPACE = 'naiyou';
export const SAVE_PRIMARY_KEY = `${SAVE_NAMESPACE}_save_v1`;
export const SAVE_BACKUP_KEY = `${SAVE_NAMESPACE}_save_v1_bak`;
export const SAVE_CLOUD_META_KEY = `${SAVE_NAMESPACE}_cloud_meta_v1`;
export const SAVE_PENDING_WIPE_KEY = `${SAVE_NAMESPACE}_pending_wipe_v1`;

/** 统一登录主路径 gameKey（对齐 publish-auth 独立微信凭据 PUBLISH_WX_APPID_NAIYOU / SECRET） */
export const PUBLISH_AUTH_GAME_KEY = 'naiyou';

/** 旁路 GameManage gameKey（远程 GM 白名单 + 8 位短码 + 5 连点 6 位认领码） */
export const MANAGE_GAME_KEY = 'naiyou';

/** 经分事件独立 gameKey（已加入 analytics-ingest 白名单与 game-analysis 看板） */
export const ANALYTICS_GAME_KEY = 'naiyou';

/** 独立 CloudBase 云存档后端路径（已部署 naiyou-api + naiyou_playerData 集合） */
export const CLOUD_SAVE_PULL_PATH = `/${SAVE_NAMESPACE}-api/save/pull`;
export const CLOUD_SAVE_PUSH_PATH = `/${SAVE_NAMESPACE}-api/save/push`;
export const CLOUD_SAVE_WIPE_PATH = `/${SAVE_NAMESPACE}-api/save/wipe`;

/** 主备域名引用自统一包 @gp/publish-sdk */
export const CLOUD_PRIMARY_ORIGIN = DEFAULT_CLOUDBASE_ORIGIN;
export const CLOUD_FALLBACK_ORIGIN = FALLBACK_CLOUDBASE_ORIGIN;

export const SHARE_TITLE = '奶油捏捏消：戳爆透亮捏捏乐，3合1救出熟睡小猫！';
export const SHARE_TIMELINE_TITLE = '奶油捏捏消 · 奶油胶捏捏乐解压小游戏';
/** 随包内置的分享图（确保点击胶囊分享瞬间零延迟出图） */
export const SHARE_IMAGE_PATH = 'art/bg_home_shop.jpg';

export type RewardedAdPlacement =
  | 'victory_double'
  | 'crisis_revive'
  | 'booster_free'
  | 'checkin_double'
  | 'gacha_spin'
  | 'offline_double';

/**
 * 多广告位 ID 注册表（微信 ≥2 广告位统一由 AdAndShareService 传 multiton: true 创建独立实例）。
 * 流量主正式审批前留空字符串，审批后按位填入正式 adunit-xxx 即可零代码改动切换正式广告。
 */
export const REWARDED_AD_UNIT_IDS: Record<RewardedAdPlacement, string> = {
  victory_double: '',
  crisis_revive: '',
  booster_free: '',
  checkin_double: '',
  gacha_spin: '',
  offline_double: '',
};
