const gearOverlay = (() => {
  let popup, lastActor, index;
  const labels = (keys) => keys.map((key) => stats[key][0]).join(" · ");

  let choice = "draft";
  function builds() {
    const list = [{ key: "draft", label: "当前", build: b }];
    for (const build of saved) {
      if (tab === 4 && !build.follower) continue;
      list.push({ key: "saved:" + build.id, label: "我的", build });
    }
    const order = [b.hero, ...classOrder.filter((key) => key !== b.hero)];
    for (const hero of order) {
      templates.forEach((build, i) => {
        if (build.hero === hero) list.push({ key: "template:" + i, label: "模板", build, i });
      });
    }
    return list;
  }

  function titleOf(entry) {
    const { build, label } = entry;
    const theme = themeName(entry.i === undefined ? build : b);
    return [label, heroes[build.hero].name, build.name, theme].join(" · ");
  }

  function snapshot(entry) {
    const build = entry.i === undefined ? entry.build : fromTemplate(entry.i, b);
    const actor = tab === 4 ? build.follower : build;
    const title = titleOf(entry) + (tab === 4 ? " · " + followers[actor.hero].name : "");
    const rows = [];
    for (const [i, entry] of actor.gear.entries()) {
      if (i === 12 && tab === 4 && actor.hero !== "templar") continue;
      rows.push([
        slotNames()[i], items[entry.id]?.name || "空位",
        labels(entry.must.filter((key) => !stats[key][1])),
        labels(entry.must.filter((key) => stats[key][1])), labels(entry.alt),
      ]);
    }
    const start = rows.findIndex(([slot]) => slot === slotNames()[selected]);
    return { title, rows, start: Math.max(0, start) };
  }

  function serialize(entry) {
    const { title, rows, start } = snapshot(entry);
    return [[title.slice(0, 80), start], ...rows]
      .map((row) => row.map((field) => String(field).replace(/[\t\r\n]/g, " ")).join("\t"))
      .join("\n");
  }

  async function encode(cards) {
    const data = new Blob([cards.join("\n\n")]);
    const gzip = typeof CompressionStream === "function";
    const stream = gzip ? data.stream().pipeThrough(new CompressionStream("gzip")) : data.stream();
    const bytes = new Uint8Array(await new Response(stream).arrayBuffer());
    if (bytes.length > 17500) return null;
    const encoded = btoa(String.fromCharCode(...bytes))
      .replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
    return (gzip ? "d3gear:pack/" : "d3gear:show/") + encoded;
  }

  async function prepare(link, note) {
    const cards = builds().slice(0, 200).map(serialize);
    let url = await encode(cards);
    // Windows limits protocol command length. Prefer the draft and recent saves.
    while (!url && cards.length > 1) {
      cards.length = Math.ceil(cards.length / 2);
      url = await encode(cards);
    }
    if (!url) throw new Error();
    link.href = url;
    link.textContent = "打开 Windows 透明浮层 ↗";
    note.textContent = "本次可切换 " + cards.length + " 套，修改后重新打开即可更新。";
  }

  function menu() {
    if (!currentActor()) return toast("请先选择随从或切换到角色装备");
    const pip = !!window.documentPictureInPicture;
    show("游戏浮层",
      '<p>建议游戏使用无边框窗口。当前将显示' + (tab === 4 ? "随从" : "角色") + '的装备和词条。</p>' +
      '<a class="overlayLaunch">正在准备流派…</a>' +
      '<p>安装 D3Tools 2.6.1 及以上版本后允许浏览器打开应用。<span id="overlayCount"></span></p>' +
      '<p>按住 Ctrl + Alt，↑ ↓ 切流派，← → 切部位，L 切换鼠标穿透。</p>' +
      '<a href="https://github.com/LiuSmallBlack/D3Tools/releases/latest/download/D3Tools-Setup.exe">下载 Windows 安装包</a><hr>' +
      btn("overlayWeb", pip ? "浏览器置顶画中画" : "打开独立小窗", "ExternalLink") +
      '<p>' + (pip ? '画中画随编辑同步更新。' : '普通小窗可用 PowerToys 的 Win + Ctrl + T 置顶。') + '</p>',
      "small");
    const link = dialog.querySelector(".overlayLaunch");
    prepare(link, $("#overlayCount")).catch(() => { link.textContent = "请使用浏览器小窗"; });
  }

  function refresh(step = 0) {
    if (!popup || popup.closed) return;
    if (!currentActor()) {
      popup.document.body.textContent = "当前未选择随从";
      lastActor = null;
      return;
    }
    const list = builds();
    if (lastActor !== currentActor()) choice = "draft";
    const entry = list.find((x) => x.key === choice) || list[0];
    choice = entry.key;
    const { title, rows, start } = snapshot(entry);
    if (lastActor !== currentActor()) index = start;
    lastActor = currentActor();
    index = (index + step + rows.length) % rows.length;
    const [slot, item, ...groups] = rows[index];
    const doc = popup.document;
    doc.title = slot + " · " + item;
    doc.body.innerHTML = '<select id="flow" aria-label="切换流派">' +
      options(list.map((x) => [x.key, titleOf(x)]), choice) + '</select><header><button aria-label="上一件">‹</button><select aria-label="装备部位">' +
      options(rows.map(([name], i) => [i, name]), index) + '</select><button aria-label="下一件">›</button></header>' +
      '<small>' + e(title) + '</small><h2>' + e(item) + '</h2>' +
      groups.map((text, i) => text ? '<section><b>' + ["主要", "次要", "备选"][i] + '</b>' + e(text) + '</section>' : '').join('') +
      (groups.some(Boolean) ? '' : '<small>未选择词条</small>');
    const [prev, next] = doc.querySelectorAll("button");
    prev.onclick = () => refresh(-1);
    next.onclick = () => refresh(1);
    doc.querySelector("#flow").onchange = (event) => {
      choice = event.target.value;
      const next = snapshot(list.find((x) => x.key === choice));
      index = Math.max(0, next.rows.findIndex(([name]) => name === slot));
      refresh();
    };
    doc.querySelector("header select").onchange = (event) => {
      index = Number(event.target.value);
      refresh();
    };
  }

  async function openWeb() {
    try {
      if (!popup || popup.closed) {
        popup = window.documentPictureInPicture
          ? await window.documentPictureInPicture.requestWindow({ width: 342, height: 390 })
          : window.open("", "_blank", "popup,width=342,height=390");
        if (!popup) throw new Error();
        const style = popup.document.createElement("style");
        style.textContent =
          "body{background:#111215;color:#f2ece3;font:15px/1.6 system-ui;margin:14px;overflow-wrap:anywhere}" +
          "#flow{width:100%;margin-bottom:8px;text-align:left}header{display:flex;gap:8px;margin-bottom:10px}select,button{background:#232125;color:#efcc90;border:1px solid #635133;border-radius:5px;height:32px;font-size:16px}" +
          "button{width:44px;cursor:pointer}select{flex:1;text-align:center}small{color:#bcb7af}h2{font-size:19px;color:#f0bd76;margin:2px 0 10px}" +
          "section{display:grid;grid-template-columns:45px 1fr;border-top:1px solid #333;padding:7px 0}b{color:#9acbaf;font-weight:500}section+section b{color:#b3bccc}";
        popup.document.head.append(style);
        popup.document.onkeydown = (event) => {
          if (event.target.tagName === "SELECT") return;
          if (event.key === "ArrowLeft") refresh(-1);
          if (event.key === "ArrowRight") refresh(1);
        };
      }
      dialog.close();
      lastActor = null;
      refresh();
      popup.focus();
    } catch {
      toast("小窗打开失败，请允许弹窗或使用 Windows 透明浮层");
    }
  }
  return { menu, openWeb, refresh };
})();
