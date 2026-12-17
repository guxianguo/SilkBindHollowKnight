# SilkBindHollowKnight

《空洞骑士》(Hollow Knight) × 《空洞骑士：丝之歌》(Hollow Knight: Silksong) 的一个 Mod。

在空洞骑士**正常流程最终 Boss 战**（黑卵圣殿内的空洞骑士）中，当大黄蜂扑到 Boss 身上（原版 `Hornet Hold` 动画）时，Mod 会隐藏原版束缚贴图，替换为《丝之歌》中"获得新纹章・缚丝"的完整阶段演出与特效。

## 效果

演出按周期循环（直到过场结束），还原《丝之歌》纹章神龛（`chapel_wanderer` 的 `Crest Get Shrine`）缚丝过场的阶段：

| 阶段 | 时间 | 内容 |
| --- | --- | --- |
| 起手 | 0 ~ 0.3s | 正面跪姿持针（`Stab Land`）+ `Stab Effect` 白色射线 + 竖直白色光柱 + 光晕 + 起手音效 |
| 持续 | 0 ~ 1.2s | 英雄库 `Bind Silk`（34 帧丝线环绕）+ 柔光脉动 + 上升丝尘粒子 |
| 爆发 | 1.2 ~ 1.4s | 英雄库 `Bind Flash`（4 帧星爆）+ 全屏白闪 + 光柱爆发 + 爆发音效 |
| 间隔 | 1.4 ~ 2.2s | 跪姿呼吸 + 残余微光/粒子，进入下一轮 |

- 音效：来自《丝之歌》纹章神龛缚丝过场，按四次缚丝为一轮渐进（与过场动画的 4 下缚丝一一对应）：前三次为普通缚丝，起手播放 `Hornet_attack_large` 随机语音 + `boss_final_hit` 命中声（随机音高），爆发播放 `w_big` 随机音效，音量与音高逐次增强；第四次为最终缚丝，起手最强，爆发播放 `d1~d4` 重音。每次随机抽取与上一次不同，随后进入下一轮，可用 `SoundEnabled` 关闭。
- 位置与缩放：自动按游戏内原版 `Hornet Hold` 渲染器包围盒对齐，方向/大小随 Boss 朝向自适应。
- 所有动画帧、音效与逐帧 tk2d 对齐信息均已内嵌在 DLL 中，不依赖丝之歌游戏文件。
- 默认隐藏左上角的 Modding API Mod 列表文字（`HideApiModList`）。

## 配置文件（调试方式）

首次启动后会在 Mod 文件夹自动生成 `config.json`：

```
Hollow Knight\hollow_knight_Data\Managed\Mods\SilkBindHollowKnight\config.json
```

默认内容：

```json
{
  "Enabled": true,
  "HideApiModList": true,
  "SoundEnabled": true,
  "DebugPreview": false,
  "DebugPreviewScale": 0.42,
  "DebugFakeCutscene": false,
  "DebugWarpToBoss": false,
  "DebugHotkeys": false,
  "DebugLog": false
}
```

| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `Enabled` | `true` | 是否启用过场动画替换；`false` = 原版演出 |
| `HideApiModList` | `true` | 隐藏左上角 Modding API 的 Mod 列表文字 |
| `SoundEnabled` | `true` | 是否播放缚丝音效（语音 / 命中声 / 爆发声） |
| `DebugPreview` | `false` | 自动在当前角色位置循环预览缚丝演出（任意场景，无需打 Boss） |
| `DebugPreviewScale` | `0.42` | 预览缩放 |
| `DebugFakeCutscene` | `false` | 进入最终 Boss 房间并稳定后自动演示"大黄蜂扑到 Boss 身上缚丝"过场（无需战斗） |
| `DebugWarpToBoss` | `false` | 进入存档后自动跳转到最终 Boss 房间，可配合 `DebugFakeCutscene` 使用 |
| `DebugHotkeys` | `false` | 是否启用 `F6/F7/F9/F10` 调试热键（默认关闭，不监听任何按键） |
| `DebugLog` | `false` | 输出调试日志 `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\SilkBindHollowKnight.log` |

修改配置后重启游戏生效；删除 `config.json` 后重启会重新生成默认配置。

### 可选热键（`DebugHotkeys: true` 时）

| 按键 | 功能 |
| --- | --- |
| `F6` | 开关动画替换（对比原版 / 替换效果） |
| `F7` | 在当前角色位置预览 / 关闭完整缚丝演出（任意场景可用，无需打 Boss） |
| `F9` | 直接跳转到最终 Boss 房间 |
| `F10` | 在最终 Boss 房间内直接演示"大黄蜂跃到 Boss 身上缚丝"过场（无需战斗） |

## 安装

适用版本：**空洞骑士 1.5.12620**（Unity 6 更新后的版本）。

