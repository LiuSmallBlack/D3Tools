const gearOverlay = (() => {
  let popup, lastActor, index, actorKey;
  const labels = (keys) => keys.map((key) => stats[key][0]).join(" · ");

  let view = 0;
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
        labels(entry.must.filter((key) => stats[key][1])), entry.alt.map((key) => alternateLabel(actor, i, key)).join(" · "),
        i, itemSprite(entry.id, i), gearColor(items[entry.id]),
      ]);
    }
    const start = rows.findIndex(([slot]) => slot === slotNames()[selected]);
    return { rows, start: Math.max(0, start) };
  }

  function skillRows(actor, follower) {
    if (follower) {
      const data = followers[actor.hero];
      const all = actor.gear[13].id === data.relics[1];
      const names = all ? data.skills : actor.skills.map((i) => data.skills[i]);
      return names.map((name, i) => ["技能 " + (i + 1), name]);
    }
    const hero = heroes[actor.hero];
    const rows = actor.active.map(([key, rune], i) => {
      const skill = hero.skills[key];
      return [["左键", "右键", "1", "2", "3", "4"][i], skill?.[0] || "未选择",
        skill ? skill[1]?.[rune] || "无符文" : ""];
    });
    return rows.concat(actor.passive.map((key) => ["被动", hero.passive[key] || "未选择"]));
  }

  function powers(build) {
    return cubeLabels(build).map((label, i) => {
      const id = build.cube[i];
      const inferred = i === 2 && id === royal && sourceProfile(build)?.inferredRoyal;
      return [label, items[id]?.name || "未选择", inferred ? "按套装推断" : ""];
    });
  }

  function serialize(title, actor, kind, flow) {
    const { rows, start } = snapshot(actor, kind !== "hero");
    const skills = skillRows(actor, kind !== "hero").map((row) => ["S", ...row]);
    const cube = kind === "hero" ? powers(actor).map((row) => ["C", ...row]) : [];
    return [[title.slice(0, 80), start, kind, flow, portraitIndex[portraitHero(actor.hero)]], ...rows, ...skills, ...cube]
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
      '<p>安装 D3Tools 2.7.2 及以上版本后允许浏览器打开应用。<span id="overlayCount"></span></p>' +
      '<p>按住 Ctrl + Alt，↑ ↓ 切流派，← → 切部位，F 切随从，V 切词条、技能和萃取，L 切换鼠标穿透。</p>' +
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

    if (lastActor !== currentActor()) index = start;
    lastActor = currentActor();
    if (typeof step === "string") index = Math.max(0, rows.findIndex(([name]) => name === step));
    else index = (index + step + rows.length) % rows.length;
    const [slot, item, primary, secondary, alternate] = rows[index];
    const groups = [primary, secondary, alternate];
    const doc = popup.document;
    const tabs = ["词条", "技能", "萃取"];
    const rails = gearRails(actorKey !== "hero").map((parts) => {
      const buttons = parts.map((part) => {
        const pos = rows.findIndex((row) => row[5] === part);
        if (pos < 0) return "";
        const [name, gear] = rows[pos];
        const label = e(name + " · " + gear);
        return '<button data-slot="' + pos + '" title="' + label + '" aria-label="' + label +
          '" aria-pressed="' + (!view && index === pos) + '" class="' + rows[pos][7] + '">' +
          itemIcon(actor.gear[part].id, part) + '<span>' + e(gear === '空位' ? name + ' · 空' : gear) + '</span></button>';
      });
      return '<aside>' + buttons.join("") + '</aside>';
    });
    let middle = '<h2>' + e(item) + '</h2>' +
      groups.map((text, i) => text ? '<section style="flex-grow:' + text.split(' · ').length + '"><b>' + ["主要", "次要", "备选"][i] + '</b><div>' +
        text.split(" · ").map((stat) => '<div>' + e(stat) + '</div>').join('') + '</div></section>' : '').join('') +
      (groups.some(Boolean) ? '' : '<small>未选择词条</small>');
    if (view) {
      const lines = view === 1 ? skillRows(actor, actorKey !== "hero") : powers(build);
      middle = (view === 2 ? '<h2>角色 · 卡奈魔盒</h2>' : '') + lines.map(([key, value, detail]) =>
        '<section><b>' + e(key) + '</b><div>' + e(value) +
        (detail ? '<small>' + e(detail) + '</small>' : '') + '</div></section>').join('');
    }
    doc.title = view ? tabs[view] : item;
    doc.body.innerHTML = '<header><select id="flow" aria-label="切换流派">' +
      options(list.map((x) => [x.key, titleOf(x)]), choice) + '</select><select id="actor" aria-label="角色与随从">' +
      options(people, actorKey) + '</select></header><main>' + art(portraitHero(actor.hero), 'portrait') + rails[0] + '<article><nav>' +
      tabs.map((label, i) => '<button aria-pressed="' + (i === view) + '">' + label + '</button>').join('') +
      '</nav><div class="details page' + view + '" aria-live="polite">' + middle + '</div></article>' + rails[1] + '</main>';
    doc.querySelectorAll("nav button").forEach((button, i) => {
      button.onclick = () => { view = i; refresh(); };
    });
    doc.querySelectorAll("[data-slot]").forEach((button) => {
      button.onclick = () => { view = 0; index = Number(button.dataset.slot); refresh(); };
    });
    doc.querySelector("#flow").onchange = (event) => {
      choice = event.target.value;
      refresh(slot);
    };
    doc.querySelector("#actor").onchange = (event) => {
      actorKey = event.target.value;
      refresh(slot);
    };

  }

  async function openWeb() {
    try {
      if (!popup || popup.closed) {
        popup = window.documentPictureInPicture
          ? await window.documentPictureInPicture.requestWindow({ width: 472, height: 590 })
          : window.open("", "_blank", "popup,width=472,height=590");
        if (!popup) throw new Error();
        const style = popup.document.createElement("link");
        style.rel = "stylesheet";
        style.href = new URL("overlay.css?v=272", location.href).href;
        popup.document.head.append(style);
        popup.document.onkeydown = (event) => {
          if (event.target.tagName === "SELECT") return;
          if (["ArrowLeft", "ArrowRight"].includes(event.key)) view = 0;
          if (event.key === "ArrowLeft") refresh(-1);
          if (event.key === "ArrowRight") refresh(1);
        };
      }
      dialog.close();
      view = 0;
      lastActor = undefined;
      refresh();
      popup.focus();
    } catch {
      toast("小窗打开失败，请允许弹窗或使用 Windows 透明浮层");
    }
  }
  return { menu, openWeb, refresh };
})();
