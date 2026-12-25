const { heroes, items, templates, sets, stats, groups, gems, royal, ladder } =
  catalog;
const { cn, cnHistory } = catalog;
const profiles = new Map([...cn, ...ladder].map((row) => [row.profile, row]));
function sourceProfile(b) {
  const row = profiles.get(b.profile);
  return row?.template === b.template ? row : null;
}
const portraitIndex = {
  demonhunter: -1,
  barbarian: 0,
  crusader: 1,
  wizard: 2,
  monk: 3,
  witchdoctor: 4,
  necromancer: 5,
};
const classOrder = Object.keys(portraitIndex);
const slots =
  "头部 肩部 胸甲 手套 护腕 腰带 裤子 靴子 项链 戒指Ⅰ 戒指Ⅱ 主手 副手".split(
    " ",
  );
const slotIds =
  "head shoulders torso hands wrists waist legs feet neck finger finger mainhand offhand".split(
    " ",
  );
const themes = {
  conflict: [
    "永恒之战",
    "连杀叠加移速与伤害。150 杀触发喷泉、400 杀召唤陨石、500 杀召唤天使。冲层时可按连杀节奏调整受罚者之灾和精英战配置。",
  ],
  light: ["圣光召唤", "选一件传奇或套装装备圣化，再选一项职业专属威能。"],
  shadow: [
    "奈非天之影",
    "魔盒增加一个不限类别的第四萃取位，点击圣坛或水晶塔时随机召唤一个同职业暗影分身，最多持续一分钟。",
  ],
  ether: ["无形追忆", "主手可选职业无形武器。记录它附带的传奇威能和额外被动。"],
  free: ["禁忌档案", "魔盒的三个位置都能选择任意类别的可萃取威能。"],
  shard: [
    "地狱魔王",
    "头盔和武器可分别镶嵌一枚主要和次要灵魂碎片，用地狱熔炉余烬升至三级。记得为两个部位保留镶孔。",
  ],
  normal: ["常规配装", "使用常规装备与三个分类魔盒位。"],
  custom: ["自定义主题", "填写主题名称和本赛季的搭配要点。"],
};
const themeName = (b) => (b.theme === "custom" ? b.custom : themes[b.theme][0]);
const weapon = (x) => ["onehand", "twohand"].includes(x?.slot);
const groupKeys = [
  "weapon",
  "elemental",
  "resistany",
  "mainstat",
  "skill",
  "onhit",
  "lifeper",
];
const exclusive = (k) => groupKeys.find((g) => groups[g].includes(k)) || k;
const allowed = (list, hero) => !list.length || list.includes(hero);
const itemEntries = Object.entries(items);
function canEquip(b, j, id) {
  const x = items[id];
  if (!x || !allowed(x.heroes, b.hero) || (x.eth && b.theme !== "ether"))
    return false;
  if (j === 11) return weapon(x);
  if (j !== 12) return x.slot === slotIds[j];
  const main = items[b.gear[11].id];
  if (x.eth || id === b.gear[11].id) return false;
  if (main?.slot === "twohand")
    return (
      (b.hero === "demonhunter" && x.type === "quiver") ||
      (b.hero === "crusader" && x.slot === "offhand")
    );
  if (x.slot === "offhand") return true;
  if (x.slot !== "onehand") return false;
  return (
    ["barbarian", "monk"].includes(b.hero) ||
    (b.hero === "demonhunter" &&
      x.type === "handcrossbow" &&
      (!main || ["handcrossbow", "repeatingcrossbow"].includes(main.type)))
  );
}
function cubeType(x) {
  return weapon(x) || x.slot === "offhand"
    ? 0
    : ["finger", "neck"].includes(x.slot)
      ? 2
      : 1;
}
const cubeLabels = (b) =>
  b.theme === "free"
    ? ["不限类别", "不限类别", "不限类别"]
    : ["武器", "护甲", "饰品", ...(b.theme === "shadow" ? ["额外"] : [])];
