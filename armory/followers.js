const { followers } = catalog;
const companionSlots = [...slots, "专属物品"];
const followerModes = { push: "大秘境冲层", farm: "小秘境速刷" };
const companionKits = {
  templar: {
    weapon: "雷霆之怒，逐风者的祝福之刃",
    skills: [0, 2, 4, 7],
    tip: "治愈与守护提高容错。主属性选力量，优先冷却缩减和格挡。",
  },
  enchantress: {
    weapon: "沙漠之王",
    skills: [1, 3, 4, 7],
    tip: "预知协调提供冷却缩减。若冷却已经足够，可改用伤害增效。主属性选智力。",
  },
  scoundrel: {
    weapon: "暴雪重炮",
    skills: [0, 3, 4, 7],
    tip: "利用夜幕创造暴击窗口，按需改用消失保命。主属性选敏捷。",
  },
};
function followerCanEquip(f, j, id) {
  const x = items[id];
  if (!x || x.eth || !allowed(x.heroes, f.hero)) return false;
  if (j === 13) return x.slot === "follower";
  if (j === 11) return weapon(x) && x.heroes.includes(f.hero);
  if (j === 12) return f.hero === "templar" && x.type === "shield";
  return x.slot === slotIds[j] && !x.heroes.length;
}
function followerStats(f, j, id) {
  const valid = choices(f, id),
    main = followers[f.hero].main;
  const order = [
    main,
    "sockets",
    ...(f.hero === "templar" ? ["cdr", "block"] : []),
    "ias",
    "weaponias",
    "vit",
    "resall",
    "armor",
    "life",
    "chc",
    "chd",
    "lph",
    "wpnlit",
    "regen",
    "ms",
  ];
  const must = order.filter((k) => valid.includes(k)).slice(0, 4);
  const alt = order
    .filter((k) => valid.includes(k) && !must.includes(k))
    .slice(0, 2);
  must.push(
    ...["pickup", "ccr", "meleedef", "rangedef", "laek"]
      .filter((k) => valid.includes(k))
      .slice(0, 2),
  );
  return { id, must, alt };
}
function makeFollower(hero, mode) {
  const kit = companionKits[hero],
    data = followers[hero];
  const names =
    mode === "push"
      ? [
          "李奥瑞克的王冠",
          "赋归肩垫",
          "天鹰斗衣",
          "礼赞手套",
          "复仇者护腕",
          "谢尔曼的缠腰",
          "凯恩的法裤",
          "攀冰者",
          "时光流韵",
          "神目指环",
          "团结",
        ]
      : [
          "贤者之巅",
          "赋归肩垫",
          "黄金之肤",
          "礼赞手套",
          "复仇者护腕",
          "贤者腰带",
          "凯恩的法裤",
          "凯恩的旅鞋",
          "时光流韵",
          "皇家华戒",
          "贪婪之戒",
        ];
  const ids = names
    .concat(kit.weapon, hero === "templar" ? "折射成冰" : "")
    .map((n) => (n ? byName.get(n) : ""));
  ids.push(data.relics[0]);
  const f = { hero, mode, skills: [...kit.skills], gear: [] };
  if (mode === "farm") f.skills[3] = hero === "scoundrel" ? 7 : 6;
  f.gear = ids.map((id, j) => followerStats(f, j, id));
  return f;
}
function defaultFollower(b) {
  const hero = ["barbarian", "crusader"].includes(b.hero)
    ? "templar"
    : b.hero === "demonhunter"
      ? "scoundrel"
      : "enchantress";
  return makeFollower(hero, "push");
}
function validFollower(f) {
  if (
    !f ||
    !Object.hasOwn(followers, f.hero) ||
    !Object.hasOwn(followerModes, f.mode) ||
    !Array.isArray(f.skills) ||
    f.skills.length !== 4 ||
    !f.skills.every((k, j) => Number.isInteger(k) && Math.floor(k / 2) === j)
  )
    return false;
  return (
    Array.isArray(f.gear) &&
    f.gear.length === 14 &&
    f.gear.every(
      (g, j) =>
        g &&
        typeof g.id === "string" &&
        (!g.id || followerCanEquip(f, j, g.id)) &&
        [g.must, g.alt].every(
          (list) =>
            Array.isArray(list) &&
            list.every(
              (k) => typeof k === "string" && choices(f, g.id).includes(k),
            ),
        ),
    )
  );
}
function companionPanel() {
  const f = b.follower;
  const controls = `<div class="pair followerHead"><h2>${icon("Shield", 21)} 随从配装</h2>${btn("followerPreset", "套用预设", "RotateCcw")}</div><div class="filters">${Object.entries(
    followers,
  )
    .map(([k, data]) =>
      btn("companion:" + k, data.name, "", f?.hero === k ? "on" : ""),
    )
    .join("")}${btn("companion:none", "不带随从", "", f ? "" : "on")}</div>`;
  if (!f)
    return `<section class="panel page">${controls}<p>当前配装适用于组队。单人游玩时可选择随从。</p></section>`;
  const info = followers[f.hero];
  const relic = items[f.gear[13].id];
  const emanate = f.gear
    .filter((g) => items[g.id]?.effect.includes("发散"))
    .map((g) => items[g.id].name);
  for (const set of setProgress(f))
    if (set.n + set.bonus >= 3 && ["贤者之旅", "凯恩的天命"].includes(set.name))
      emanate.push(set.name);
  const unity = byName.get("团结"),
    uses = b.gear.some((g) => g.id === unity) || b.cube.includes(unity);
  const warn =
    uses &&
    (f.gear[13].id !== info.relics[0] || !f.gear.some((g) => g.id === unity));
  const skillFields =
    f.gear[13].id === info.relics[1]
      ? "<p>专属物品已解锁全部八项技能。</p>"
      : `<div class="fSkills">${f.skills
          .map((n, i) =>
            select(
              "fskill:" + i,
              info.skills
                .slice(i * 2, i * 2 + 2)
                .map((name, k) => [i * 2 + k, name]),
              n,
            ),
          )
          .join("")}</div>`;
  return `<section class="panel followerPage">${controls}<p>${companionKits[f.hero].tip}</p>${skillFields}<div class="relicLine">${btn("slot:13", e(relic?.name || "选择专属物品") + icon("ChevronDown", 14), "Gem", "relic")}<span>${e(relic?.effect)}</span></div><p class="emanate">发散 · ${e(emanate.join("、") || "暂无")}</p>${warn ? '<p class="warn">英雄使用了团结。随从也需装备团结和不死专属物品才能稳定分伤。</p>' : ""}</section>${equipment()}`;
}
function chooseCompanion(hero, mode) {
  if (hero === b.follower?.hero && !mode) return;
  const apply = () => {
    b.follower =
      hero === "none"
        ? null
        : makeFollower(hero, mode || b.follower?.mode || "push");
    selected = 13;
    dirty = true;
    dialog.close();
    render();
  };
  if (
    b.follower &&
    JSON.stringify(b.follower) !==
      JSON.stringify(makeFollower(b.follower.hero, b.follower.mode))
  )
    confirmAction(
      "更换随从配置",
      "这会替换当前随从的装备、词条和技能。",
      "替换",
      apply,
    );
  else apply();
}
function pickFollowerPreset() {
  picker(
    "随从预设",
    Object.keys(followers).flatMap((k) =>
      Object.entries(followerModes).map(([mode, name]) => [
        k + ":" + mode,
        followers[k].name + " · " + name,
      ]),
    ),
    (value) => chooseCompanion(...value.split(":")),
    "<p>冲层使用神目、团结和不死专属物品。速刷使用皇家华戒触发贤者与凯恩套装，增加死亡之息和大秘境钥匙收益。</p>",
  );
}
