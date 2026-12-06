export type PetColor = 'pink' | 'blue' | 'gold' | 'mint' | 'purple';

export const ALL_PET_COLORS: readonly PetColor[] = ['pink', 'blue', 'gold', 'mint', 'purple'] as const;

export const COLOR_META: Record<
  PetColor,
  {
    label: string;
    shortColor: string;
    hex: number;
    darkHex: number;
    css: string;
    glowCss: string;
    petAsset: string;
    blasterAsset: string;
    crownAsset: string;
  }
> = {
  pink: {
    label: '草莓猫',
    shortColor: '粉',
    hex: 0xff6b9d,
    darkHex: 0xa6194d,
    css: '#ff6b9d',
    glowCss: 'rgba(255, 107, 157, 0.58)',
    petAsset: 'pet_pink_cat',
    blasterAsset: 'blaster_pink',
    crownAsset: 'blaster_lv2_pink',
  },
  blue: {
    label: '蓝莓兔',
    shortColor: '蓝',
    hex: 0x4db5ff,
    darkHex: 0x0f5699,
    css: '#4db5ff',
    glowCss: 'rgba(77, 181, 255, 0.58)',
    petAsset: 'pet_blue_bunny',
    blasterAsset: 'blaster_blue',
    crownAsset: 'blaster_lv2_blue',
  },
  gold: {
    label: '布丁鸭',
    shortColor: '黄',
    hex: 0xffbe2e,
    darkHex: 0x995800,
    css: '#ffbe2e',
    glowCss: 'rgba(255, 190, 46, 0.58)',
    petAsset: 'pet_gold_duck',
    blasterAsset: 'blaster_gold',
    crownAsset: 'blaster_lv2_gold',
  },
  mint: {
    label: '抹茶熊',
    shortColor: '绿',
    hex: 0x3ad195,
    darkHex: 0x0e6e48,
    css: '#3ad195',
    glowCss: 'rgba(58, 209, 149, 0.58)',
    petAsset: 'pet_mint_bear',
    blasterAsset: 'blaster_mint',
    crownAsset: 'blaster_lv2_mint',
  },
  purple: {
    label: '香芋猫',
    shortColor: '紫',
    hex: 0xa86eff,
    darkHex: 0x521d9e,
    css: '#a86eff',
    glowCss: 'rgba(168, 110, 255, 0.58)',
    petAsset: 'pet_purple_taro',
    blasterAsset: 'blaster_purple',
    crownAsset: 'blaster_lv2_purple',
  },
};

export type BlasterLevel = 1 | 2 | 3;

export type BoosterType = 'bonus_slot' | 'rainbow_clear' | 'shuffle_queue' | 'vip_airlift' | 'rescue_revive';

export type GridDir = 'up' | 'down' | 'left' | 'right';

export type ArenaThemeId =
  | 'strawberry_garden'
  | 'sakura_street'
  | 'seasalt_beach'
  | 'snow_pudding'
  | 'aurora_starlight';

export type GamePhase = 'title' | 'playing' | 'won' | 'crisis';

/** Long-term Extensibility Slot #2a: tag-based node modifiers (zero main-loop rewrites for Ch.7+). */
export type NodeModifier = 'ice_shell' | 'rainbow_charge' | 'color_switch' | 'key_carrier' | 'bomb_timer';

/** Long-term Extensibility Slot #2b: extensible blaster traits. */
export type BlasterTrait = 'normal' | 'mystery' | 'ribbon_pair' | 'padlocked' | 'counter_lock';

/** 6 Distinct Patisserie Track Topologies (classic Zuma path escalation across L1..L30!) */
export type TrackLayoutId =
  | 'classic_s_tray'
  | 'tight_spiral'
  | 'heart_loop'
  | 'twin_serpent'
  | 'figure_eight'
  | 'star_fiesta';

export interface TrackTopology {
  id: TrackLayoutId;
  name: string;
  paths: Array<readonly Vec2[]>;
  goal: Vec2;
  /** Optional normalized [startFrac, endFrac] whipped-cream tunnel arch segments where pets duck under cover! */
  tunnelZones?: Array<[number, number]>;
}

