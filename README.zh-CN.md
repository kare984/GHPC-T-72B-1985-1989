# T-72B 1985 / 1989 · Gunner, HEAT, PC!

[English](README.md) · [下载 v0.2.8 完整包](https://github.com/kare984/GHPC-T-72B-1985-1989/releases/download/v0.2.8/T-72B-1985-1989-0.2.8-full.zip) · [更新记录](CHANGELOG.md) · [反馈问题](https://github.com/kare984/GHPC-T-72B-1985-1989/issues)

**v0.2.8**

- 两款 T-72B 的扰动式 1A40 炮镜补回红色测距圈。测距前先用圈心对准目标。射击分划随距离移动，红圈始终指示本车的激光方向。
- 测距后红圈短暂变暗，仍保留轮廓，待测距灯恢复后重新点亮。稳相式显示和火控选项保持原样。
- 扰动式下用主炮成功测距后，继续手动跟踪，主炮自动拉水平提前量。白光和微光镜里的分划都不左右移动。

一个模组里有两辆能分别选择的 T-72B。1985 型的炮塔正面铺着成排的接触一，1989 型换成了楔形接触五。两车可以并肩出现在同一关卡，各自记录弹药、烟雾弹和内部损伤。

[![春夏靶场合影，左侧为 T-72B 1989，右侧为 T-72B 1985](docs/images/pair-summer.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-summer-4k.png)

*左为 1989，右为 1985。点击上方合影可查看 3840 × 2160 的 PNG 原图。*

## 安装与升级

两型 T-72B 的复合装甲在 X 光下有更清楚的外沿，内层保留半透明。接触一和接触五的颜色以及装甲判定保持原样。

配弹和任务替换率改用配置文件，移除主菜单右上角的设置面板。战斗中的选弹与补弹照常使用。

在 Windows x64、GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1` 上测试。

1. 先为游戏安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases)，确认游戏能正常启动后退出。
2. 下载 [T-72B-1985-1989-0.2.8-full.zip](https://github.com/kare984/GHPC-T-72B-1985-1989/releases/download/v0.2.8/T-72B-1985-1989-0.2.8-full.zip)，将里面的 `Mods` 合并到 `GHPC.exe` 所在的 `Bin`。首次安装与升级使用同一份完整包，更新时覆盖同名文件。把备份移到 `Mods` 外面。
3. 打开展示场或任务自定义，分别选择 **T-72B 1985** 和 **T-72B 1989**。两个年份共用原有目录名 `T72B1985`，保留原名即可。

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B1985.dll
    └── T72B1985/
        ├── mesh_manifest.json
        ├── 1989/
        └── …
```

卸载时先退出游戏，只移走上面列出的 DLL 和同名文件夹。[T-72B3A](https://github.com/kare984/GHPC-T72B3A) 和 [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) 均可按需另装，单独使用本模组即可生成两个年份。

## 火控选择与分划照明

![两款 1A40 炮镜测距前后的红圈位置](docs/images/ranging-ring.png)

- 1985 和 1989 两车共用一个火控开关。默认 `false` 保留稳相式火控，设为 `true` 使用与游戏 T-72 相同的扰动式火控。调距离时，扰动式的分划上下移动，稳相式的分划保持居中。
- 扰动式的白光、微光炮镜都显示测距圈。每辆车的红圈位置可能不同。再次测距仍用圈心对准目标，射击分划尖角会随距离移动。
- 两种模式均使用模组的 1A40 分划，微光通道沿用本车的分划和独立照明。选项只在配置文件里生成。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

先启动一次更新后的游戏，退出后在 `Bin/UserData/MelonPreferences.cfg` 中找到下面这段。只改已有的这一行，保存后重启游戏。

```toml
["T-72B 1985-1989"]
"Use Stock T72 Fire Control" = true
```

## 选车与配弹

首次启动游戏后退出，在 `Bin/UserData/MelonPreferences.cfg` 的 `["T-72B 1985-1989"]` 段编辑配弹和任务替换率。`"Ammo Mode"` 可填 `"preset"` 或 `"custom"`。改动对新生成的车辆生效。

- **任务替换**按原车型和年份分别设定概率。适用车型为 KPz T-72、T-72 LEM、T-72 LEM mod、T-72 ÜV1 和 T-72 ÜV2。T-72M 与 T-72M1 始终排除。
- 两款车初始替换率均为 100%。一个排内有三辆符合条件的车时，1985 和 1989 各至少一辆，第三辆随机。只有一辆时两款各有一半机会。要保留全部原车，将两款的替换率都设为 0。
- **主炮弹药**由两款车共用一份配置。预设 45 发，轮盘待发和膛内合计最多 22 发，另有 23 发备用。自定义允许 0 至 45 发。按 `Q` 选弹，轮盘用空后从该菜单补充。

| 种类 | 预设 | 其他选项 |
| --- | --- | --- |
| 尾翼稳定脱壳穿甲弹 | 3BM42 × 22 | 3BM32、3BM26、3BM22 |
| 破甲弹 | 3BK18M × 8 | 3BK21B、3BK25、3BK29 |
| 榴弹 | 3OF26 × 11 | — |
| 炮射导弹 | 9M119 × 4 | 9M120、9M119M |

### 1985 · 接触一

[![1985 型炮塔、接触一和 NSVT 近景，拆下伪装网](docs/images/pair-1985.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-1985-4k.png)

### 1989 · 接触五

[![1989 型炮塔、接触五和 NSVT 近景，拆下伪装网](docs/images/pair-1989.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-1989-4k.png)

## 内构视图

| T-72B 1985 | T-72B 1989 |
| :---: | :---: |
| [![T-72B 1985](docs/images/xray-1985.jpg)](docs/images/xray-1985.jpg) | [![T-72B 1989](docs/images/xray-1989.jpg)](docs/images/xray-1989.jpg) |

## 操作

| 默认操作 | 游戏内效果 |
| --- | --- |
| `F`、`Shift` | 在主炮、并列 PKT、车顶 NSVT 之间切换，再使用当前武器的瞄具。 |
| 扰动式下测距跟踪 | 稳定器开启时，选主炮和支持提前量的非制导弹药。用红圈测距后，用射击分划持续跟住目标。分划只随距离上下调整，主炮自动向跟踪方向偏转。停止跟踪后提前量逐渐回零。清除提前量、手调距离或换武器后，需重新测距。 |
| 稳相式下测距跟踪 | 保持稳定器开启，用主炮或并列 PKT 持续跟随目标。游戏会按转向更新水平提前量。用清除提前量（Dump Lead）、手调距离或切换武器后，重新测距即可。制导弹和车顶 NSVT 不使用此功能。 |
| 主炮下按 `C` | 切换带窗框的炮手观察窗。两车都用 1A40，有微光夜视，无热成像。 |
| 车长或第三人称下选 NSVT | 按住“平滑瞄准”（Smooth Aim，默认鼠标右键）拖动枪架，松开后自由观察。枪架无稳定器，可以手动转到侧后方让出视野。`Shift` 打开 K-10T，供弹 50 + 500。 |
| Toggle Illumination、Convoy Lights | 前者在微光夜视下控制随主炮俯仰的红外补光，后者控制车队灯。 |
| 烟雾弹键 | 每车 8 枚 3D6，分两次发射，每次 4 枚，发射后可看到空筒。 |

## 季节外观

[![靶场雪地实拍，左侧 1989，右侧 1985，均使用雪地伪装网和冬季涂装](docs/images/pair-winter.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-winter-4k.png)

进入雪地后，斑驳白灰涂装会保留部分车身底色。春夏和冬季网片分别适配两车的炮塔和车体，为舱盖、抛壳口和左后排气口留空。查看内构时自动隐藏网片。

启动游戏后，在 `Bin/UserData/MelonPreferences.cfg` 找到 `["T-72B 1985-1989"]`。退出游戏后可单独修改 `Summer Camouflage Net`、`Winter Camouflage Net` 和 `Winter Paint`，三项默认均为 `true`。升级时优先保留已保存的配置，旧分区的配弹会补入缺失项。关闭冬季涂装仍保留雪地材质修正。

## 从源码编译

安装 .NET 8 SDK，在仓库根目录用 PowerShell 执行以下命令，把示例路径换成自己的游戏目录。

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

编译脚本引用本机的 GHPC 和 MelonLoader 程序集，也可以通过 `GHPC_BIN` 指定路径。先安装相同版本的完整包以取得外部运行资源，再把编译生成的 `Staging/T72B1985.dll` 复制到 `Bin/Mods`。GitHub 的源码压缩包仅供编译。

## 反馈与致谢

由 KARE 制作的非官方玩家模组。车辆外观参考 Gaijin《战争雷霆》中的车辆，模型为适配 GHPC 重新制作。游戏与相关素材的权利归各自权利人所有。

[反馈问题](https://github.com/kare984/GHPC-T-72B-1985-1989/issues) 时请附游戏版本、模组版本、关卡、车型年份和复现步骤。遇到画面问题时也请说明天气、视角和抗锯齿设置。分享日志前请移除用户名和私人路径。
