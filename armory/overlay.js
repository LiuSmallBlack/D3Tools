const gearOverlay = (() => {
  let popup, lastActor, index;
  const labels = (keys) => keys.map((key) => stats[key][0]).join(" · ");

  function snapshot() {
    const actor = currentActor();
    const name = tab === 4 ? followers[actor.hero].name : heroes[b.hero].name;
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
    return { title: name + " · " + b.name, rows, start: Math.max(0, start) };
  }

  function nativeUrl() {
    const { title, rows, start } = snapshot();
    const data = [[title.slice(0, 80), start], ...rows]
      .map((row) => row.map((field) => String(field).replace(/[\t\r\n]/g, " ")).join("\t"))
      .join("\n");
    const encoded = btoa(String.fromCharCode(...new TextEncoder().encode(data)))
      .replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
    return "d3gear:show/" + encoded;
  }

  function menu() {
    if (!currentActor()) return toast("请先选择随从或切换到角色装备");
    const pip = !!window.documentPictureInPicture;
    show("游戏浮层",
      '<p>建议游戏使用无边框窗口。当前将显示' + (tab === 4 ? "随从" : "角色") + '的装备和词条。</p>' +
      '<a class="overlayLaunch" href="' + nativeUrl() + '">打开 Windows 透明浮层 ↗</a>' +
      '<p>安装 D3Tools 2.6 及以上版本后允许浏览器打开应用。修改配装后重新打开即可更新。</p>' +
      '<p>Ctrl + Alt + ← / → 切换部位，Ctrl + Alt + L 锁定或解锁鼠标穿透。</p>' +
      '<a href="https://github.com/LiuSmallBlack/D3Tools/releases/latest/download/D3Tools-Setup.exe">下载 Windows 安装包</a><hr>' +
      btn("overlayWeb", pip ? "浏览器置顶画中画" : "打开独立小窗", "ExternalLink") +
      '<p>' + (pip ? '画中画随编辑同步更新。' : '普通小窗可用 PowerToys 的 Win + Ctrl + T 置顶。') + '</p>',
      "small");
  }

  function refresh(step = 0) {
    if (!popup || popup.closed) return;
    if (!currentActor()) {
      popup.document.body.textContent = "当前未选择随从";
      lastActor = null;
      return;
    }
    const { title, rows, start } = snapshot();
    if (lastActor !== currentActor()) index = start;
    lastActor = currentActor();
    index = (index + step + rows.length) % rows.length;
    const [slot, item, ...groups] = rows[index];
    const doc = popup.document;
    doc.title = slot + " · " + item;
    doc.body.innerHTML = '<header><button aria-label="上一件">‹</button><select aria-label="装备部位">' +
      options(rows.map(([name], i) => [i, name]), index) + '</select><button aria-label="下一件">›</button></header>' +
      '<small>' + e(title) + '</small><h2>' + e(item) + '</h2>' +
      groups.map((text, i) => text ? '<section><b>' + ["主要", "次要", "备选"][i] + '</b>' + e(text) + '</section>' : '').join('') +
      (groups.some(Boolean) ? '' : '<small>未选择词条</small>');
    const [prev, next] = doc.querySelectorAll("button");
    prev.onclick = () => refresh(-1);
    next.onclick = () => refresh(1);
    doc.querySelector("select").onchange = (event) => {
      index = Number(event.target.value);
      refresh();
    };
  }

  async function openWeb() {
    try {
      if (!popup || popup.closed) {
        popup = window.documentPictureInPicture
          ? await window.documentPictureInPicture.requestWindow({ width: 342, height: 330 })
          : window.open("", "_blank", "popup,width=342,height=330");
        if (!popup) throw new Error();
        const style = popup.document.createElement("style");
        style.textContent =
          "body{background:#111215;color:#f2ece3;font:15px/1.6 system-ui;margin:14px;overflow-wrap:anywhere}" +
          "header{display:flex;gap:8px;margin-bottom:10px}select,button{background:#232125;color:#efcc90;border:1px solid #635133;border-radius:5px;height:32px;font-size:16px}" +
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
