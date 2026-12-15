**简体中文** | [English](README.en.md)

# 命令与征服：将军 - 绝命时刻 社区版修改器

面向 **TheSuperHackers 开源社区版** `generalszh.exe`（[GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode)）的轻量级单文件绿色内存修改器，适用于基于社区版运行的《命令与征服：将军 - 绝命时刻》及各类 Mod（如五星之光等）。

> [!IMPORTANT]
> - **适配对象**：仅适配 **TheSuperHackers 开源社区版 `generalszh.exe`**。已实测适配 [`weekly-2026-12-11`](https://github.com/TheSuperHackers/GeneralsGameCode/releases/tag/weekly-2026-12-11)（及 `weekly-2026-12-04`）版本（13/13 组 AOB 特征码全部通过）；**其他周构建或历史/后续版本由于代码或编译改动，可能会出现不适配的情况**（建议先用 `--self-test` 自检验证）。**不支持**原版 `Generals.exe` / `game.dat`（若检测到原版进程启动，主界面顶部状态栏会自动变红提示）。
> - **使用范围**：**仅限单人战役 / 遭遇战**，联机对战修改内存会触发 CRC 不同步。

---

## 核心特性

- **单文件绿色运行**：原生 WinForms（.NET Framework 4.x x86）单可执行文件，无需额外运行库，**不写入任何配置文件或注册表**。
- **AOB 特征码自动定位**：自动扫描定位 13 组内存特征码，不依赖固定偏移地址。
- **安全清理还原**：关闭全局开关或退出修改器时，自动还原全部代码补丁与战争迷雾状态（兼容战役黑色遮罩及局内 3D/小地图视野恢复）。
- **主题与声音反馈**：支持 **暗色 / 亮色 / 跟随系统** 三种主题切换，以及可开关的操作提示音与单键防误触开关。
- **实时局内数据**：进入战局后顶部状态栏实时展示当前金钱、电力净值、军衔星级与将军点数。

---

## Release 版本说明（当前版本：`v2026-12-11`）

预编译可执行文件位于 `release/` 目录（对应 GitHub Releases [`v2026-12-11`](https://github.com/Dreamry2C/GeneralsZH-Community-Trainer/releases/tag/v2026-12-11)，基于社区版 `weekly-2026-12-11` 测试构建）：

| 文件名 | 语言版本 | 说明 |
| --- | --- | --- |
| `绝命时刻社区版修改器.exe` | 简体中文版 | 中文界面与状态提示 |
| `GeneralsZH-Community-Trainer.exe` | English Edition | 英文界面与状态提示 |

---

## 快捷键一览

> 游戏窗口位于前台时响应热键；也可直接在修改器界面点击对应按钮或开关。

### 主功能快捷键

| 快捷键 | 功能 | 说明 |
| --- | --- | --- |
| `F1` | 单位强化 | 选中单位/建筑开启无敌满血 + 无限弹药 + 下次击杀直达三星 |
| `F2` | 单位弱化 | 将选中目标血量降至 `1` 并取消无敌 |
| `F3` | 快速建设（开关） | 建造建筑秒完成且直接满血（受 `Shift+M` 生效对象控制） |
| `F4` | 弹药不减（开关） | 武器弹药不消耗（受 `Shift+M` 生效对象控制） |
| `F5` | 将军一键强化 | 一次性 `+2 亿金钱` + 锁定无限电力（`+9999`）+ 满经验升五星 + `+25` 将军点数 |
| `F6` | 去战争迷雾（开关） | 开局前后均可随时开关，仅影响本机视野，关闭后自动还原 |
| `Shift+F` / `Shift+S` | 快速建造 / 恢复正常 | 兵营/工厂出兵与科技升级秒完成 / 恢复正常建造速度（受 `Shift+M` 控制） |
| `Shift+M` | 切换生效对象 | 在 **仅自己** 与 **全局（含电脑玩家）** 之间切换，作用于 `F3`、`F4` 与快速建造 |

### 单项微调快捷键（可在右下角关闭以防聊天打字误触）

| 快捷键 | 功能 | 分类 |
| --- | --- | --- |
| `[` | 选中单位无敌满血 | 单位 |
| `\` | 选中单位无限弹药 | 单位 |
| `P` | 选中单位下次击杀升三星 | 单位 |
| `;` | 单次增加 `200,000,000` 金钱（不锁定，可自然消耗） | 资源 |
| `'` | 锁定 / 解锁无限电力（`+9999`） | 资源 |
| `,` | 填满将军经验（下次造兵或击杀晋级五星上将） | 军衔 |
| `.` | 增加 `25` 点将军升级点数 | 军衔 |

---

## 从源码编译

无需安装 Visual Studio 或额外 SDK，直接使用 Windows 自带 `.NET Framework 4.x` 的 `csc.exe` 即可编译：

```bat
:: 同时构建中、英文两个版本到 release\ 目录
build.bat

:: 仅构建中文版
build.bat zh

:: 仅构建英文版
build.bat en
```

### 离线特征码自检

不启动游戏也可验证目标 `generalszh.exe` 是否匹配全部 13 组 AOB 特征码：

```bat
release\绝命时刻社区版修改器.exe --self-test "E:\path\to\generalszh.exe"
```

运行后会在同目录生成 `self_test_result.txt`，输出 `Resolved: 13/13 (IsReady=True)` 即表示完全适配。

---

## 目录结构

```text
.
├── Program.cs         # 修改器完整源码（C# 5，通过 LANG_EN 宏区分中/英版本）
├── app.ico            # 程序图标
├── build.bat          # 双版本一键编译脚本（输出至 release\）
├── README.md          # 中文说明文档
├── README.en.md       # 英文说明文档
├── .gitignore         # Git 忽略规则（构建产物与 release\）
└── release\           # 编译生成的中/英文 Release 可执行文件（不纳入 Git 版本库）
```

---

## 署名说明

- 参考：**by Kayb.S**
- 开源社区版适配与界面重构：**by Mr.chen**

---

## 免责声明与许可

- 本项目为第三方开源辅助工具，仅限用于单人战役与离线遭遇战娱乐；请勿将其用于多人联机对战，由此产生的同步异常、封禁或账号风险由使用者自行承担。
- 内存读写受目标游戏版本与运行环境影响，使用前建议备份重要存档，并遵守所在地法律法规及 [TheSuperHackers/GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode) 等相关项目的许可要求。
- 本项目采用 [GNU General Public License v3.0 (GPL-3.0)](LICENSE) 开源（与 `TheSuperHackers/GeneralsGameCode` 一致）。任何二次修改并对外分发的版本须同样遵循 GPL-3.0 开源；软件按“原样（AS IS）”提供，不提供任何明示或暗示的担保，作者不对因使用本软件造成的任何直接或间接损失承担责任。
