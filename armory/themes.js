const byName = new Map(
  itemEntries.filter(([, x]) => !x.eth).map(([id, x]) => [x.name, id]),
);
const etherealNames = new Map(
  itemEntries.filter(([, x]) => x.eth).map(([id, x]) => [x.name, id]),
);
const primaryShards = ["恐惧碎片", "憎恨裂片", "毁灭碎块"];
const weaponShards = ["罪恶污点", "痛楚精魂", "谎言渣滓", "苦痛残余"];
const shardPowers = {
  恐惧碎片: [
    "百杀触发火环",
    "冷却技能提高攻速和暴击",
    "三个技能冷却时强化火电伤害",
  ],
  憎恨裂片: ["提高近身群怪增伤", "击杀精英聚怪", "周围敌人少时加速"],
  毁灭碎块: [
    "消灭标记目标有几率回血",
    "施加标记获得移速",
    "火焰路径斩杀残血标记目标",
  ],
  罪恶污点: ["血池抵消精英词缀", "精英额外掉落进度球", "血池吸取进度球"],
  痛楚精魂: [
    "毒伤移速与冷却加成提高叠层上限",
    "提高目标受到的毒伤",
    "击杀伤害溅射",
  ],
  谎言渣滓: ["宠物命中叠加增伤", "致命伤害时保命", "击杀精英缩短冷却"],
  苦痛残余: ["冰伤冻结敌人", "高移速穿怪并击退", "暴击提高队伍攻速"],
};
const powerNotes = {
  旋风斩: "持续将附近的敌人拉到身边。",
  先祖之锤: "全方向攻击，每十次释放一次冲击波。",
  狂暴者之怒: "命中敌人累积层数，开启狂暴者之怒时消耗层数使敌人易伤。",
  天堂之拳: "自动降下天堂之拳，战马冲锋后触发更快。",
  天罚之剑: "落地召唤两名能施放奉献与天谴的大天使。",
  祝福之锤: "祝福之锤向附近敌人放电。",
  复仇: "开启复仇时发射火箭，蓄积时间越长，火箭越多。",
  扫射: "扫射时施放上一次使用的非引导型憎恨消耗技能。",
  集束箭: "集束箭改为可穿透的光束。",
  金钟破: "放置钟体，攻击钟体触发伤害。",
  百裂拳: "连续攻击使用第二段拳法并叠加伤害。",
  七相拳: "七相拳持续追击一个目标。",
  死亡新星: "连续命中积累灵体，后续施放时触发。",
  亡者大军: "附近敌人持续受到亡者大军攻击。",
  号令傀儡: "傀儡拾取并储存尸体，供尸体系技能使用。",
  蚀魂: "虫群同时附加蚀魂，食人鱼牵引受影响的敌人。",
  惧灵: "化为光环，使附近敌人易伤并降低其伤害。",
  僵尸巨兽: "周期性召唤巨尸与僵尸犬，献祭可增强宠物对目标的伤害。",
  风暴护甲: "充能后主动施放，释放强力闪电。",
  奥术之球: "周期性生成环绕的法球，施放时追加法球。",
  魔法飞弹: "一次发射十枚飞弹并获得追踪效果。",
};
const recommendations = {
  barbarian: {
    extra: "全能法戒",
    eth: "末日使者",
    passives: [
      "ruthless",
      "rampage",
      "nervesofsteel",
      "brawler",
      "boonofbulkathos",
    ],
    power: "狂暴者之怒",
  },
  crusader: {
    extra: "焚炉",
    eth: "救赎者",
    passives: [
      "finery",
      "holycause",
      "indestructible",
      "fervor",
      "lordcommander",
    ],
    power: "天堂之拳",
  },
  demonhunter: {
    extra: "要塞弩机",
    eth: "暴雪重炮",
    passives: ["ambush", "culltheweak", "awareness", "numbingtraps", "archery"],
    power: "复仇",
  },
  monk: {
    extra: "焚炉",
    eth: "巴图克的割喉爪",
    passives: [
      "beaconofytar",
      "harmony",
      "seizetheinitiative",
      "neardeathexperience",
      "determination",
    ],
    power: "金钟破",
  },
  necromancer: {
    extra: "莱勒娜的影镰",
    eth: "黑沼之锋",
    passives: [
      "finalservice",
      "spreadingmalediction",
      "standalone",
      "bloodispower",
      "overwhelmingessence",
    ],
    power: "亡者大军",
  },
  witchdoctor: {
    extra: "全能法戒",
    eth: "艾里欧克之针",
    passives: [
      "spiritvessel",
      "graveinjustice",
      "gruesomefeast",
      "confidenceritual",
      "piercetheveil",
    ],
    power: "惧灵",
  },
  wizard: {
    extra: "焚炉",
    eth: "巫师之刺",
    passives: [
      "audacity",
      "galvanizingward",
      "unstableanomaly",
      "evocation",
      "elementalexposure",
    ],
    power: "风暴护甲",
  },
};
function sanctify(b, focus) {
  const replace = (key, skill, rune) => {
    const i = b.active.findIndex((a) => a[0] === key);
    if (i >= 0) b.active[i] = [skill, rune];
  };
  const powers = {
    rend: "旋风斩",
    hammeroftheancients: "先祖之锤",
    blessedhammer: "祝福之锤",
    clusterarrow: "集束箭",
    impale: "扫射",
    multishot: "扫射",
    mystically: "百裂拳",
    cripplingwave: "百裂拳",
    explodingpalm: "七相拳",
    deathnova: "死亡新星",
    corpseexplosion: "号令傀儡",
    gargantuan: "僵尸巨兽",
    soulharvest: "蚀魂",
    spectralblade: "魔法飞弹",
    arcaneorb: "奥术之球",
  };
  let power = powers[focus] || recommendations[b.hero].power;
  if (power === "扫射") replace("vault", "strafe", "d");
  if (
    power === "天堂之拳" &&
    !b.active.some((a) => a[0] === "fistoftheheavens")
  ) {
    power = "天罚之剑";
    replace(
      focus === "condemn"
        ? "lawsofvalor"
        : focus === "slash"
          ? "bombardment"
          : "condemn",
      "fallingsword",
      "d",
    );
  }
  if (focus === "tempestrush") {
    power = "七相拳";
    replace("serenity", "sevensidedstrike", "d");
  }
  if (focus === "lashingtailkick") {
    power = "七相拳";
    replace("mantraofsalvation", "sevensidedstrike", "d");
  }
  if (power === "魔法飞弹") replace("spectralblade", "magicmissile", "c");
  if (power === "号令傀儡") replace("bonespear", "commandgolem", "d");
  if (power === "惧灵" && !b.active.some((a) => a[0] === "horrify"))
    replace(
      b.active.some((a) => a[0] === "bigbadvoodoo")
        ? "bigbadvoodoo"
        : "piranhas",
      "horrify",
      "a",
    );
  b.special = { slot: "11", power };
}
function shards(b, focus) {
  const cold = b.gear.some((g) => g.must.includes("dmgcol"));
  const pet = [
    "mystically",
    "skeletalmage",
    "gargantuan",
    "poisondart",
    "corpsespiders",
    "hydra",
    "armyofthedead",
    "condemn",
  ].includes(focus);
  const head = ["deathnova", "rend", "corpseexplosion"].includes(focus)
    ? "憎恨裂片"
    : focus === "hex"
      ? "毁灭碎块"
      : "恐惧碎片";
  const w = pet
    ? "谎言渣滓"
    : cold
      ? "苦痛残余"
      : focus === "slash"
        ? "罪恶污点"
        : "痛楚精魂";
  b.special = {
    head,
    weapon: w,
    headBonus: shardPowers[head][head === "毁灭碎块" ? 1 : 0],
    weaponBonus: shardPowers[w][w === "痛楚精魂" ? 2 : 0],
  };
  if (w === "痛楚精魂") {
    const g = b.gear[11];
    if (choices(b, g.id).includes("wpnpsn")) {
      g.must = g.must.filter((k) => !groups.weapon.includes(k));
      g.must.unshift("wpnpsn");
    }
  }
}
function useEthereal(b, focus) {
  const rec = recommendations[b.hero];
  const main = items[b.gear[11].id];
  // 武器套装与暗影的近战要求优先于替换无形武器。
  if (main.set || focus === "impale") return;
  const specialWeapon = {
    hungeringarrow: "末日投手",
    spiketrap: "末日投手",
    rapidfire: "末日投手",
    meteor: "宋满的教训",
    earthquake: "祖父",
    deathnova: "收魂者",
    bonespear: "黑手钥匙",
    spiritbarrage: "吉德宾",
    tempestrush: "碧玉爪",
  };
  const id = etherealNames.get(specialWeapon[focus] || rec.eth);
  if (b.hero === "crusader")
    b.passive = b.passive.map((k) => (k === "heavenlystrength" ? "fervor" : k));
  b.special = {
    power: focus === "slash" ? byName.get("焚炉") : b.gear[11].id,
    passive: rec.passives.find((k) => !b.passive.includes(k)),
  };
  b.gear[11] = priorities(b, 11, id);
}
function bonusPower(b, focus, free) {
  const alternatives = {
    rend: "焚炉",
    earthquake: "怒火回荡",
    hammeroftheancients: "焚炉",
    frenzy: "全能法戒",
    seismicslam: "力量指环",
    fistoftheheavens: "寅剑",
    heavensfury: "愤怒壁垒",
    sweepattack: "怒火回荡",
    impale: "要塞弩机",
    multishot: "要塞弩机",
    spiketrap: "残影之戒",
    clusterarrow: "黎明",
    hungeringarrow: "要塞弩机",
    rapidfire: "导能披肩",
    waveoflight: "京四郎之刃",
    mystically: "寅剑",
    explodingpalm: "寅剑",
    tempestrush: "怒火回荡",
    deathnova: "轮回镰刀",
    armyofthedead: "梅塞施密特的劫掠者",
    corpseexplosion: "梅塞施密特的劫掠者",
    skeletalmage: "寅剑",
    spiritbarrage: "舒克拉尼的胜利",
    hex: "寅剑",
    poisondart: "深渊挖掘裤",
    hydra: "焚炉",
    meteor: "焚炉",
    archon: "寅剑",
    energytwister: "焚炉",
  };
  const options = cubeOptions(b, 3);
  const candidates = [
    alternatives[focus],
    recommendations[b.hero].extra,
    "全能法戒",
    "寅剑",
    "怒火回荡",
    "虚幻长靴",
  ];
  return candidates
    .map((n) => byName.get(n))
    .find(
      (id) =>
        options.some(([k]) => k === id) && (!free || cubeType(items[id]) !== 1),
    );
}
function applyVariant(b) {
  const focus = templates[b.template].focus;
  switch (b.theme) {
    case "light":
      sanctify(b, focus);
      break;
    case "shard":
      shards(b, focus);
      break;
    case "ether":
      useEthereal(b, focus);
      break;
    case "shadow":
      b.cube[3] = bonusPower(b, focus, false);
      break;
    case "free": {
      const replaceable = [
        "古帕萨卫士护腕",
        "导能披肩",
        "天鹰斗衣",
        "岩石护手",
        "古内斯之面",
        "通冥腰带",
        "霜燃",
        "虚幻长靴",
        "朗斯洛的愚行",
        "德尔西尼的耻辱",
        "莫提克的手腕",
        "塔斯克与西奥",
        "先祖的怒火",
        "但提的束缚",
        "深渊挖掘裤",
        "佐伊的秘密",
        "蒙尘者绑腕",
      ];
      const idx = replaceable.includes(items[b.cube[1]].name)
        ? 1
        : [
              "全能法戒",
              "团结",
              "卡兰的智慧",
              "黄道黑曜石之戒",
              "残影之戒",
            ].includes(items[b.cube[2]].name)
          ? 2
          : -1;
      if (idx >= 0) {
        const extra = bonusPower(b, focus, true);
        if (extra && cubeType(items[extra]) !== idx) b.cube[idx] = extra;
      }
      break;
    }
  }
}
const streaks = [
  "15 · 爆炸小鸡",
  "30 · 冰霜新星",
  "50 · 尸雨",
  "100 · 能量气旋",
  "150 · 黑暗喷泉",
  "200 · 宝箱雨",
  "300 · 火环",
  "400 · 陨石雨",
  "500 · 天使降临",
  "1000 · 隐藏事件",
];
function variantText(b) {
  const t = templates[b.template],
    s = b.special;
  switch (b.theme) {
    case "conflict":
      return s.target ? "连杀目标 " + s.target : b.gems.filter(Boolean).join(" · ") || "选择连杀节点";
    case "light":
      return s.power
        ? `${slots[s.slot] || "待选部位"}圣化 · ${s.power}`
        : "选择圣化部位与威能";
    case "shard":
      return `头盔 · ${s.head || "待选"}　武器 · ${s.weapon || "待选"}`;
    case "shadow":
      return `第四萃取 · ${items[b.cube[3]]?.name || "待选"}`;
    case "free":
      return `自由萃取 · ${b.cube.map((id) => items[id]?.name || "空位").join(" / ")}`;
    case "ether":
      return items[b.gear[11].id]?.eth
        ? `${items[b.gear[11].id].name} · ${items[s.power]?.name || "待选威能"}`
        : "保留原武器联动 · 可手选无形";
    default:
      return (
        heroes[b.hero].skills[t.focus][0] + " · " + items[t.items[11]].name
      );
  }
}
function variantNote(b) {
  const t = templates[b.template];
  if (b.theme === "light" && b.special.power === "亡者大军")
    return "圣化威能会自动攻击附近敌人，即便技能栏没有装备亡者大军也可触发。";
  if (b.theme === "light") return powerNotes[b.special.power] || "";
  if (b.theme === "ether")
    return items[b.gear[11].id]?.eth
      ? "附加威能与被动是期望掉落组合。无形武器不可附魔，词条仅作筛选偏好。"
      : "双件套武器或暗影的近战加成依赖原武器。手动改用无形武器时需重新调整联动。";
  if (b.theme === "free") {
    const removed = t.cube
      .filter((k) => !b.cube.includes(k))
      .map((k) => items[k].name);
    return removed.length
      ? "相比基础流派，已让出 " +
          removed.join("、") +
          " 的位置，可按生存和输出需求换回。"
      : "保留基础流派的核心联动。三个位置均可跨类别更换。";
  }
  if (b.theme === "conflict")
    return "首领战耗时较长时，可用受罚者之灾叠加单体伤害。速刷能连续击杀精英时，可考虑强者之灾。";
  if (b.theme === "shard" && b.special.weapon === "痛楚精魂")
    return "痛楚精魂需要毒伤触发，留意武器的毒性伤害词条。";
  return "";
}
function changeTheme(b, key, custom, adapt) {
  if (b.theme === key && b.custom === custom) return;
  const baseline = fromTemplate(b.template, b),
    target = fromTemplate(b.template, { theme: key, custom });
  const same = (a, c) => JSON.stringify(a) === JSON.stringify(c);
  // 仅自动替换沿用模板的配置，优先保留手动调整。
  for (const field of ["active", "passive", "gems"]) {
    if (adapt && same(b[field], baseline[field])) b[field] = target[field];
  }
  if (adapt && same(b.gear[0], baseline.gear[0])) b.gear[0] = target.gear[0];
  const autoGear =
    adapt &&
    same(b.gear[11], baseline.gear[11]) &&
    same(b.gear[12], baseline.gear[12]);
  if (autoGear || items[b.gear[11].id]?.eth)
    b.gear[11] = autoGear
      ? target.gear[11]
      : priorities(b, 11, templates[b.template].items[11]);
  b.theme = key;
  b.custom = custom;
  b.seasonNote = "";
  if (b.gear[12].id && !canEquip(b, 12, b.gear[12].id))
    b.gear[12] = priorities(b, 12, "");
  b.special = adapt ? target.special : {};
  if (key === "ether" && !items[b.gear[11].id]?.eth) b.special = {};
  if (key === "light" && !b.gear[11].id) delete b.special.slot;
  const old = b.cube;
  b.cube = cubeLabels(b).map(() => "");
  function insert(id) {
    if (!id || b.cube.includes(id) || b.gear.some((g) => g.id === id)) return;
    const i = key === "free" ? b.cube.indexOf("") : cubeType(items[id]);
    if (i >= 0 && !b.cube[i]) b.cube[i] = id;
    else if (key === "shadow" && !b.cube[3]) b.cube[3] = id;
  }
  if (!adapt || !same(old, baseline.cube))
    old.slice(0, key === "shadow" ? 4 : 3).forEach(insert);
  if (adapt) target.cube.forEach(insert);
  if (b.theme === "ether" && b.cube.includes(b.special.power))
    delete b.special.power;
}