1. 安装 [Hollow Knight Modding API](https://github.com/hk-modding/api/releases)（需要 `1.5.12620-78` 或兼容版本）。
   将 API 压缩包内容解压到 `Hollow Knight\hollow_knight_Data\Managed\`。
2. 将编译好的 `SilkBindHollowKnight.dll` 放入
   `Hollow Knight\hollow_knight_Data\Managed\Mods\SilkBindHollowKnight\SilkBindHollowKnight.dll`。
3. 启动游戏即加载成功（Mod 默认隐藏左上角 Mod 列表文字，ModLog 中为 `SilkBindHollowKnight : 0.4.0`）。

卸载：删除 `Mods\SilkBindHollowKnight` 文件夹即可。

## 编译

环境：.NET SDK（支持 `netstandard2.1`），并已安装空洞骑士 + Modding API。

```powershell
# 方式一：环境变量指定游戏目录
$env:HK_GAME_DIR = "C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight"
dotnet build -c Release

# 方式二：命令行参数指定
dotnet build -c Release -p:HornetKnightDir="D:\SteamLibrary\steamapps\common\Hollow Knight"
```

构建产物位于 `bin\Release\SilkBindHollowKnight.dll`；若检测到游戏目录，构建后会自动复制到 `Managed\Mods\SilkBindHollowKnight\`。

## 项目结构

```
SilkBindHollowKnight/
├─ SilkBindHollowKnight.csproj
├─ SilkBindHollowKnight.cs   # Mod 逻辑：过场检测 / 配置读取 / 阶段动画叠加层
└─ Resources/                # 内嵌资源：动画帧 + 音效 + manifest.txt（帧偏移/循环信息）
   ├─ manifest.txt
   ├─ body_*.png             # Stab Land（神龛过场的正面跪姿持针）
   ├─ silk_*.png             # Bind Silk（环绕丝线，34 帧）
   ├─ flash_*.png            # Bind Flash（爆发星爆，4 帧）
   ├─ rays_*.png             # Stab Effect（起手白色射线，6 帧）
   └─ audio/
      ├─ grunt_*.wav         # Hornet_attack_large 随机语音（8 个）
      ├─ stab_hit.wav        # boss_final_hit 命中声
      ├─ burst_*.wav         # w_big 普通爆发声（9 个）
      └─ final_*.wav         # d1~d4 最终缚丝爆发重音（4 个）
```

## 实现说明 / 素材来源

- 游戏内过场对象：场景 `Room_Final_Boss_Core` 的 `Boss Control/Hollow Knight Boss/Hornet Hold`（激活即触发替换）。
- "获得新纹章・缚丝"的调用链来自丝之歌：
  - 场景 `chapel_wanderer` 中 `Crest Get Shrine` 的 PlayMakerFSM：
    - `Bind` 状态：激活 `Bind Slash`/`FinalHit`/`Bind Silk`/`Hit Flash`，`Tk2dPlayAnimationWithEvents(Bind Silk, "Bind Silk")`（34 帧 @28.33fps ≈ 1.2s）
    - `Bind Burst` 状态：激活 `Bind Flash`、`ScreenFlash`、`STAB FLASH`；三次缚丝后 `SHIFT` 到 `Final Bind Burst`
  - 身体动画：`Crest Get Hornet` 的 tk2d 库（`tk2danimations_assets_crestshrine.bundle` / `tk2dcollections_assets_crestshrine.bundle`）中的 `Stab Land`、`Stab Effect`
  - 丝线与爆发：英雄库中的 `Bind Silk`、`Bind Flash`
  - 音效：`Bind` 状态的 `PlayRandomAudioClipTable(Hornet_attack_large)` + `PlayAudioEvent(boss_final_hit)`，`Bind Burst` 的 `PlayRandomAudioClipTable(w_big)`，`Final Bind Burst`（`Binds` 归零后的最终缚丝）的 `PlayRandomAudioClipTable(d1~d4)`（来自 `sfxstatic_assets_boss` 等音频资源包）
  - 光晕、光柱、丝尘粒子与全屏白闪为程序化生成的近似特效
  - 左上角 Mod 列表文字来自 API 的 `Modding.ModVersionDraw`，Mod 会在运行时将其禁用
- 动画帧与音效由 UnityPy 解析丝之歌资源包导出；逐帧对齐偏移来自 tk2d `spriteDefinitions.positions`（64 px = 1 丝之歌单位）。

## 注意

- 本项目仅为粉丝向 Mod，与 Team Cherry 无关。
- 不包含《丝之歌》原始资源文件，仅包含为还原演出而导出的少量动画帧与音效（内嵌于 DLL 与 `Resources/`）。
- 如与旧 Mod 冲突，请将不兼容 Mod 移至 `Managed\Mods\Disabled\`。

## License

MIT