function cubeOptions(b, i) {
  return itemEntries.filter(
    ([id, x]) =>
      x.power &&
      !x.eth &&
      !(b.theme === "ether" && b.special.power === id) &&
      allowed(x.heroes, b.hero) &&
      (i === 3 || b.theme === "free" || cubeType(x) === i) &&
      !b.cube.some((key, n) => key === id && n !== i) &&
      !b.gear.some((g) => g.id === id),
  );
}
function choices(b, id) {
  const available = (items[id]?.aff || []).flatMap((k) => groups[k] || [k]);
  return [...new Set(available)].filter(
    (k) =>
      stats[k] &&
      allowed(stats[k][2], b.hero) &&
      (!groups.mainstat.includes(k) ||
        (heroes[b.hero] || followers[b.hero]).main === k),
  );
}
function priorities(b, j, id) {
  const valid = choices(b, id),
    must = [],
    alt = [];
  if (!id) return { id: "", must, alt };
  const profile = sourceProfile(b);
  const preferred = profile?.items[j] === id && profile.priorities[j];
  const priority = templates[b.template].priority[j];
  let rows = priority;
  if (preferred) {
    rows = preferred.map((key) => [key]);
    if (!profile.shared)
      rows.push(...priority.filter(([key]) => stats[key][1]));
  }
  for (const row of rows) {
    const candidates = row.filter((k) => valid.includes(k));
    if (!candidates.length) continue;
    const first = candidates.shift();
    if (!must.some((k) => exclusive(k) === exclusive(first))) must.push(first);
    else alt.push(first);
    alt.push(...candidates);
  }
  if (
    b.theme === "shard" &&
    j === 0 &&
    valid.includes("sockets") &&
    !must.includes("sockets")
  ) {
    const main = must.filter((k) => !stats[k][1]);
    if (main.length >= 4) {
      const replace = main.at(-1);
      must.splice(must.indexOf(replace), 1);
      alt.unshift(replace);
    }
    must.unshift("sockets");
  }
  if (
    id !== templates[b.template].items[j] &&
    weapon(items[id]) &&
    !must.includes("sockets") &&
    valid.includes("sockets")
  )
    must.push("sockets");
  return { id, must, alt: [...new Set(alt)].filter((k) => !must.includes(k)) };
}
// Resolve grouped alternatives against the current rolls, including reversed swaps.
function alternateTarget(actor, slot, key) {
  const gear = actor.gear[slot];
  const conflicts = gear.must.filter((old) => exclusive(old) === exclusive(key));
  if (conflicts.length) {
    const old = conflicts[0];
    return { old, conflict: conflicts.length > 1 || stats[old][1] !== stats[key][1] };
  }
  const priority = templates[actor.template]?.priority[slot] || [];
  const matches = gear.must.filter((old) => stats[old][1] === stats[key][1] &&
    priority.some((row) => row.includes(key) && row.includes(old)));
  return { old: matches.length === 1 ? matches[0] : null, conflict: false };
}

function alternateLabel(actor, slot, key) {
  const { old, conflict } = alternateTarget(actor, slot, key);
  const name = stats[key][0];
  if (conflict) return name + "（与" + stats[old][0] + "互斥）";
  if (old) return stats[old][0] + " → " + name;
  return name + (stats[key][1] ? "（次要自选）" : "（主要自选）");
}

