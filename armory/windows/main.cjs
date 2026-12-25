const { app, BrowserWindow, Menu, dialog, shell } = require("electron");
const path = require("node:path");
const { pathToFileURL } = require("node:url");

const start = pathToFileURL(path.join(__dirname, "index.html")).href;
let win;
function createWindow() {
  Menu.setApplicationMenu(null);
  win = new BrowserWindow({
    width: 1500,
    height: 1000,
    minWidth: 960,
    minHeight: 650,
    backgroundColor: "#101217",
    show: false,
    title: "暗黑3配装工坊",
    icon: path.join(__dirname, "armory.ico"),
    webPreferences: {
      nodeIntegration: false,
      contextIsolation: true,
      sandbox: true,
      devTools: false,
    },
  });
  const web = win.webContents;
  web.session.setPermissionRequestHandler((_web, _permission, respond) =>
    respond(false),
  );
  web.on("will-navigate", (event, url) => {
    if (url === start) return;
    event.preventDefault();
    if (/^d3gear:(?:show|pack)\/[A-Za-z0-9_-]{1,24000}$/.test(url)) {
      shell.openExternal(url).catch(() => dialog.showErrorBox("浮层不可用", "请安装 D3Tools 2.6 或更新版本。"));
    }
  });
  web.setWindowOpenHandler(({ url }) => {
    if (url === "about:blank") {
      return { action: "allow", overrideBrowserWindowOptions: {
        alwaysOnTop: true, width: 342, height: 360,
        webPreferences: { sandbox: true, nodeIntegration: false, contextIsolation: true },
      } };
    }
    const target = new URL(url);
    if (
      target.protocol === "https:" &&
      ["wuwangcc.com", "d3.blizzard.cn", "news.blizzard.com", "us.diablo3.blizzard.com", "maxroll.gg", "www.icy-veins.com"].includes(
        target.hostname,
      )
    )
      shell.openExternal(url);
    return { action: "deny" };
  });
  web.on("will-prevent-unload", (event) => {
    const answer = dialog.showMessageBoxSync(win, {
      type: "question",
      message: "配装有未保存的修改",
      buttons: ["继续编辑", "放弃修改并关闭"],
      defaultId: 0,
      cancelId: 0,
    });
    if (answer === 1) event.preventDefault();
  });
  web.session.on("will-download", (event, file) => {
    if (
      !file.getURL().startsWith("blob:") ||
      !file.getFilename().endsWith(".json")
    ) {
      event.preventDefault();
      return;
    }
    file.setSaveDialogOptions({
      title: "保存配装备份",
      defaultPath: path.join(
        app.getPath("downloads"),
        path.basename(file.getFilename()),
      ),
      filters: [{ name: "配装备份", extensions: ["json"] }],
    });
    file.once("done", (_event, state) => {
      if (state === "interrupted")
        dialog.showErrorBox("导出失败", "请选择可写入的目录后重试。");
    });
  });
  win.once("ready-to-show", () => win.show());
  win.loadURL(start).catch((error) => {
    dialog.showErrorBox("启动失败", error.message);
    app.quit();
  });
}
if (!app.requestSingleInstanceLock()) app.quit();
else {
  app.setAppUserModelId("local.d3.armory");
  app.on("second-instance", () => {
    if (win && !win.isDestroyed()) {
      if (win.isMinimized()) win.restore();
      win.show();
      win.focus();
    }
  });
  app.whenReady().then(createWindow);
  app.on("window-all-closed", () => app.quit());
}
