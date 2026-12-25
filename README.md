# D3Tools · 暗黑 III 配装工坊与游戏诊断

[下载 Windows 一体安装包](https://github.com/LiuSmallBlack/D3Tools/releases/latest/download/D3Tools-Setup.exe) · 双击安装后，从桌面启动 D3Tools，点击侧栏的 **配装工坊**。升级前请先从托盘退出旧版。

D3Tools 2.8.0 是一款 Windows 桌面工具，用于排查《暗黑破坏神 III》进程退出、战网重复登录，以及《魔兽世界》卡顿后返回登录界面等问题。它把游戏进程、客户端日志和系统采样按时间整理成事件，方便对照故障前后的变化。

## 配装工坊

- 从 D3Tools 侧栏或托盘选择 **配装工坊**。也可从 Windows 开始菜单打开 **暗黑3配装工坊**，单独配装无需启动监控。
- 主程序内置配装页面，打开时自动写入 %LOCALAPPDATA%\D3Watch\armory，由默认浏览器显示。开发时也可以用新版 Edge 或 Chrome 打开 [index.html](armory/index.html)。装备库、流派模板、赛季主题和随从预设可离线使用。
- 联网后可查看国服单人天梯成绩和 D3Speed 玩家上传的装备快照。两类数据独立采集，复制快照后可编辑装备词条和随从。
- 配装保存在当前浏览器本地。安装版打开的本地页面、线上站点、独立 Electron 客户端各自保存数据。更换浏览器、移动目录或切换版本前，请先导出 JSON，再到目标版本导入。

## 游戏浮层

1. 安装新版后，在本地配装工坊或网页选中装备，点击 **游戏浮层 → 打开 Windows 透明浮层**，允许浏览器打开 D3Tools。在浮层第二个下拉框选择角色或三名随从。按 **Ctrl + Alt + F** 可轮换角色和随从。方案内的随从使用实际配装，其余显示冲层预设。浮层独立运行，无需启动监控。
2. 用窗口化或无边框窗口运行游戏。点击左右装备图标查看中央词条，点击「技能」查看技能与符文，「萃取」查看角色魔盒。按 **Ctrl + Alt + V** 循环切页。拖动浮层顶部移动，滑块调整不透明度。通过顶部下拉框或 **Ctrl + Alt + ↑ / ↓** 切换流派，保留当前部位。按 **Ctrl + Alt + ← / →** 切换部位，按 **Ctrl + Alt + L** 切换鼠标穿透。快捷键被占用时可在卡片上操作，解锁键不可用时禁用穿透。
3. Windows 浮层按当前方案、已保存方案和攻略模板顺序接收快照，超出系统链接长度时优先当前和最近保存的配装。浏览器小窗可直接从顶部下拉框切换全部方案。修改后再次打开即可更新。网页也可使用浏览器画中画实时同步编辑，支持情况取决于浏览器和安全上下文，普通弹窗可用 PowerToys 置顶。

## 按键助手

从侧栏、托盘、开始菜单或 Windows 浮层右上角进入。也可直接运行 D3Watch.exe /keys。助手独立运行，最小化后继续工作，关闭助手窗口停止，升级前请同时关闭助手、浮层和监控。

1. 在配装工坊打开 **Windows 透明浮层**，选好流派。在按键助手中点击 **新建 → 读取浮层配装**，核对技能 1–4、左右键及符文。助手读取上次浮层选中的角色，按职业、方案名及主题匹配，请为同职业同主题的方案使用不同名称。
2. 选择各行的禁用、按住或连点策略，设置首次延迟和连点间隔（毫秒）。键盘技能支持数字和字母。首次启动时所有策略均禁用。保存后点击 **启用快捷键**，回到暗黑 III 按 F2 启停，可改为 F1–F11。
3. 游戏失焦、按 Enter / Tab / Esc 或浮层切换配装都会停止当前动作。切换到已绑定的方案会加载技能和键位，按新方案启停键重新开始。未绑定的方案会停用快捷键。浮层按钮显示待命或运行状态。
4. 配置保存在 %LOCALAPPDATA%\D3Watch\keyhelper.ini。导入会追加配置，重名时自动编号。支持读取旧版 d3oldsand.ini 的配置名、当前配置序号、功能键启停、六个技能位、禁用/按住/连点、间隔及非负首次延迟。旧版保持 Buff、按键触发、组合键或负延迟对应行会禁用，其他旧版辅助选项跳过。导出为 D3Tools INI。

[按键配置与导入](keyhelper/Profiles.cs) · [执行逻辑](keyhelper/KeyEngine.cs) · [Windows 输入](keyhelper/GameInput.cs) · [配置窗口](keyhelper/HelperForm.cs) · [浮层联动](keyhelper/OverlayLink.cs)

## 编译与启动

1. 在 Windows 上[下载源码 ZIP](https://github.com/LiuSmallBlack/D3Tools/archive/refs/heads/main.zip) 并解压，或用 Git 克隆仓库。
2. 双击 [Build.cmd](Build.cmd)。脚本调用 .NET Framework 4.x 的 C# 编译器 `csc.exe`，在当前目录生成主程序和安装程序，并执行安装包资源检查。主程序通过 [Armory.rsp](desktop/Armory.rsp) 嵌入前端文件，新增静态文件时请同步更新此清单和 [Armory.cs](desktop/Armory.cs) 的文件列表。
3. 运行 `D3Tools-Setup.exe` 安装，或直接运行 `D3Watch.exe`。主程序启动时会请求管理员权限。
4. 打开 **监控设置**。如果只想排查掉线或游戏退出，勾选 **仅诊断**。关闭主窗口会收至系统托盘，彻底停止监控请选 **退出程序**。

## 自动恢复

| 设置 | 触发条件与操作 |
| --- | --- |
| 仅诊断 | 继续记录事件，暂停自动重连和游戏重启。适合只运行魔兽世界的电脑。 |
| 战网重连 | 识别到重复登录弹窗持续 30 秒后，尝试点击「重新连接」。暗黑 III 仍在运行时也会处理弹窗。 |
| 暗黑 III 自动重启 | 游戏进程连续缺失默认 3 分钟后，重启战网并传入 `--exec=launch D3CN`。等待时间可设为 1–60 分钟。 |

自动重启会先请求战网退出，必要时结束仍在运行的战网进程。检测到暗黑 III 或魔兽世界正在运行时会取消重启。战网重连处理期间会推迟重启。

**战网路径**  在 **监控设置 → 战网程序 → 浏览…** 选择安装目录里的 Battle.net.exe。选择后自动保存，重启战网时使用该路径。未配置时沿用 D:\b\Battle.net\Battle.net.exe。若要自动启动国服，请关闭「仅诊断」并开启「暗黑 III 退出后自动重启战网并启动国服」。游戏进程检测无需配置游戏目录。

## 排查一次掉线

1. 出现卡顿、掉线或返回登录界面时，点击 **标记掉线**，记下发生时间。
2. 在 **监控概览** 中按游戏退出、战网断线、重复登录或魔兽断线筛选。选中事件后按 Enter 查看详情。
3. 打开 **事件报告** 查看故障前后的采样，或用 **导出诊断** 保存文本记录。

例如，`ERROR_SESSION_DUPLICATE (60)` 表示战网报告了重复会话。要确认登录设备和地点，还需核对战网账号的登录记录。遇到游戏退出时，可对照进程退出码、Windows 应用程序错误和同一时刻的游戏日志。

### 本地记录

在资源管理器地址栏输入 `%LOCALAPPDATA%\D3Watch` 即可打开数据目录。

| 文件或目录 | 内容 |
| --- | --- |
| `D3Watch.log` | 战网状态、重连尝试和游戏启动记录 |
| `GameDiagnostics.log` | 游戏进程、系统资源采样和诊断线索 |
| `Incidents\` | 按时间保存的事件报告 |

## 源码导航

- [配装界面](armory/app.js) · [装备数据](armory/catalog.js) · [赛季主题](armory/themes.js) · [随从](armory/followers.js) · [天梯快照](armory/live.js)
- [独立 Windows 版](armory/windows) 使用 Electron 和 NSIS。在 armory 目录运行构建脚本，工作目录需准备解压的 runtime、nsis/mac/makensis 和脚本引用的 Node 依赖。构建 D3Watch 时只需 .NET Framework。
- [天梯同步](armory/server) 使用 Python 采集公开数据。按 systemd 单元配置部署到 /opt/d3-armory/server，准备可写的 server/cache 和 site/live 目录，供定时任务输出 cn.json。客户端读取地址配置在 live.js。

- [主程序与恢复逻辑](monitor/D3Watch.cs) · [弹窗识别](monitor/Prompt.cs) · [安装程序](setup/D3WatchSetup.cs)
- [监控界面](monitor/Dashboard.cs) · [界面样式](desktop/Theme.cs)
- [诊断采样](monitor/Diagnostics.cs) · [事件报告](monitor/Evidence.cs) · [事件时间线](monitor/Timeline.cs) · [D3Speed 主动断线过滤](monitor/SpeedEvents.cs)
