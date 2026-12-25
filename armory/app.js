const $ = (selector) => document.querySelector(selector);
const e = (value) =>
  String(value ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#39;");
const icon = (key, size = 17) =>
  `<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">${icons[key]}</svg>`;
const btn = (action, txt, ic = "", cls = "", title = "") =>
  `<button type="button" data-do="${e(action)}" class="${cls}" ${title ? `title="${e(title)}" aria-label="${e(title)}"` : ""}>${ic ? icon(ic) : ""}${txt}</button>`;
const options = (pairs, v, empty = "") =>
  (empty ? `<option value="">${empty}</option>` : "") +
  pairs
    .map(
      ([key, name]) =>
        `<option value="${e(key)}" ${String(v) === String(key) ? "selected" : ""}>${e(name)}</option>`,
    )
    .join("");
const select = (id, pairs, val, empty = "") =>
  `<select data-field="${id}">${options(pairs, val, empty)}</select>`;
const wordPairs = (words) => words.map((x) => [x, x]);
const tabNames = [
  "装备词条",
  "魔盒与宝石",
  "技能符文",
  "赛季主题",
  "随从",
  "清单",
];
const dialog = $("#dialog");
dialog.addEventListener("close", () => {
  document.body.append($("#toast"));
  if (!dialog.open && dialog.contains($("#import")))
    document.body.append($("#import"));
});
let timer,
  db,
  downloads,
  busy = false,
  storeError = false;
let saved = [],
  b = fromProfile(cn[0]),
  selected = 3,
  tab = 0,
  dirty = false,
  filterHero = "",
  filterTheme = "",
  panel = "";
const copy = (x) => JSON.parse(JSON.stringify(x));
const currentActor = () => (tab === 4 ? b.follower : b);
const slotNames = () => (tab === 4 ? companionSlots : slots);
const themeOptions = Object.entries(themes).map(([k, x]) => [k, x[0]]);
let libraryTheme = "",
  libraryCustom = "";
const gearColor = (x) => (x?.eth ? "eth" : x?.set ? "set" : x ? "leg" : "");
const art = (c, cls = "") => {
  const i = portraitIndex[c];
  return `<div class="art ${cls} ${i < 0 ? "hunter" : ""}" style="--x:${(i % 3) * 50}%;--y:${Math.floor(i / 3) * 100}%"></div>`;
};
const itemSprite = (id, j = 0) => {
  const x = items[id];
  let i = j;
  if (x) {
    const type = x.type;
    i =
      {
        templarrelic: 23,
        enchantressfocus: 23,
        scoundreltoken: 23,
        handcrossbow: 11,
        quiver: 12,
        shield: 14,
        crusadershield: 14,
        scythe: 15,
        scythe2h: 15,
        wand: 16,
        staff: 16,
        source: 17,
        axe: 18,
        axe2h: 18,
        mightyweapon: 18,
        mightyweapon2h: 18,
        flail: 19,
        flail2h: 19,
        fistweapon: 20,
        mojo: 21,
        phylactery: 21,
        bow: 22,
        crossbow: 22,
      }[type] ??
      (weapon(x)
        ? 13
        : x.slot === "finger" && j === 10
          ? 10
          : slotIds.indexOf(x.slot));
  }
  return x ? i : -1;
};
const itemIcon = (id, j = 0) => {
  const x = items[id];
  const i = itemSprite(id, j);
  return `<span class="loot ${gearColor(x)}">${x ? `<span style="background-position:${(i % 5) * 25}% ${Math.floor(i / 5) * 25}%"></span>` : icon("Plus")}</span>`;
};
function toast(txt) {
  clearTimeout(timer);
  if (dialog.open) dialog.append($("#toast"));
  else document.body.append($("#toast"));
  $("#toast").textContent = txt;
  $("#toast").classList.add("on");
  timer = setTimeout(() => $("#toast").classList.remove("on"), 3200);
}
function show(title, body, cls = "") {
  document.body.append($("#toast"));
  if (dialog.contains($("#import"))) document.body.append($("#import"));
  dialog.className = cls;
  dialog.innerHTML = `<div class="modalhead"><h2>${title}</h2>${btn("close", "", "X", "plain", "关闭")}</div><section class="modalbody">${body}</section>`;
  if (!dialog.open) dialog.showModal();
  dialog.scrollTop = 0;
}
function confirmAction(title, msg, label, fn) {
  show(
    title,
    `<p>${e(msg)}</p><div class="actions">${btn("close", "取消")}<button class="gold" id="confirm">${label}</button></div>`,
    "small",
  );
  $("#confirm").onclick = () => {
    dialog.close();
    fn();
  };
}
function markDirty() {
  dirty = true;
  const marker = $("#state");
  if (marker) marker.textContent = "有修改待保存";
}
const installerLink =
  location.protocol === "file:"
    ? ""
    : `<a class="installer" href="https://github.com/LiuSmallBlack/D3Tools/releases/latest/download/D3Tools-Setup.exe" download title="D3Tools · 游戏监控与配装工坊">${icon("Download")}<span>Windows 版</span><span>下载</span></a>`;
function profileInfo() {
  if (b.upload) {
    const { player, captured, theme } = b.upload;
    return `<details class="profileInfo"><summary>国服实装 · ${e(player)} · ${dateLabel(captured)} · 队伍未知</summary>
      <p>${themes[theme][0]} · D3Speed 玩家上传的大秘境快照。仅录入可识别词条，随从采用单人预设。<a href="https://wuwangcc.com/" target="_blank" rel="noreferrer">来源 ↗</a></p></details>`;
  }
  const row = sourceProfile(b);
  if (!row) return "";
  if (row.region === "cn") {
    const label = cnLabel(row);
    const origin = row.shared
      ? "装备、技能和魔女搭配参考 D3Speed 分享方案。词条顺序和缺项由编辑整理。"
      : `原始记录来自 D3Speed 国服玩家 ${e(row.player)}，未标明单人或组队。优先词条和随从由编辑建议。`;
    return `<details class="profileInfo">
      <summary>国服 · ${row.activity} · ${label}${row.shared ? "" : "（队伍未知）"} · ${row.date || "D3Speed"}</summary>
      <p>来源主题 · ${themes[row.theme][0]}　${e(row.tip)}</p><p>${origin}</p>
      <div><a href="${e(row.source)}" target="_blank" rel="noreferrer">${row.shared ? "查看分享方案" : "国服装备来源"} ↗</a></div>
    </details>`;
  }
  const ring = row.inferredRoyal
    ? "角色页缺少饰品萃取，按套装件数推定为皇家华戒。"
    : "";
  return `<details class="profileInfo">
    <summary>原始快照 · 美服${heroes[b.hero].name}第 ${row.rank} 名 · ${row.tier} 层 · ${row.date}</summary>
    <p>${e(row.tip)}</p>
    <p>${e(row.player)} 的公开角色可能在通关后换装。快照记录「${themes[row.theme][0]}」期间的穿戴、技能、传奇宝石和可见萃取。${ring}词条优先级和随从为编辑建议。</p>
    <div><a href="${e(row.profile)}" target="_blank" rel="noreferrer">暴雪角色页 ↗</a>
    <a href="${e(row.board)}" target="_blank" rel="noreferrer">赛季单人榜 ↗</a></div>
  </details>`;
}
function render() {
  gearOverlay.refresh();
  $("#nav").innerHTML = `<div class="bar">
    <div class="brand"><span class="crest">Ⅲ</span><div>庇护之地<small>D3 ARMORY</small></div></div>
    <nav>${btn("editor", "配装模拟器", "Swords", "current")}${btn("live", "国服天梯", "Crown")}${btn("templates", "流派库", "Library")}${btn("saved", "我的配装", "Bookmark")}${installerLink}</nav>
    <div class="end">${btn("season", e(themeName(b)) + icon("ChevronDown", 14), "Flame", "season")}${btn("backup", "", "Database", "plain", "导入与备份")}</div></div>`;
  const state = storeError
    ? "存储不可用"
    : dirty
      ? "有修改待保存"
      : b.id
        ? "已保存"
        : b.upload
          ? "预览"
          : "未保存";
  const actions =
    btn("overlay", "游戏浮层", "ExternalLink") +
    btn("newBuild", "新建", "Plus") +
    btn("clone", b.id ? "复制当前" : "复制为我的配装", "Copy") +
    btn("save", "保存配装", "Save", "gold");
  const content = [
    equipment,
    magic,
    skills,
    seasonPanel,
    companionPanel,
    gearList,
  ][tab];
  $("#main").innerHTML = `<div class="titlebar"><div class="buildname">
    ${btn("chooseHero", heroes[b.hero].name + icon("ChevronDown", 14), "", "heroBtn")}
    ${btn("rename", "<h1>" + e(b.name) + "</h1>" + icon("Pencil", 16), "", "name", "修改配装名称")}</div>
    <div class="end"><span id="state">${state}</span>${actions}</div></div>
    <label class="quickNote">方案说明<textarea rows="1" data-note="notes" placeholder="记录这套配装的用途、打法和替换建议…">${e(b.notes)}</textarea></label>
    <div class="simulator ${tab === 5 ? "checkMode" : ""}">
      <aside class="panel figurePanel">${figurePanel()}</aside>
      <section class="panel desk"><div class="tabs">${tabNames.map((t, i) => btn("tab:" + i, t, "", tab === i ? "chosen" : "")).join("")}</div>
        ${tab === 0 ? profileInfo() : ""}${content()}</section>
      <aside class="panel overview">${overview()}</aside>
    </div>`;
}
function portraitHero(hero) {
  return { templar: "crusader", enchantress: "wizard", scoundrel: "demonhunter" }[hero] || hero;
}
function gearRails(follower) {
  return [[0, 1, 2, 3, 9, 11, ...(follower ? [13] : [])], [8, 4, 5, 6, 10, 12, 7]];
}
function figurePanel() {
  const follower = tab === 4;
  const actor = currentActor();
  const toggles =
    btn("tab:0", heroes[b.hero].name, "Shield", follower ? "" : "picked") +
    btn(
      "tab:4",
      "随从" + (b.follower ? " · " + followers[b.follower.hero].name : ""),
      "Crown",
      follower ? "picked" : "",
    );
  if (!actor)
    return `<div class="actorTabs">${toggles}</div><p>选择随从后可编辑其装备。</p>`;
  const keys = slotNames();
  const positions = gearRails(follower);
  const rails = positions
    .map(
      (group) =>
        `<div class="rail">${group
          .map((i) => {
            if (i === 12 && follower && actor.hero !== "templar") return "";
            const id = actor.gear[i].id;
            const label = keys[i] + " · " + (items[id]?.name || "空位");
            return btn(
              "wear:" + i,
              itemIcon(id, i) + "<small>" + keys[i] + "</small>",
              "",
              selected === i && [0, 4].includes(tab) ? "picked" : "",
              label,
            );
          })
          .join("")}</div>`,
    )
    .join("");
  const hero = portraitHero(actor.hero);
  const quick = follower
    ? btn("followerPreset", "套用随从预设", "RotateCcw")
    : `<div class="shortcuts">${b.cube.map((id, i) => btn("cube:" + i, itemIcon(id), "", "", cubeLabels(b)[i] + "萃取 · " + (items[id]?.name || "选择威能"))).join("")}
    ${btn("tab:1", "魔盒与宝石" + icon("ChevronRight", 13), "", "plain")}</div>
    <button data-do="tab:2" class="hotkeys">${b.active.map(([k]) => "<span>" + e(heroes[b.hero].skills[k]?.[0] || "＋") + "</span>").join("")}</button>`;
  return `<div class="actorTabs">${toggles}</div><div class="paperDoll">${art(hero, "dollArt")}${rails}</div>${quick}`;
}
function overview() {
  const actor = currentActor() || b;
  const progress = setProgress(actor);
  const counts = new Map();
  actor.gear.forEach((g, i) => {
    for (const key of new Set(g.must)) {
      if (!counts.has(key)) counts.set(key, []);
      counts.get(key).push(i);
    }
  });
  const groups = ["主要词条", "次要词条"].map((title, type) => {
    const list = [...counts]
      .filter(([k]) => stats[k][1] === type)
      .sort((a, c) => c[1].length - a[1].length);
    return `<h4>${title}</h4>${
      list
        .map(
          ([
            k,
            indices,
          ]) => `<details><summary>${e(stats[k][0])}<span>${indices.length} 件</span></summary>
      ${indices.map((i) => btn("wear:" + i, (actor === b ? slots : companionSlots)[i] + " · " + e(items[actor.gear[i].id]?.name), "", "plain")).join("")}</details>`,
        )
        .join("") || "<small>未选择</small>"
    }`;
  });
  const source = sourceProfile(b);
  return `<h3>${icon("Layers")} 套装效果</h3>${progress.map(({ name, n, bonus, max }) => `<div class="pair"><span>${e(name)}</span><span class="${n + bonus >= max ? "set" : ""}">${n}${bonus ? "+1" : ""} / ${max}</span></div>`).join("") || "<small>暂无套装</small>"}
    ${progress.some((s) => s.bonus) ? "<small>+1 来自皇家华戒</small>" : ""}
    <h3>${icon("ListFilter")} 属性汇总</h3>${groups.join("")}
    <div class="references"><a href="${source?.shared ? source.source : templates[b.template].source}" target="_blank" rel="noreferrer">词条参考 ↗</a><a href="https://maxroll.gg/d3/d3planner" target="_blank" rel="noreferrer">D3Planner ↗</a></div>`;
}
function equipment() {
  const options = slotNames()
    .map((name, i) => [i, name])
    .filter(([i]) => i !== 12 || tab !== 4 || b.follower.hero === "templar");
  return `<div class="equipmentEditor">${select("part", options, selected)}${detail()}</div>`;
}
function gearList() {
  const actor = currentActor();
  const gear = actor.gear
    .map((entry, index) => {
      const item = items[entry.id];
      const affixes = entry.must.map((key) =>
        `<span class="checkAffix ${stats[key][1] ? "secondary" : ""}">${e(stats[key][0])}</span>`,
      );
      if (entry.alt.length) {
        affixes.push(`<span class="checkAlt">+${entry.alt.length} 备选</span>`);
      }
      const empty = `<span class="checkAlt">未选择词条</span>`;
      return `<button class="checkItem ${index === selected ? "active" : ""}" data-do="wear:${index}" aria-label="编辑${slotNames()[index]}的装备与词条">
        ${itemIcon(entry.id, index)}
        <span class="checkItemInfo" data-affix-count="${entry.must.length} 条词缀"><span class="checkItemTitle"><small>${slotNames()[index]}</small><strong class="${gearColor(item)}">${e(item?.name || "选择装备")}</strong></span>
        <span class="checkAffixes">${affixes.join("") || empty}</span></span>
        ${icon("ChevronRight", 14)}
      </button>`;
    })
    .join("");
  return `<div class="gearlist"><div class="checkHeader"><h3>${icon("ListFilter")} 装备与词条清单</h3><small>点选任一装备即可编辑</small>${btn("checkOverview", "属性汇总", "ListFilter", "checkOverview")}</div><div class="checkGrid">${gear}</div></div>`;
}
function originalRolls(id) {
  const row = b.upload || sourceProfile(b);
  if (tab === 4 || !row?.observed || !id || row.items[selected] !== id)
    return "";
  const labels = row.observed[selected].map((key) => stats[key][0]);
  if (!labels.length) return "";
  return `<div class="observed"><h4>国服实装词条 · 可识别项</h4>${e(labels.join(" · "))}</div>`;
}
function detail() {
  const g = currentActor().gear[selected],
    x = items[g.id];
  return `<aside class="detail panel"><div class="pair"><h3>${icon("Settings2")} 词条配置</h3><span class="muted">${slotNames()[selected]}</span></div><button class="changeItem" data-do="item">${itemIcon(g.id, selected)}<div><strong class="${gearColor(x)}">${e(x?.name || "选择装备")}</strong><small>${e(x ? sets[x.set]?.[0] || x.kind : "当前部位为空")}</small></div>${icon("ChevronDown", 15)}</button>${x ? `${x.effect ? `<p class="power">${e(x.effect)}</p>` : ""}${originalRolls(g.id)}${rollGroup(0)}${rollGroup(1)}${rollGroup(2)}<div class="foot">${btn("resetStats", b.upload && tab === 0 && b.upload.items[selected] === g.id ? "恢复实装" : "恢复推荐", "RotateCcw", "plain")}${btn("unequip", "卸下", "", "plain")}</div>` : "<p>选择装备后即可配置词条。</p>"}</aside>`;
}
function rollGroup(type) {
  const actor = currentActor();
  const list = actor.gear[selected][type === 2 ? "alt" : "must"];
  const label = (key) => type === 2 ? alternateLabel(actor, selected, key) : stats[key][0];
  const keys = list.filter((k) => type === 2 || stats[k][1] === type);
  return `<section class="rollGroup"><div class="pair"><h4>${["主要词条", "次要词条", "备选词条"][type]}</h4>${btn("add:" + type, "添加", "Plus", "plain add")}</div>${keys.map((k, i) => `<div class="roll"><button class="rowlabel" data-do="replace:${type}:${k}" title="替换词条"><i></i>${e(label(k))} ${icon("ChevronDown", 12)}</button><div class="tools">${i ? btn("up:" + type + ":" + k, "", "ArrowUp", "plain", "提高优先级") : ""}${btn("swap:" + type + ":" + k, "", type === 2 ? "Star" : "ArrowDown", "plain", type === 2 ? "采用备选 · " + label(k) : "移到备选")}${btn("remove:" + type + ":" + k, "", "X", "plain", "移除词条")}</div></div>`).join("") || `<small>${type === 2 ? "可将能替换的词条移到这里" : "未选择"}</small>`}</section>`;
}
function updateStats(type, key, op, newKey) {
  const g = currentActor().gear[selected],
    list = type === 2 ? g.alt : g.must,
    other = type === 2 ? g.must : g.alt;
  const idx = list.indexOf(key);
  if (op === "up") {
    const prev = list
      .slice(0, idx)
      .findLastIndex((k) => type === 2 || stats[k][1] === type);
    if (prev < 0) return;
    [list[prev], list[idx]] = [key, list[prev]];
  }
  if (op === "remove") list.splice(idx, 1);
  if (op === "swap") {
    const target = type === 2 ? alternateTarget(currentActor(), selected, key) : {};
    if (target.conflict) {
      toast("词条互斥且无法直接互换，请先调整冲突词条");
      return;
    }
    if (type === 2 && !target.old) {
      const candidates = other.filter((old) => stats[old][1] === stats[key][1]);
      if (candidates.length) {
        const rows = candidates.map((old) => [old, stats[old][0] + " → " + stats[key][0]]);
        rows.push(["", "保留现有词条，追加为优先"]);
        picker("选择要替换的词条", rows, (old) => updateStats(stats[key][1], old, "set", key));
        return;
      }
    }
    if (target.old) {
      list[idx] = target.old;
      other[other.indexOf(target.old)] = key;
    } else {
      list.splice(idx, 1);
      other.push(key);
    }
  }
  if (op === "set") {
    if (other.includes(newKey)) {
      if (idx >= 0) other[other.indexOf(newKey)] = key;
      else other.splice(other.indexOf(newKey), 1);
    }
    if (idx < 0) list.push(newKey);
    else list[idx] = newKey;
  }
  dirty = true;
  render();
  if (window.matchMedia("(max-width: 900px)").matches)
    show(slotNames()[selected], detail(), "small mobileEdit");
  else if (dialog.open) dialog.close();
}
function picker(title, rows, onPick, info = "") {
  show(
    title,
    `${info}<label class="search">${icon("Search")}<input placeholder="输入名称搜索" type="search" id="query" autocomplete="off"></label><div class="choices"></div>`,
    "picker",
  );
  function fill() {
    const q = $("#query").value.toLowerCase().trim();
    $(".choices").innerHTML =
      rows
        .map(([value, label, extra, search], i) =>
          !q || [label, search].join(" ").toLowerCase().includes(q)
            ? `<button data-index="${i}">${extra || ""}<span>${e(label)}</span>${icon("ChevronRight", 15)}</button>`
            : "",
        )
        .join("") || "<p>没有匹配项</p>";
  }
  $("#query").oninput = fill;
  fill();
  $("#query").focus();
  $(".choices").onclick = (event) => {
    const el = event.target.closest("[data-index]");
    if (el) {
      dialog.close();
      onPick(rows[el.dataset.index][0]);
    }
  };
}
function pickRoll(type, key) {
  const g = currentActor().gear[selected];
  const list = type === 2 ? g.alt : g.must;
  const rows = choices(currentActor(), g.id)
    .filter(
      (k) =>
        !list.includes(k) &&
        (type === 2 ||
          (stats[k][1] === type &&
            !list.some(
              (old) => old !== key && exclusive(old) === exclusive(k),
            ))),
    )
    .map((k) => [
      k,
      stats[k][0],
      type === 2 ? `<small>${stats[k][1] ? "次要" : "主要"}</small>` : "",
      k,
    ]);
  picker(
    (key ? "替换" : "添加") + ["主要词条", "次要词条", "备选词条"][type],
    rows,
    (k) => updateStats(type, key, "set", k),
    "<p>从上到下按优先级排列。可保留多项刷装偏好，实际掉落受词条数量限制。</p>",
  );
}
function pickItem() {
  const rows = itemEntries
    .filter(
      ([id]) =>
        (tab === 4
          ? followerCanEquip(b.follower, selected, id)
          : canEquip(b, selected, id)) &&
        !currentActor().gear.some((g, j) => j !== selected && g.id === id) &&
        (tab === 4 ||
          (!b.cube.includes(id) &&
            !(
              b.theme === "ether" &&
              selected !== 11 &&
              b.special.power === id
            ))),
    )
    .map(([id, x]) => [
      id,
      x.name,
      itemIcon(id, selected),
      [x.en, x.kind, sets[x.set]?.[0]].join(" "),
    ]);
  picker(
    "更换" + slotNames()[selected],
    rows,
    (id) => {
      if (id !== currentActor().gear[selected].id) replaceItem(id);
    },
    tab === 4
      ? "<p>仅列出这名随从可用的装备。</p>"
      : "<p>仅列出适用的装备，已使用的萃取需先移除。</p>",
  );
}
function replaceItem(id) {
  if (tab === 4) {
    b.follower.gear[selected] = followerStats(b.follower, selected, id);
    dirty = true;
    render();
    if (id && window.matchMedia("(max-width: 900px)").matches)
      show(companionSlots[selected], detail(), "small mobileEdit");
    return;
  }
  const next = copy(b);
  next.gear[selected] = priorities(b, selected, id);
  if (String(selected) === next.special.slot && !id) next.special = {};
  if (selected === 11 && next.theme === "ether") next.special = {};
  const conflict =
    selected === 11 &&
    next.gear[12].id &&
    !canEquip(next, 12, next.gear[12].id);
  if (conflict) {
    next.gear[12] = priorities(next, 12, "");
    if (next.special.slot === "12") next.special = {};
  }
  const apply = () => {
    b = next;
    dirty = true;
    render();
    if (tab === 0 && id && window.matchMedia("(max-width: 900px)").matches)
      show(slotNames()[selected], detail(), "small mobileEdit");
  };
  if (conflict)
    confirmAction(
      "更换主手",
      "这件主手与现有副手不兼容，将同时卸下副手。",
      "更换并卸下",
      apply,
    );
  else apply();
}
function magic() {
  return `<div class="panel page"><h2>${icon("Box", 22)} 卡奈魔盒</h2><div class="cards">${cubeLabels(
    b,
  )
    .map((name, i) => {
      const id = b.cube[i],
        x = items[id];
      const inferred =
        i === 2 && id === royal && sourceProfile(b)?.inferredRoyal;
      return `<section><small>${name}萃取${inferred ? " · 按套装推断" : ""}</small><button class="changeItem" data-do="cube:${i}">${itemIcon(id)}<strong class="leg">${e(x?.name || "选择威能")}</strong>${icon("ChevronDown", 15)}</button><p>${e(x?.effect || "")}</p></section>`;
    })
    .join(
      "",
    )}</div><h2>${icon("Gem", 22)} 传奇宝石</h2><div class="cards">${b.gems.map((name, i) => `<label>${slots[i + 8]} · ${e(items[b.gear[i + 8].id]?.name || "空位")}${select("gem:" + i, wordPairs(gems.filter((n) => !b.gems.includes(n) || n === name)), name, "不镶嵌")}${name && !b.gear[i + 8].must.includes("sockets") ? '<small class="warn">该部位还需选择镶孔词条</small>' : ""}</label>`).join("")}</div></div>`;
}
function skills() {
  const h = heroes[b.hero];
  return `<div class="panel page"><h2>${icon("Sparkles", 22)} 主动技能与符文</h2><div class="cards">${b.active
    .map(
      ([key, rune], i) =>
        `<label>${["鼠标左键", "鼠标右键", "技能 1", "技能 2", "技能 3", "技能 4"][i]}${select(
          "active:" + i,
          Object.entries(h.skills)
            .filter(([k]) => k === key || !b.active.some((a) => a[0] === k))
            .map(([k, v]) => [k, v[0]]),
          key,
          "选择技能",
        )}${select("rune:" + i, Object.entries(h.skills[key]?.[1] || {}), rune, "无符文")}</label>`,
    )
    .join("")}</div><h2>被动技能</h2><div class="cards two">${b.passive
    .map((key, i) =>
      select(
        "passive:" + i,
        Object.entries(h.passive).filter(
          ([k]) => k === key || !b.passive.includes(k),
        ),
        key,
        "选择被动",
      ),
    )
    .join("")}</div></div>`;
}
function special() {
  const h = heroes[b.hero];
  const field = (label, name, list) =>
    `<label>${label}${select("special:" + name, list, name === "eth" ? b.gear[11].id : b.special[name], "请选择")}</label>`;
  if (b.theme === "light")
    return (
      field(
        "圣化部位",
        "slot",
        b.gear.flatMap((g, j) =>
          g.id ? [[j, slots[j] + " · " + items[g.id].name]] : [],
        ),
      ) + field("职业威能", "power", wordPairs(h.powers))
    );
  if (b.theme === "conflict")
    return field("计划连杀节点", "target", wordPairs(streaks));
  if (b.theme === "shard")
    return ["head", "weapon"]
      .map((slot, j) => {
        const name = b.special[slot];
        const list = j ? weaponShards : primaryShards;
        return `<section>${field(j ? "武器碎片" : "头盔碎片", slot, wordPairs(list))}${list.includes(name) ? field("三级特效", slot + "Bonus", wordPairs(shardPowers[name])) : ""}${name && !b.gear[j ? 11 : 0].must.includes("sockets") ? '<p class="warn">请在装备词条添加镶孔</p>' : ""}</section>`;
      })
      .join("");
  if (b.theme === "ether")
    return (
      field(
        "无形武器",
        "eth",
        itemEntries
          .filter(([, x]) => x.eth && allowed(x.heroes, b.hero))
          .map(([k, x]) => [k, x.name]),
      ) +
      (items[b.gear[11].id]?.eth
        ? field(
            "额外被动",
            "passive",
            Object.entries(h.passive).filter(([k]) => !b.passive.includes(k)),
          ) +
          field(
            "附加威能",
            "power",
            itemEntries
              .filter(
                ([id, x]) =>
                  x.power &&
                  cubeType(x) === 0 &&
                  allowed(x.heroes, b.hero) &&
                  !b.cube.includes(id) &&
                  !b.gear.some((g) => g.id === id),
              )
              .map(([k, x]) => [k, x.name]),
          )
        : "")
    );
  if (["free", "shadow"].includes(b.theme))
    return btn("tab:1", "配置魔盒", "Box");
  return "";
}
function seasonPanel() {
  return `<div class="panel page"><div class="pair"><h2>${icon("Flame", 22)} ${e(themeName(b))}</h2>${btn("season", "切换主题", "Pencil")}</div><p>${themes[b.theme][1]}</p><h3 class="themed">${e(variantText(b))}</h3><p>${e(variantNote(b))}</p><div class="cards two">${special()}</div><label>主题笔记<textarea data-note="seasonNote" placeholder="记下这个主题下需要替换的装备、词条和打法…">${e(b.seasonNote)}</textarea></label><a target="_blank" rel="noreferrer" href="${b.theme === "conflict" ? "https://d3.blizzard.cn/news/24315748/index.html" : "https://d3.blizzard.cn/"}">${b.theme === "conflict" ? "国服永恒之战公告" : "国服官网"} ${icon("ExternalLink", 14)}</a></div>`;
}
function switchTo(next, isDraft = false) {
  const apply = () => {
    dialog.close();
    b = copy(next);
    selected = 3;
    tab = 0;
    dirty = isDraft;
    render();
    window.scrollTo(0, 0);
  };
  if (dirty)
    confirmAction(
      "切换配装",
      "当前修改尚未保存，切换会丢弃本次修改。",
      "丢弃并切换",
      apply,
    );
  else apply();
}
function cnResults(hero, theme) {
  const history = cnHistory[theme];
  if (!history) return "";
  const body = (hero ? [hero] : classOrder).map((key) => {
    const { records, year, url } = history[key];
    const cells = records.map(([tier, ms]) => {
      const minutes = Math.floor(ms / 60000);
      const seconds = ((ms % 60000) / 1000).toFixed(3).padStart(6, "0");
      return `<td>${tier} 层<small>${minutes}:${seconds}</small></td>`;
    });
    return `<tr><th><a href="${e(url)}" target="_blank" rel="noreferrer">${heroes[key].name} ↗</a><small>${year} 年</small></th>${cells.join("")}</tr>`;
  });
  return `<details class="profileInfo cnHistory">
    <summary>国服 · 普通赛季单人大秘境 · ${themes[theme][0]}历史成绩</summary>
    <p>D3Speed 往期职业总榜。点击职业查看原始记录。归档只含成绩，当前轮次的单人通关装备尚未取得。</p>
    <table><thead><tr><th>职业</th><th>第 1 名</th><th>第 10 名</th><th>第 100 名</th></tr></thead><tbody>${body.join("")}</tbody></table>
  </details>`;
}
function cnLabel(row) {
  if (row.shared) return "社区方案";
  return row.adjusted ? "单人调整版" : "玩家实装";
}
function cnBuilds(hero, theme) {
  const greater = [],
    normal = [];
  cn.forEach((row, i) => {
    const key = templates[row.template].hero;
    if (row.theme !== theme || (hero && key !== hero)) return;
    const cards = row.activity === "大秘境" ? greater : normal;
    cards.push(`<div class="buildCard"><button data-do="cn:${i}">${art(key, "thumb")}<span>
      <small>${heroes[key].name} · ${cnLabel(row)} · ${row.date || "D3Speed"}</small>
      <strong>${e(row.name)}</strong>
      <small>${row.gems.join(" / ")}</small>
    </span></button></div>`);
  });
  const farming = normal.length
    ? `<details class="profileInfo">
    <summary>国服 · 小秘境速刷 · ${normal.length} 套</summary><div class="library">${normal.join("")}</div>
  </details>`
    : "";
  const intro = greater.length
    ? `<section class="profileList">
    <h3>国服大秘境 · ${greater.length} 套参考</h3>
    <p>D3Speed 玩家上传与社区分享。上传记录未标明单人或组队，无法对应单人榜名次。</p>
    <div class="library">${greater.join("")}</div>
  </section>`
    : "";
  return intro + farming;
}
function soloGuides(hero) {
  const picks = [29, 0, 3, 20, 36, 15, 13];
  const links = picks
    .filter((i) => !hero || templates[i].hero === hero)
    .map((i) => {
      const entry = templates[i];
      return btn("use:" + i, heroes[entry.hero].name + " · " + e(entry.name));
    });
  return `<section class="guideIntro"><h3>单人冲层攻略</h3>
    <p>编辑选自 Icy Veins，按所选主题调整。暂缺本轮国服单人通关配装。</p>
    <div class="soloGuides">${links.join("")}</div></section>`;
}
function profileList(hero, theme) {
  const rows = ladder
    .map((row, i) => ({ row, i, key: templates[row.template].hero }))
    .filter(({ row, key }) => row.theme === theme && (!hero || key === hero));
  if (!rows.length) return "";
  const cards = rows
    .map(
      ({ row, i, key }) => `<div class="buildCard">
    <button data-do="profile:${i}">${art(key, "thumb")}<span>
      <small>${heroes[key].name} · 第 ${row.rank} 名 · ${row.tier} 层</small>
      <strong>${e(row.name)}</strong>
      <small>${e(row.player)} · ${row.gems.join(" / ")}</small>
    </span></button></div>`,
    )
    .join("");
  return `<details class="profileInfo">
    <summary>美服赛季单人榜 · 角色快照</summary>
    <p>${rows[0].row.date} 采集 · 排名和层数来自职业总榜。角色可能已换装，词条和随从为编辑建议。</p>
    <div class="library">${cards}</div>
  </details>`;
}
function library(mode, hero = "", theme = "", chosen = b.theme) {
  libraryTheme = chosen;
  libraryCustom = chosen === "custom" ? b.custom : "";
  panel = mode;
  filterHero = hero;
  filterTheme = theme;
  const mine = mode === "saved";
  const rows = (mine ? saved : templates)
    .map((x, i) => ({ x, i }))
    .filter(
      ({ x }) =>
        (!hero || x.hero === hero) && (!theme || themeName(x) === theme),
    );
  show(
    mine ? "我的配装" : "流派库",
    `<div class="filters">${[["", "全部"], ...classOrder.map((k) => [k, heroes[k].name])].map(([k, label]) => btn("filter:" + k, label, "", hero === k ? "on" : "")).join("")}</div>
 <div class="pair libtools">${
   mine
     ? select(
         "filterTheme",
         wordPairs([...new Set(saved.map(themeName))]),
         theme,
         "全部主题",
       )
     : `<div class="libTheme">${select(
         "libraryTheme",
         themeOptions.filter(
           ([key]) => key !== "custom" || b.theme === "custom",
         ),
         chosen,
       )}<small>${rows.length} 套攻略</small></div>`
 }${mine ? btn("backup", "备份与导入", "Database") : btn("blank", "空白配装", "Plus")}</div>
 ${
   mine
     ? ""
     : cnResults(hero, chosen) +
       soloGuides(hero) +
       cnBuilds(hero, chosen) +
       profileList(hero, chosen) +
       `<section class="guideIntro"><h3>Icy Veins 攻略模板</h3>
   <p>词条按攻略优先级整理。主题调整由程序生成，未经逐套天梯核验。</p></section>`
 }
 <div class="library">${rows.map(({ x, i }) => `<div class="buildCard"><button data-do="${mine ? "open" : "use"}:${i}">${art(x.hero, "thumb")}<span><small>${heroes[x.hero].name}${mine ? " · " + e(themeName(x)) : ""}</small><strong>${e(x.name)}</strong>${mine ? `<small>${new Date(x.time).toLocaleDateString("zh-CN")}</small>` : `<small>${e(variantText(fromTemplate(i, { theme: chosen, custom: libraryCustom })))}</small>`}</span></button>${mine ? `<div>${btn("fork:" + i, "", "Copy", "plain", "复制到主题")}${btn("delete:" + i, "", "Trash2", "plain", "删除配装")}</div>` : ""}</div>`).join("")}</div>${rows.length ? "" : "<p>这里还没有配装。打开流派库选一套，调整后点击「保存配装」。</p>" + btn("templates", "打开流派库", "Library")}`,
    "wide",
  );
}
function seasonForm(mode, source = b) {
  const saving = mode !== "season",
    fork = mode === "copy";
  const title = fork ? "另存为新配装" : saving ? "保存配装" : "选择当前主题";
  show(
    title,
    `<form id="seasonForm">${saving ? `<label>配装名称<input name="title" required maxlength="65" value="${e(source.name)}"></label>` : ""}
 <label>赛季主题<select name="theme">${options(themeOptions, source.theme)}</select></label>
 <label id="custom">自定义名称<input maxlength="45" name="custom" value="${e(source.custom)}"></label><p id="explain"></p>
 <div id="adaptOptions"><label class="check"><input type="checkbox" name="adapt" checked>套用当前流派的主题建议</label><p id="preview" class="themed"></p><p>切换后重置主题专属设置与主题笔记，保留随从和流派笔记。原有存档可在「我的配装」找回。</p></div>
 <div class="actions">${btn("close", "取消")}<button class="gold" id="applyTheme"></button></div></form>`,
    "small",
  );
  const form = $("#seasonForm"),
    f = form.elements;
  function edited() {
    const next = copy(source),
      key = f.theme.value,
      custom = key === "custom" ? f.custom.value.trim() : "";
    if (fork || key !== source.theme || custom !== source.custom) next.id = "";
    if (saving) next.name = f.title.value.trim();
    changeTheme(next, key, custom, f.adapt.checked);
    return next;
  }
  function preview() {
    const key = f.theme.value;
    $("#custom").hidden = key !== "custom";
    f.custom.required = key === "custom";
    $("#explain").textContent = themes[key][1];
    const next = edited();
    $("#adaptOptions").hidden =
      next.theme === source.theme && next.custom === source.custom;
    $("#preview").textContent = variantText(next);
    $("#applyTheme").textContent = saving
      ? fork || (source.id && !next.id)
        ? "保存为新方案"
        : "保存配装"
      : "应用主题";
  }
  form.oninput = preview;
  preview();
  form.onsubmit = async (event) => {
    event.preventDefault();
    if (busy) return;
    const next = edited();
    if (!next.name || (next.theme === "custom" && !next.custom)) {
      toast("请填写名称");
      return;
    }
    if (saving) await persist(next);
    else {
      const changed =
        source.theme !== next.theme || source.custom !== next.custom;
      b = next;
      dirty = dirty || !!(source.id && changed);
      tab = 3;
      dialog.close();
      render();
    }
  };
}
const storageKey = "d3-armory-v1";
function newBuildId() {
  if (crypto.randomUUID) return crypto.randomUUID();
  // HTTP 页面仍可使用 getRandomValues 为本地配装生成独立 ID。
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  return Array.from(bytes, (n) => n.toString(16).padStart(2, "0")).join("");
}
async function readSaved() {
  const result = db
    ? (await db.collection("builds").get()).docs.map((doc) => ({
        ...doc.data(),
        id: doc.id,
      }))
    : JSON.parse(localStorage.getItem(storageKey) || "[]");
  if (
    !Array.isArray(result) ||
    !result.every((x) => validate(x) && typeof x.id === "string")
  )
    throw Error("备份格式不匹配");
  return result.map(migrateBuild).sort((a, c) => c.time - a.time);
}
async function transact(fn) {
  if (busy) return;
  busy = true;
  document.body.classList.add("busy");
  try {
    if (storeError) throw Error("存储未就绪");
    await fn();
  } catch (err) {
    console.error(err);
    toast("写入失败，修改仍在页面中，请导出备份");
  } finally {
    busy = false;
    document.body.classList.remove("busy");
  }
}
async function writeBuild(next) {
  if (!validate(next)) throw Error("invalid build");
  const current = await readSaved();
  const old = current.find((x) => x.id === next.id);
  if (next.id && (!old || old.time !== next.time)) {
    next.id = "";
    toast("原方案已变化，已另存为副本");
  }
  next.id = next.id || newBuildId();
  next.time = Date.now();
  const list = [next, ...current.filter((x) => x.id !== next.id)];
  if (db) await db.doc("builds/" + next.id).set(next);
  else localStorage.setItem(storageKey, JSON.stringify(list));
  saved = list;
}
async function persist(next, openCopy = false) {
  await transact(async () => {
    await writeBuild(next);
    b = copy(next);
    if (openCopy) {
      tab = 0;
      selected = 3;
      window.scrollTo(0, 0);
    } else if (tab === 4) selected = 13;
    dirty = false;
    dialog.close();
    render();
    toast("已保存到「我的配装」");
  });
}
function removeSaved(x) {
  confirmAction(
    "删除配装",
    `确定删除 ${themeName(x)} 的「${x.name}」？`,
    "删除",
    () =>
      transact(async () => {
        const rows = await readSaved();
        const left = rows.filter((y) => y.id !== x.id);
        if (db) await db.doc("builds/" + x.id).delete();
        else localStorage.setItem(storageKey, JSON.stringify(left));
        saved = left;
        if (b.id === x.id) {
          b.id = "";
          dirty = true;
          render();
        }
        library("saved");
        toast("已删除配装");
      }),
  );
}
function backup() {
  show(
    "配装备份",
    `<p>本机已保存 ${saved.length} 套配装。导出文件包含所有已保存方案，以及当前未保存的修改。导入时会新增副本。</p><div class="actions">${btn("import", "导入 JSON", "Upload")}${btn("export", "导出备份", "Download", "gold")}</div><details><summary>粘贴备份内容导入</summary><textarea id="pasteData" placeholder="粘贴 JSON 备份内容"></textarea>${btn("paste", "读取配装")}</details>`,
    "small",
  );
}
async function exportData() {
  const data = JSON.stringify(
      { version: 1, builds: dirty || !saved.length ? [b, ...saved] : saved },
      null,
      2,
    ),
    filename = "暗黑3配装-" + new Date().toISOString().slice(0, 10) + ".json";
  try {
    if (downloads) {
      await downloads.save({ filename, data });
    } else {
      const a = document.createElement("a");
      a.href = URL.createObjectURL(
        new Blob([data], { type: "application/json" }),
      );
      a.download = filename;
      a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 5000);
    }
  } catch {
    toast("导出未完成");
  }
}
$("#import").onchange = async (event) => {
  const file = event.target.files[0];
  event.target.value = "";
  if (!file) return;
  try {
    loadBackup(await file.text());
  } catch {
    toast("读取文件失败");
  }
};
function loadBackup(raw) {
  try {
    const data = JSON.parse(raw);
    if (
      data.version !== 1 ||
      !Array.isArray(data.builds) ||
      !data.builds.length ||
      !data.builds.every(validate)
    )
      throw Error();
    confirmAction(
      "导入配装",
      `新增 ${data.builds.length} 套配装副本？`,
      "导入",
      () =>
        transact(async () => {
          const current = await readSaved();
          const copies = data.builds.map((entry, i) => ({
            ...migrateBuild(entry),
            id: newBuildId(),
            time: Date.now() - i,
          }));
          if (db) {
            const written = [];
            try {
              for (const entry of copies) {
                const ref = db.doc("builds/" + entry.id);
                await ref.set(entry);
                written.push(ref);
              }
            } catch (err) {
              await Promise.allSettled(written.map((ref) => ref.delete()));
              saved = await readSaved();
              throw err;
            }
          } else
            localStorage.setItem(
              storageKey,
              JSON.stringify([...copies, ...current]),
            );
          saved = [...copies, ...current];
          library("saved");
          toast("导入完成");
        }),
    );
  } catch {
    toast("文件格式不匹配，请选择配装备份 JSON");
  }
}
function newBuild() {
  picker(
    "选择职业",
    classOrder.map((k) => [k, heroes[k].name, art(k, "thumb")]),
    (k) =>
      switchTo(
        fromTemplate(
          templates.findIndex((t) => t.hero === k),
          { theme: libraryTheme, custom: libraryCustom },
          true,
        ),
        true,
      ),
  );
}
document.addEventListener("click", (event) => {
  const button = event.target.closest("[data-do]");
  if (!button || busy) return;
  const [action, param, key] = button.dataset.do.split(":"),
    i = Number(param);
  switch (action) {
    case "overlay":
      gearOverlay.menu();
      break;
    case "overlayWeb":
      gearOverlay.openWeb();
      break;
    case "checkOverview":
      show("属性汇总", overview(), "small");
      break;
    case "live":
      livePanel();
      break;
    case "liveHero":
      liveHero = param;
      renderLive();
      break;
    case "livePage":
      livePage = param;
      if (param === "solo" && !liveHero) liveHero = b.hero;
      renderLive();
      break;
    case "refreshLive":
      loadLive();
      break;
    case "inspectLive":
      switchTo(liveBuilds[i]);
      break;
    case "cloneLive":
      cloneBuild(liveBuilds[i]);
      break;
    case "clone":
      cloneBuild(b);
      break;
    case "newBuild":
      libraryTheme = b.theme;
      libraryCustom = b.custom;
      newBuild();
      break;
    case "blank":
      newBuild();
      break;
    case "editor":
      if (tab === 4) selected = 3;
      tab = 0;
      render();
      break;
    case "close":
      dialog.close();
      break;
    case "templates":
      library("templates");
      break;
    case "chooseHero":
      library("templates", b.hero);
      break;
    case "saved":
      readSaved()
        .then((rows) => {
          saved = rows;
          library("saved");
        })
        .catch(() => toast("无法读取已保存的配装"));
      break;
    case "filter":
      library(panel, param, filterTheme, libraryTheme);
      break;
    case "profile":
      switchTo(fromProfile(ladder[i]));
      break;
    case "cn":
      switchTo(fromProfile(cn[i]));
      break;
    case "use":
      switchTo(fromTemplate(i, { theme: libraryTheme, custom: libraryCustom }));
      break;
    case "open":
      switchTo(saved[i]);
      break;
    case "fork":
      if (dirty)
        confirmAction(
          "另存配装",
          "另存后会打开新方案，当前未保存的修改将丢失。",
          "继续",
          () => seasonForm("copy", saved[i]),
        );
      else seasonForm("copy", saved[i]);
      break;
    case "delete":
      removeSaved(saved[i]);
      break;
    case "companion":
      chooseCompanion(param);
      break;
    case "followerPreset":
      pickFollowerPreset();
      break;
    case "tab":
      if (i === 4) selected = 13;
      else if (tab === 4 || selected > 12) selected = 3;
      tab = i;
      render();
      break;
    case "wear":
    case "slot":
      if (tab !== 4 || !b.follower) tab = 0;
      selected = i;
      render();
      if (window.matchMedia("(max-width: 900px)").matches)
        show(slotNames()[i], detail(), "small mobileEdit");
      break;
    case "item":
      pickItem();
      break;
    case "unequip":
      dialog.close();
      replaceItem("");
      break;
    case "resetStats":
      const actor = currentActor();
      if (
        tab === 0 &&
        b.upload &&
        b.upload.items[selected] === actor.gear[selected].id
      ) {
        actor.gear[selected].must = [...b.upload.observed[selected]];
        actor.gear[selected].alt = [];
      } else
        actor.gear[selected] = (tab === 4 ? followerStats : priorities)(
          actor,
          selected,
          actor.gear[selected].id,
        );
      dirty = true;
      dialog.close();
      render();
      break;
    case "add":
    case "replace":
      pickRoll(i, key);
      break;
    case "swap":
    case "remove":
    case "up":
      updateStats(i, key, action);
      break;
    case "cube":
      picker(
        "选择萃取",
        [
          ["", "移除威能"],
          ...cubeOptions(b, i).map(([id, x]) => [
            id,
            x.name,
            itemIcon(id),
            x.en + " " + x.effect,
          ]),
        ],
        (id) => {
          b.cube[i] = id;
          dirty = true;
          render();
        },
      );
      break;
    case "season":
    case "copy":
    case "save":
      seasonForm(action);
      break;
    case "rename":
      show(
        "修改配装名称",
        `<form id="rename"><input maxlength="65" required value="${e(b.name)}"><div class="actions"><button class="gold">确定</button></div></form>`,
        "small",
      );
      $("#rename input").select();
      $("#rename").onsubmit = (ev) => {
        ev.preventDefault();
        const name = $("#rename input").value.trim();
        if (name) {
          b.name = name;
          dirty = true;
          dialog.close();
          render();
        }
      };
      break;
    case "backup":
      backup();
      break;
    case "export":
      exportData();
      break;
    case "paste":
      loadBackup($("#pasteData").value);
      break;
    case "import":
      dialog.append($("#import"));
      $("#import").click();
      break;
  }
});
document.addEventListener("change", (event) => {
  const el = event.target;
  if (!el.dataset.field) return;
  const [field, arg] = el.dataset.field.split(":"),
    i = Number(arg),
    v = el.value;
  if (field === "part") {
    selected = Number(v);
    render();
    return;
  }
  if (field === "libraryTheme") {
    library("templates", filterHero, "", v);
    return;
  }
  if (field === "fskill") b.follower.skills[i] = Number(v);
  if (field === "filterTheme") {
    library("saved", filterHero, v);
    return;
  }
  if (field === "special" && arg === "eth") {
    selected = 11;
    replaceItem(v || templates[b.template].items[11]);
    return;
  }
  if (field === "special") {
    b.special[arg] = v;
    if (arg === "head" || arg === "weapon") delete b.special[arg + "Bonus"];
  }
  if (field === "gem") b.gems[i] = v;
  if (field === "passive") {
    b.passive[i] = v;
    if (b.special.passive === v) delete b.special.passive;
  }
  if (field === "active") b.active[i] = [v, ""];
  if (field === "rune") b.active[i][1] = v;
  dirty = true;
  render();
});
document.addEventListener("input", (event) => {
  const k = event.target.dataset.note;
  if (k) {
    b[k] = event.target.value;
    markDirty();
  }
});
window.addEventListener("beforeunload", (event) => {
  if (dirty) {
    event.preventDefault();
    event.returnValue = true;
  }
});
async function init() {
  try {
    if (window.claude) {
      db = await claude.use("db");
      downloads = await claude.use("downloads");
      if (!db) throw Error("无法打开本机数据库");
    }
    saved = await readSaved();
    if (saved.length) b = copy(saved[0]);
  } catch (error) {
    storeError = true;
    toast("本机存储暂不可用，可导出备份");
    console.error(error);
  }
  render();
}
init();