/** Long-term Extensibility Slot #3: 1-minute remote hotfix override per level. */
export interface LevelRemoteOverride {
  speedMul?: number;
  frozenSlots?: number;
  extraCoins?: number;
}

export type LevelRole = 'warmup' | 'flow' | 'pressure' | 'boss' | 'fiesta';

export interface Vec2 {
  x: number;
  y: number;
}

export interface SplineSample {
  x: number;
  y: number;
  angle: number;
  dist: number;
}

export interface SquishyNode {
  id: number;
  color: PetColor;
  isBoss: boolean;
  modifiers: NodeModifier[];
  hp: number;
  maxHp: number;
  /** Hits taken since last boss color switch */
  bossHitsTaken: number;
  /** True once a Boss drops below 50% HP and enters Enrage Surge! */
  bossEnraged?: boolean;
  /** Optional countdown (sec) for Ticking Cream Bomb pets: kill early for 2-dmg chain blast, ignore -> +165px surge! */
  bombTimer?: number;
  bombMaxTimer?: number;
  /** Distance along the spline in px (0 = entry, pathLength = kitten bubble). */
  dist: number;
  /** Visual smooth distance (for elastic catch-up when chain compresses). */
  visualDist: number;
  /** Remaining hit-flash timer in seconds. */
  hitFlash: number;
  /** Soft-body squash spring impulse (-1..1). */
  squashAmp: number;
  squashPhase: number;
  /** Blink cycle phase offset. */
  blinkSeed: number;
}

export interface ActiveBlaster {
  id: number;
  slotIndex: number;
  color: PetColor;
  level: BlasterLevel;
  ammo: number;
  maxAmmo: number;
  /** Optional per-color exact shot budget for Lv.3 Rainbow Unicorn (preserves strict 1:1 per-color conservation!) */
  colorPool?: Partial<Record<PetColor, number>>;
  fireCooldown: number;
  recoil: number;
  popIn: number;
  aimAngle: number;
}

export interface QueueBlaster {
  id: number;
  color: PetColor;
  ammo: number;
  trait: BlasterTrait;
  /** True while buried under another blaster in a mystery wrapper (`?`). */
  mysteryHidden: boolean;
  /** If true, this blaster is ribbon-tied to the item directly behind it (`col[1]`) and deploys as a twin pair (+2 ammo each). */
  ribbonLinkedNext: boolean;
  /** If true, locked by golden chains until a `key_carrier` monster on the track is popped! */
  padlocked?: boolean;
  /** If > 0, locked by a caramel counter-latch; decrements each time ANY other column deploys a cannon! */
  unlockAfterDeploys?: number;
}

/** 2D Arrow-Unblocking Grid Cannon (v2.0.0 Core Engine — Bus Fever × Dragon Out × Pixel Flow!) */
export interface GridCannonSpec {
  id?: number;
  color: PetColor;
  ammo: number;
  row: number;
  col: number;
  dir: GridDir;
  /** 1 = 1x1 nimble cannon, 2 = 2-cell elongated twin-barrel heavy cannon along its axis */
  length: 1 | 2;
  mysteryHidden?: boolean;
  /** Ice block countdown (e.g. 3 -> 2 -> 1 -> shatter on every other cannon deployed!) */
  iceCount?: number;
  /** Optional partner spec index/id for glowing Energy Linked Twin pair (Pixel Flow style!) */
  linkedSpecIndex?: number;
  /** Golden padlock unlocked by popping a `key_carrier` monster on the upper track */
  padlocked?: boolean;
}

export interface GridCannon {
  id: number;
  color: PetColor;
  ammo: number;
  row: number;
  col: number;
  dir: GridDir;
  length: 1 | 2;
  mysteryHidden: boolean;
  iceCount: number;
  linkedId: number | null;
  padlocked: boolean;
  /** Visual spring animation when tapped while blocked (0..1 decaying) */
  bumpAnim: number;
  /** Visual pop-in animation when spawned from a garage or unlocked (0..1 decaying) */
  spawnAnim: number;
}

