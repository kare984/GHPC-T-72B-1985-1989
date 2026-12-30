# T-72B 1985 / 1989

[English](README.md) · [简体中文](README.zh-CN.md) · [v0.2.8](https://github.com/kare984/GHPC-T-72B-1985-1989/releases/tag/v0.2.8)

## v0.2.8

- 两款 T-72B 的扰动式 1A40 炮镜补回红色测距圈。测距前先用圈心对准目标。射击分划随距离移动，红圈始终指示本车的激光方向。
- 测距后红圈短暂变暗，仍保留轮廓，待测距灯恢复后重新点亮。稳相式显示和火控选项保持原样。
- 扰动式下用主炮成功测距后，继续手动跟踪，主炮自动拉水平提前量。白光和微光镜里的分划都不左右移动。

- Both T-72B models now show the small red laser ring in the 1A40 sight when using displaced fire control. Centre the ring on the target before ranging. It follows each vehicle’s own rangefinder while the black aiming marks move with range.
- A dim outline stays visible while the laser lamp resets. The stabilized mode and the existing fire control setting are unchanged.
- In displaced mode, lase with the main gun and keep tracking manually. The gun takes horizontal lead while the graticule stays horizontally fixed in both day and night sights.

## v0.2.7

- 多辆车同时出场时，各车错开检查模型的时间。观察、射击和查看内构时，游戏只复查本次重新启用的那组碰撞体。
- 弹药模型被游戏回收再用时会解除原车的隐藏状态。装甲、配弹、伤害和原有配置保持不变。

- Vehicles now stagger periodic model checks. When a sight, shot or inspection activates a group of colliders, only that group needs a fresh check.
- Reused ammunition models shed the previous vehicle’s visibility settings. Armor, loadouts, damage and preferences are unchanged.

## v0.2.6

- 车辆行驶和转塔时，在游戏处理弹丸前同步受击模型，修复命中位置滞后一帧的问题。装甲参数、伤害规则和配弹保持不变。

- Hitboxes now follow hull and turret movement before the game checks each batch of impacts. This fixes a one-frame delay. Armor values, damage rules and ammunition settings are unchanged.

## v0.2.5

- T-72B 1985 和 1989 的炮塔与火炮随游戏判定的殉爆分离移动，战后回放会切回对应时刻的炮塔位置。
- 加强两种车体和炮塔的漆面磨损。原有火控、分划和配弹设置保留。

- The T-72B 1985 and 1989 turrets and guns now follow a detached turret during a cook-off and return to the correct pose in the after-action review.
- Both tanks gain wear on painted surfaces. Existing fire control, reticle and ammunition settings are preserved.

## v0.2.4

- 1985 和 1989 两车共用一个火控开关。默认 `false` 保留稳相式火控，设为 `true` 使用与游戏 T-72 相同的扰动式火控。调距离时，扰动式的分划上下移动，稳相式的分划保持居中。
- 两种模式均使用模组的 1A40 分划，微光通道沿用本车的分划和独立照明。选项只在配置文件里生成。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

先启动一次更新后的游戏，退出后在 `Bin/UserData/MelonPreferences.cfg` 中找到下面这段。只改已有的这一行，保存后重启游戏。

```toml
["T-72B 1985-1989"]
"Use Stock T72 Fire Control" = true
```

- Both model years share one fire control setting. Leave it at `false` for the existing stabilized mode or select `true` for the GHPC T-72’s displaced-reticle behaviour. Changing range moves the graticule vertically in displaced mode and leaves it centred in stabilized mode.
- Both modes use the mod’s own 1A40 artwork, including the independently lit image intensifier. The switch is in the configuration file.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

Start the updated game once, then exit. In `Bin/UserData/MelonPreferences.cfg`, edit the existing line in this section and restart the game.

```toml
["T-72B 1985-1989"]
"Use Stock T72 Fire Control" = true
```

## v0.2.3

Both T-72Bs show the edges of their composite armour in X-ray view while the inner layers remain translucent. The colours of Kontakt-1 and Kontakt-5 and the protection values are unchanged.

The two vehicles now use the configuration file for loadouts and replacement chances. The main menu panel has been removed. In-mission ammunition selection and replenishment are still available.

### 中文

两型 T-72B 的复合装甲在 X 光下有更清楚的外沿，内层保留半透明。接触一和接触五的颜色以及装甲判定保持原样。

配弹和任务替换率改用配置文件，移除主菜单右上角的设置面板。战斗中的选弹与补弹照常使用。

## v0.2.2

- 首发包修订。两款 T-72B 的 1A40 在有效测距后会随水平跟踪持续更新提前量，主炮和并列 PKT 均可使用。手动改距、清除提前量或切换武器后需重新测距。
- 两个年份可独立生成，也能在同一排内出现。两款车各有独立的外壳装甲和爆反，使用相同的内构布局、1A40 和可选配弹。
- 新增两季伪装网和斑驳雪地涂装。修正雪地整车泛白、局部网纹拉伸和暂停时的残余运动，按两种车体的尺寸分别为排气口留空。
- 接入 8 枚 3D6 和筒内可见弹药。NSVT 可在车长和第三人称下手动调整方向，支持 K-10T 开镜。
- 主菜单可设置两列替换概率和十二种弹药。配置并入 MelonPreferences。使用完整包安装或升级。

### English

- Revised the original download. Both T-72Bs now update horizontal lead as you keep tracking after a successful laser range reading. This works with the main gun and coaxial PKT. Lase again after a manual range change, Dump Lead or a weapon switch.
- Select either year independently or spawn both in a platoon. The two vehicles have distinct exterior armor and ERA, with a common internal layout, 1A40 and loadout options.
- Added summer and winter camouflage nets and patchy winter paint. Fixed washed-out snow materials, local stretching in the weave and stale fabric motion on pause. Exhaust cutouts follow each hull.
- Added eight visible 3D6 grenades. Use the roof NSVT in commander and third-person views or through the K-10T.
- Set per-year replacement chances and choose from twelve rounds in the main menu. Settings live in MelonPreferences. One full download covers both installs and upgrades.