function fromProfile(row) {
  const b = fromTemplate(row.template, row);
  b.profile = row.profile;
  b.name = row.name;
  b.gear = row.items.map((id, j) => priorities(b, j, id));
  b.active = row.active.map((pair) => [...pair]);
  b.passive = [...row.passive];
  b.cube = [...row.cube];
  b.gems = [...row.gems];
  if (row.companion) {
    const mode = row.activity === "小秘境" ? "farm" : "push";
    b.follower = makeFollower("enchantress", mode);
    b.follower.gear = row.companion.map((id, j) =>
      followerStats(b.follower, j, id),
    );
  } else if (row.activity === "小秘境") {
    b.follower = makeFollower(b.follower.hero, "farm");
  }
  return b;
}
function fromTemplate(
  i,
  season = { theme: "conflict", custom: "" },
  blank = false,
) {
  const t = templates[i];
  const b = {
    id: "",
    hero: t.hero,
    name: blank ? "自定义配装" : t.name,
    template: i,
    gear: [],
    cube: blank ? ["", "", ""] : [...t.cube],
    gems: blank ? ["", "", ""] : [...t.gems],
    active: t.active.map((pair) => (blank ? ["", ""] : [...pair])),
    passive: blank ? ["", "", "", ""] : [...t.passive],
    notes: "",
    seasonNote: "",
    special: {},
    theme: season.theme,
    custom: season.custom || "",
  };
  b.gear = t.items.map((id, j) => priorities(b, j, blank ? "" : id));
  if (b.theme === "shadow") b.cube.push("");
  if (!blank) applyVariant(b);
  b.follower = blank ? null : defaultFollower(b);
  return b;
}
function validate(b) {
  const strings = (a, n) =>
    Array.isArray(a) && a.length === n && a.every((x) => typeof x === "string");
  if (
    !b ||
    !validUpload(b.upload) ||
    !Number.isInteger(b.template) ||
    !templates[b.template] ||
    b.hero !== templates[b.template].hero ||
    typeof b.theme !== "string" ||
    !Object.hasOwn(themes, b.theme) ||
    (b.follower != null && !validFollower(b.follower)) ||
    ![b.name, b.notes, b.custom, b.seasonNote].every(
      (x) => typeof x === "string",
    ) ||
    !b.name.trim() ||
    !Array.isArray(b.gear) ||
    b.gear.length !== 13 ||
    !b.special ||
    typeof b.special !== "object" ||
    Array.isArray(b.special) ||
    !Object.values(b.special).every((x) => typeof x === "string")
  )
    return false;
  if (
    !strings(b.cube, cubeLabels(b).length) ||
    !b.cube.every((id) => !id || Object.hasOwn(items, id)) ||
    !strings(b.gems, 3) ||
    !b.gems.every((x) => !x || gems.includes(x))
  )
    return false;
  const h = heroes[b.hero];
  if (
    !strings(b.passive, 4) ||
    !b.passive.every((k) => !k || Object.hasOwn(h.passive, k)) ||
    !Array.isArray(b.active) ||
    b.active.length !== 6 ||
    !b.active.every(
      (a) =>
        strings(a, 2) &&
        (!a[0] || Object.hasOwn(h.skills, a[0])) &&
        (!a[1] || (a[0] && Object.hasOwn(h.skills[a[0]][1], a[1]))),
    )
  )
    return false;
  return b.gear.every(
    (g) =>
      g &&
      typeof g.id === "string" &&
      (!g.id || Object.hasOwn(items, g.id)) &&
      [g.must, g.alt].every(
        (arr) =>
          Array.isArray(arr) &&
          arr.every((k) => typeof k === "string" && Object.hasOwn(stats, k)),
      ),
  );
}
function setProgress(b) {
  const counts = {};
  for (const { id } of b.gear) {
    const set = items[id]?.set;
    if (set && sets[set]) counts[set] = (counts[set] || 0) + 1;
  }
  const ring = b.cube?.includes(royal) || b.gear.some((g) => g.id === royal);
  return Object.entries(counts)
    .map(([key, n]) => {
      const [name, tiers] = sets[key];
      const max = Math.max(...tiers, 2);
      const bonus = n >= 2 && n < max && ring ? 1 : 0;
      return { name, n, bonus, max };
    })
    .sort((a, b) => b.max - a.max);
}

function migrateBuild(entry) {
  const result = { ...entry };
  delete result.season;
  if (result.follower === undefined) result.follower = null;
  return result;
}

function validUpload(row) {
  return (
    !row ||
    (Number.isFinite(row.captured) &&
      typeof row.player === "string" &&
      Object.hasOwn(themes, row.theme) &&
      Array.isArray(row.items) &&
      row.items.length === 13 &&
      Array.isArray(row.observed) &&
      row.observed.length === 13 &&
      row.observed.every(
        (list) =>
          Array.isArray(list) &&
          list.every(
            (key) => typeof key === "string" && Object.hasOwn(stats, key),
          ),
      ))
  );
}