export interface GridGarageSpec {
  row: number;
  col: number;
  dir: GridDir;
  queue: Array<{ color: PetColor; ammo: number; length?: 1 }>;
}

export interface GridGarage {
  id: number;
  row: number;
  col: number;
  dir: GridDir;
  queue: Array<{ color: PetColor; ammo: number }>;
  pulseAnim: number;
}

export interface GridPuzzleSpec {
  rows: number;
  cols: number;
  cannons: GridCannonSpec[];
  garages?: GridGarageSpec[];
}

export interface BubbleShot {
  id: number;
  color: PetColor;
  level: BlasterLevel;
  isRainbow: boolean;
  fromSlot: number;
  targetId: number;
  startX: number;
  startY: number;
  targetX: number;
  targetY: number;
  elapsed: number;
  duration: number;
  damage: number;
}

export interface WaveItemSpec {
  color: PetColor;
  isBoss?: boolean;
  hp?: number;
  modifiers?: NodeModifier[];
  bombTimer?: number;
}

export interface QueueItemSpec {
  color: PetColor;
  ammo: number;
  mystery?: boolean;
  ribbonLinkedNext?: boolean;
  padlocked?: boolean;
  unlockAfterDeploys?: number;
}

export interface LevelSpec {
  id: number;
  chapter: number;
  chapterName: string;
  role: LevelRole;
  trackId?: TrackLayoutId;
  themeId?: ArenaThemeId;
  title: string;
  subtitle: string;
  colors: PetColor[];
  columnCount: 3 | 4;
  baseSpeed: number;
  nodeSpacing: number;
  frozenSlots: number;
  bossColorSwitch: boolean;
  wave: WaveItemSpec[];
  columns: QueueItemSpec[][];
  /** v2.0.0 2D Arrow-Unblocking Cannon Grid Puzzle (primary battle mode!) */
  gridPuzzle?: GridPuzzleSpec;
  rewardCharmId?: string;
  rewardStars: number;
  rewardCoins: number;
  tip: string;
}

export interface DiyCharmSpec {
  id: string;
  name: string;
  subtitle: string;
  asset: string;
  unlockLevel: number;
  flavor: string;
}

export interface WorkshopBuffs {
  /** Retained at 0 under strict 1:1 ammo conservation (zero phantom ammo!) */
  lv2MergeBonusAmmo: number;
  lv2FireRateMul: number;       // 1.0 -> 0.72 (faster Lv.2 Crown Gatling!)
  lv3FireRateMul: number;       // 1.0 -> 0.72 (faster Lv.3 Unicorn!)
  dangerSlowdownFactor: number; // 0.72 -> 0.60
  openingLuckyChance: number;   // 0 -> 0.28
}

