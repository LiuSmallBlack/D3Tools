const liveUrl = "http://113.249.111.107:10007/live/cn.json";
let feed,
  failed = false,
  loadingFeed,
  liveBuilds = [],
  liveHero = "",
  livePage = "gear";
const dateLabel = (ms) =>
  new Date(ms).toLocaleString("zh-CN", {
    timeZone: "Asia/Shanghai",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
  });

// The template is used for later theme suggestions only. Never fill missing gear from it.
function uploadedBuild(row, theme) {
  if (
    !classOrder.includes(row.hero) ||
    !Number.isFinite(row.captured) ||
    !Array.isArray(row.items) ||
    row.items.length !== slots.length ||
    !row.items.every(
      (id) => typeof id === "string" && (!id || Object.hasOwn(items, id)),
    ) ||
    !Array.isArray(row.observed) ||
    row.observed.length !== slots.length ||
    !row.observed.every(
      (list) =>
        Array.isArray(list) &&
        list.every((k) => typeof k === "string" && Object.hasOwn(stats, k)),
    )
  )
    return null;
  let template,
    highest = -1;
  templates.forEach((entry, index) => {
    if (entry.hero !== row.hero) return;
    const matched = entry.items.filter(
      (id) => id && row.items.includes(id),
    ).length;
    const score =
      matched + (row.active.some(([key]) => key === entry.focus) ? 3 : 0);
    if (score > highest) {
      template = index;
      highest = score;
    }
  });
  const build = fromTemplate(template, { theme }, true);
  build.gear = row.items.map((id, i) => ({
    id,
    must: [...new Set(row.observed[i])],
    alt: [],
  }));
  build.active = copy(row.active);
  build.passive = [...row.passive];
  build.gems = [...row.gems];
  build.cube = cubeLabels(build).map((_, i) => row.cube[i] || "");
  build.follower = defaultFollower(build);
  const mainSet = setProgress(build).find((x) => x.max === 6 && x.n >= 4);
  build.name =
    (mainSet?.name || items[row.items[11]].name) +
    " · " +
    String(row.player).slice(0, 32);
  build.upload = {
    player: String(row.player).slice(0, 32),
    captured: row.captured,
    items: [...row.items],
    observed: copy(row.observed),
    theme,
  };
  if (
    !validate(build) ||
    build.gear.some((g, i) => g.id && !canEquip(build, i, g.id))
  )
    return null;
  return build;
}
async function loadLive() {
  if (loadingFeed) return;
  loadingFeed = true;
  renderLive();
  failed = false;
  try {
    const response = await fetch(liveUrl, {
      cache: "no-store",
      signal: AbortSignal.timeout(12000),
    });
    if (!response.ok) throw Error("feed");
    const data = await response.json();
    if (
      !Object.hasOwn(themes, data.theme) ||
      !data.boards ||
      !Array.isArray(data.builds)
    )
      throw Error("format");
    const builds = [];
    for (const row of data.builds) {
      try {
        const build = uploadedBuild(row, data.theme);
        if (build) builds.push(build);
      } catch {
        /* Skip incomplete records without interrupting other classes. */
      }
    }
    feed = data;
    liveBuilds = builds;
  } catch {
    failed = true;
    if (!feed)
      liveBuilds = cn
        .filter((row) => row.activity === "大秘境")
        .map(fromProfile);
  } finally {
    loadingFeed = false;
    renderLive();
  }
}
function livePanel() {
  liveHero = "";
  livePage = "gear";
  show("国服天梯与配装", '<div id="livePanel"></div>', "wide");
  loadLive();
}
setInterval(() => {
  if (!document.hidden && dialog.open && $("#livePanel")) loadLive();
}, 600000);
function soloBoard() {
  const hero = liveHero || b.hero;
  const board = feed?.boards[hero];
  if (!board) return cnResults(hero, b.theme) || "<p>暂未获取到单人成绩。</p>";
  const current = board.season === feed.season;
  const cycle = ["conflict", "shard", "free", "ether", "shadow", "light"];
  const seasonTheme = cycle[(board.season - 35) % cycle.length];
  const title =
    (themes[seasonTheme]?.[0] || "") +
    (current ? " · 本轮" : " · 往期归档，本轮尚未收录");
  const rows = board.rows.map(([rank, name, tier, ms, ts]) => {
    const duration =
      Math.floor(ms / 60000) +
      ":" +
      ((ms % 60000) / 1000).toFixed(3).padStart(6, "0");
    return `<tr><td>${e(rank)}</td><td>${e(name)}</td><td>${e(tier)}</td><td>${duration}</td><td>${dateLabel(ts * 1000)}</td></tr>`;
  });
  return `<div class="cnHistory"><h3>${heroes[hero].name} · ${title}</h3>
    <p>普通赛季单人大秘境 · 职业总榜。公开成绩未附通关装备。榜单读取于 ${dateLabel(board.fetched * 1000)}。</p>
    <table><thead><tr><th>排名</th><th>玩家</th><th>层数</th><th>用时</th><th>通关时间</th></tr></thead><tbody>${rows.join("")}</tbody></table></div>`;
}
function renderLive() {
  const node = $("#livePanel");
  if (!node || !dialog.open) return;
  const gear = livePage === "gear";
  const keys = gear ? ["", ...classOrder] : classOrder;
  const lines = [];
  liveBuilds.forEach((x, i) => {
    if (liveHero && x.hero !== liveHero) return;
    const time = x.upload
      ? dateLabel(x.upload.captured)
      : "内置 · " + cnLabel(sourceProfile(x));
    lines.push(`<div class="liveRow"><button data-do="inspectLive:${i}">${art(x.hero, "thumb")}<span>
      <small>${heroes[x.hero].name} · ${time}</small><strong>${e(x.name)}</strong>
      <small>${e(items[x.gear[11].id]?.name)} · ${e(x.gems.filter(Boolean).join(" / "))}</small></span></button>
      ${btn("cloneLive:" + i, "复制为我的配装", "Copy")}</div>`);
  });
  const sync = feed ? (gear ? feed.synced : feed.checked) : 0;
  const status = sync ? "服务器同步于 " + dateLabel(sync * 1000) : "等待同步";
  const hint =
    failed || (!loadingFeed && !feed)
      ? "连接失败 · " + (feed ? "上次读取" : "内置资料")
      : status;
  node.innerHTML = `<div class="pair liveHead"><div class="filters">${btn("livePage:gear", "大秘境实装", "", gear ? "on" : "")}${btn("livePage:solo", "单人天梯", "", gear ? "" : "on")}</div>
    ${btn("refreshLive", loadingFeed ? "读取中…" : "刷新", "RefreshCcw")}</div>
    <div class="filters">${keys.map((k) => btn("liveHero:" + k, k ? heroes[k].name : "全部", "", k === liveHero ? "on" : "")).join("")}</div>
    <p><a target="_blank" rel="noreferrer" href="https://wuwangcc.com/">D3Speed ↗</a>　${hint} · 每 10 分钟检查</p>
    ${
      gear
        ? `<p>${feed ? themes[feed.theme][0] + " · " : ""}${lines.length} 套 · 玩家公开上传，单人或组队未知。点击装备方案预览。</p>
      ${lines.join("") || (loadingFeed ? "" : "<p>该职业暂无可用实装，可切换到全部职业。</p>")}`
        : soloBoard()
    }`;
}
function cloneBuild(source) {
  const next = copy(source);
  next.id = "";
  next.name = source.name.slice(0, 59) + " · 副本";
  const save = () => persist(next, true);
  if (dirty && source !== b)
    confirmAction(
      "复制配装",
      "当前有未保存修改，继续将打开新副本。",
      "丢弃修改并复制",
      save,
    );
  else save();
}
