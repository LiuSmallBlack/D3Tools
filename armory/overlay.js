const gearOverlay = (() => {
  let popup, lastActor, index, actorKey;
  const labels = (keys) => keys.map((key) => stats[key][0]).join(" · ");

  let choice = "draft";
  function builds() {
    const list = [{ key: "draft", label: "当前", build: b }];
    for (const build of saved) {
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

  const presets = Object.keys(companionKits).map((hero) => makeFollower(hero, "push"));

  function actors(build) {
    const result = [["hero", "角色", build]];
    for (const preset of presets) {
      const configured = build.follower?.hero === preset.hero;
      const label = followers[preset.hero].name + (configured ? " · 方案" : " · 冲层预设");
      result.push([preset.hero, label, configured ? build.follower : preset]);
    }
    return result;
  }

  function snapshot(actor, follower) {
    const parts = follower ? companionSlots : slots;
    const rows = [];
    for (const [i, entry] of actor.gear.entries()) {
      if (i === 12 && follower && actor.hero !== "templar") continue;
      rows.push([
        parts[i], items[entry.id]?.name || "空位",
        labels(entry.must.filter((key) => !stats[key][1])),
        labels(entry.must.filter((key) => stats[key][1])), labels(entry.alt),
      ]);
    }
    const start = rows.findIndex(([slot]) => slot === slotNames()[selected]);
    return { rows, start: Math.max(0, start) };
  }

  function serialize(title, actor, kind, flow) {
    const { rows, start } = snapshot(actor, kind !== "hero");
    return [[title.slice(0, 80), start, kind, flow], ...rows]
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
    const cards = builds().slice(0, 200).map((entry, i) => {
      const build = entry.i === undefined ? entry.build : fromTemplate(entry.i, b);
      const group = [serialize(titleOf(entry), build, "hero", i)];
      if (build.follower) {
        const f = build.follower;
        group.push(serialize(followers[f.hero].name + " · 方案", f, f.hero, i));
      }
      return group.join("\n\n");
    });
    // Each preset travels once and is shared by builds without that follower.
    const shared = presets.map((f) => serialize(followers[f.hero].name + " · 冲层预设", f, f.hero, -1));
    const initial = tab === 4 && b.follower ? b.follower.hero : "hero";
    const pack = () => encode([initial, ...shared, ...cards]);
    let url = await pack();
    // Windows limits protocol command length. Prefer the draft and recent saves.
    while (!url && cards.length > 1) {
      cards.length = Math.ceil(cards.length / 2);
      url = await pack();
    }
    if (!url) throw new Error();
    link.href = url;
    link.textContent = "打开 Windows 透明浮层 ↗";
    note.textContent = "本次可切换 " + cards.length + " 套，修改后重新打开即可更新。";
  }

  function menu() {
    const pip = !!window.documentPictureInPicture;
    show("游戏浮层",
      '<p>建议游戏使用无边框窗口。可在浮层中切换角色和三名随从。</p>' +
      '<a class="overlayLaunch">正在准备流派…</a>' +
      '<p>安装 D3Tools 2.6.2 及以上版本后允许浏览器打开应用。<span id="overlayCount"></span></p>' +
      '<p>按住 Ctrl + Alt，↑ ↓ 切流派，← → 切部位，F 切随从，L 切换鼠标穿透。</p>' +
      '<a href="https://github.com/LiuSmallBlack/D3Tools/releases/latest/download/D3Tools-Setup.exe">下载 Windows 安装包</a><hr>' +
      btn("overlayWeb", pip ? "浏览器置顶画中画" : "打开独立小窗", "ExternalLink") +
      '<p>' + (pip ? '画中画随编辑同步更新。' : '普通小窗可用 PowerToys 的 Win + Ctrl + T 置顶。') + '</p>',
      "small");
    const link = dialog.querySelector(".overlayLaunch");
    prepare(link, $("#overlayCount")).catch(() => { link.textContent = "请使用浏览器小窗"; });
  }

  function refresh(step = 0) {
    if (!popup || popup.closed) return;
    const list = builds();
    if (lastActor !== currentActor()) {
      choice = "draft";
      actorKey = tab === 4 && b.follower ? b.follower.hero : "hero";
    }
    const entry = list.find((x) => x.key === choice) || list[0];
    choice = entry.key;
    const build = entry.i === undefined ? entry.build : fromTemplate(entry.i, b);
    const people = actors(build);
    const actor = people.find(([key]) => key === actorKey)[2];
    const { rows, start } = snapshot(actor, actorKey !== "hero");
    const title = titleOf(entry);
    if (lastActor !== currentActor()) index = start;
    lastActor = currentActor();
    if (typeof step === "string") index = Math.max(0, rows.findIndex(([name]) => name === step));
    else index = (index + step + rows.length) % rows.length;
    const [slot, item, ...groups] = rows[index];
    const doc = popup.document;
    doc.title = slot + " · " + item;
    doc.body.innerHTML = '<select id="flow" aria-label="切换流派">' +
      options(list.map((x) => [x.key, titleOf(x)]), choice) + '</select><select id="actor" aria-label="角色与随从">' +
      options(people, actorKey) + '</select><header><button aria-label="上一件">‹</button><select aria-label="装备部位">' +
      options(rows.map(([name], i) => [i, name]), index) + '</select><button aria-label="下一件">›</button></header>' +
      '<small>' + e(title) + '</small><h2>' + e(item) + '</h2>' +
      groups.map((text, i) => text ? '<section><b>' + ["主要", "次要", "备选"][i] + '</b><div>' +
        text.split(" · ").map((stat) => '<div>' + e(stat) + '</div>').join('') + '</div></section>' : '').join('') +
      (groups.some(Boolean) ? '' : '<small>未选择词条</small>');
    const [prev, next] = doc.querySelectorAll("button");
    prev.onclick = () => refresh(-1);
    next.onclick = () => refresh(1);
    doc.querySelector("#flow").onchange = (event) => {
      choice = event.target.value;
      refresh(slot);
    };
    doc.querySelector("#actor").onchange = (event) => {
      actorKey = event.target.value;
      refresh(slot);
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
          ? await window.documentPictureInPicture.requestWindow({ width: 342, height: 510 })
          : window.open("", "_blank", "popup,width=342,height=510");
        if (!popup) throw new Error();
        const style = popup.document.createElement("style");
        style.textContent =
          "body{background:#111215;color:#f2ece3;font:15px/1.6 system-ui;margin:14px;overflow-wrap:anywhere}" +
          "#flow,#actor{width:100%;margin-bottom:8px;text-align:left}header{display:flex;gap:8px;margin-bottom:10px}select,button{background:#232125;color:#efcc90;border:1px solid #635133;border-radius:5px;height:32px;font-size:16px}" +
          "button{width:44px;cursor:pointer}select{flex:1;text-align:center}small{color:#bcb7af}h2{font-size:19px;color:#f0bd76;margin:2px 0 10px}" +
          "section{display:grid;grid-template-columns:45px 1fr;border-top:1px solid #333;padding:4px 0}b{color:#9acbaf;font-weight:500}section+section b{color:#b3bccc}";
        popup.document.head.append(style);
        popup.document.onkeydown = (event) => {
          if (event.target.tagName === "SELECT") return;
          if (event.key === "ArrowLeft") refresh(-1);
          if (event.key === "ArrowRight") refresh(1);
        };
      }
      dialog.close();
      lastActor = undefined;
      refresh();
      popup.focus();
    } catch {
      toast("小窗打开失败，请允许弹窗或使用 Windows 透明浮层");
    }
  }
  return { menu, openWeb, refresh };
})();