export type SimEvent =
  | { type: 'deploy'; slotIndex: number; color: PetColor; columnIndex: number; ribbonPair?: boolean }
  | { type: 'hold_change'; action: 'stash' | 'return' | 'swap'; slotIndex: number; color: PetColor }
  | { type: 'focus_target'; nodeId: number; x: number; y: number; color: PetColor; isBoss: boolean }
  | { type: 'fire'; slotIndex: number; color: PetColor; level: BlasterLevel; shotId: number }
  | {
      type: 'hit';
      nodeId: number;
      x: number;
      y: number;
      color: PetColor;
      isBoss: boolean;
      killed: boolean;
      combo: number;
      damage?: number;
      isCrit?: boolean;
      isSplash?: boolean;
    }
  | { type: 'ice_crack'; nodeId: number; x: number; y: number; color: PetColor }
  | { type: 'rainbow_charge'; slotIndex: number; x: number; y: number; bonusAmmo: number }
  | { type: 'boss_color_switch'; nodeId: number; x: number; y: number; newColor: PetColor }
  | { type: 'boss_enrage'; nodeId: number; x: number; y: number }
  | { type: 'key_unlock'; columnIndex: number; cannonId?: number; fromX: number; fromY: number; color: PetColor }
  | { type: 'bomb_defuse'; x: number; y: number; splashKills: number }
  | { type: 'bomb_explode'; x: number; y: number; pushPx: number }
  | { type: 'col_lock_tick'; columnIndex: number; remaining: number; unlocked: boolean }
  | { type: 'grid_slide'; cannonId: number; fromRow: number; fromCol: number; dir: GridDir; length: 1 | 2; color: PetColor; targetSlot: number; toVip?: boolean }
  | { type: 'grid_blocked'; cannonId: number; blockerId: number | null; reason: 'blocked' | 'ice' | 'padlock' | 'slots_full' }
  | { type: 'grid_ice_crack'; cannonId: number; remaining: number; shattered: boolean }
  | { type: 'grid_mystery_open'; cannonId: number; color: PetColor }
  | { type: 'grid_garage_spawn'; garageId: number; cannonId: number; color: PetColor }
  | { type: 'slot_jam'; active: boolean }
  | { type: 'frost_shatter'; slotIndex: number; byMerge: boolean }
  | { type: 'mystery_reveal'; columnIndex: number; color: PetColor }
  | {
      type: 'merge';
      targetSlot: number;
      consumedSlots: number[];
      newLevel: BlasterLevel;
      color: PetColor;
      freedSlots: number;
      bonusAmmo: number;
      damagePerShot: number;
      shatteredFrost: boolean;
    }
  | { type: 'blaster_empty'; slotIndex: number; color: PetColor }
  | { type: 'booster'; booster: BoosterType }
  | { type: 'danger'; ratio: number }
  | { type: 'chain_rollback'; x: number; y: number; pullbackPx: number; sameColorSnap: boolean }
  | { type: 'win'; levelId: number; starsEarned: number; coinsEarned: number; unlockedCharmId?: string }
  | { type: 'crisis'; levelId: number }
  | { type: 'squish_poke'; nodeId: number; x: number; y: number; color: PetColor }
  | { type: 'pity_blessing'; levelId: number };

/** Long-term Extensibility Slot #1: schemaVersion + ext bag for lossless cloud/local migrations. */
export interface SaveData {
  schemaVersion: number;
  version: number;
  updatedAt: number;
  unlockedLevel: number;
  currentLevel: number;
  stars: number;
  /** Per-level best star rating (1..3) for 30-level campaign map */
  levelStars: Record<string, number>;
  coins: number;
  blasterChargeLv: number; // 1..15
  kittenNestLv: number;    // 1..15
  /** Tactical battle booster inventory */
  boosters: {
    vip_airlift: number;
    shuffle_queue: number;
    rainbow_clear: number;
    bonus_slot: number;
  };
  /** 7-day sweet sign-in state */
  checkInDay: number;       // 0..7 claimed count
  lastCheckInDate: string;  // YYYY-MM-DD
  /** Daily quests state */
  dailyQuestDate: string;
  dailyProgress: {
    pops: number;
    merges: number;
    wins: number;
    workshop: number;
  };
  dailyClaimedIds: string[];
  /** Daily bubble gacha state */
  dailyGachaDate: string;
  dailyGachaFreeUsed: boolean;
  dailyGachaAdCount: number;
  /** Daily Special Challenge Trials (Tab 4 independent gameplay mode!) */
  dailyChallengeDate: string;
  dailyChallengeClearedIds: string[];
  unlockedCharms: string[];
  ownedDecorIds: string[];
  equippedDecorId: string;
  lastOfflineClaimAt: number;
  consecutiveFailsByLevel: Record<string, number>;
  bgmMuted: boolean;
  sfxMuted: boolean;
  totalPopped: number;
  totalMerges: number;
  playerShortCode: string;
  /** Tracks first-entry contextual welcome guides & home unlock pointer bubbles. */
  seenGuides: Record<string, boolean>;
  ext: Record<string, unknown>;
}
