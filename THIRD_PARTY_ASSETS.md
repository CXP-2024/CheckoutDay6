# 第三方素材来源记录

本项目的人物、动画和道具模型均为第三方素材，存放在 `Assets/ThirdParty/`。文件本体不进 git（约 800 MB），只提交 `.meta`；克隆后先运行下面的脚本恢复，再用 Unity 打开工程：

```powershell
python Tools/ThirdPartyAssets/fetch_third_party.py
```

每个文件的下载地址和大小记录在 [Tools/ThirdPartyAssets/manifest.json](Tools/ThirdPartyAssets/manifest.json)。下载日期：2026-12-07。

## 人物与动画：Microsoft Rocketbox Avatar Library

- 来源：<https://github.com/microsoft/Microsoft-Rocketbox>（`master` 分支）
- 授权：MIT License，Copyright (c) 2020 Microsoft，全文见 `Assets/ThirdParty/Rocketbox/LICENSE.md`
- 位置：`Assets/ThirdParty/Rocketbox/`
- 导入规则：`Assets/Editor/RocketboxImportSettings.cs`（改编自该库自带的 `FixRocketboxMaxImport.cs`，适配 URP 与 Humanoid 骨骼）

| 游戏角色 | 模型 |
| --- | --- |
| 管家 | `Business_Male_02` |
| 持枪检查员 | `Police_Male_02` |
| 002 房 · 林女士 | `Female_Adult_14` |
| 005 房 · 周先生 | `Male_Adult_03` |
| 008 房 · 前任员工 | `Construction_Male_02` |
| 疗程医生（备用） | `Medical_Male_03` |

动画共 40 个，取自该库的 `Assets/Animations/`，按原目录分为 `static`（原地）、`xy`、`xyz` 三类，文件名去掉了 `.max` 中缀。

## 家具与道具：Poly Haven

- 来源：<https://polyhaven.com>（通过其公开 API 获取 FBX 与 1K 贴图）
- 授权：CC0 1.0（公有领域，无需署名）
- 位置：`Assets/ThirdParty/PolyHaven/<资产 ID>/`

共 32 件：`ArmChair_01`、`Chandelier_01`、`ClassicConsole_01`、`ClassicNightstand_01`、`CoffeeCart_01`、`GothicBed_01`、`Sofa_01`、`WetFloorSign_01`、`WoodenChair_01`、`WoodenTable_01`、`desk_lamp_arm_01`、`drawer_cabinet`、`fancy_picture_frame_01`、`fire_alarm`、`hanging_picture_frame_01`、`korean_fire_extinguisher_01`、`medical_box`、`metal_toolbox`、`modern_ceiling_lamp_01`、`modern_wooden_cabinet`、`ornate_mirror_01`、`power_box_01`、`screwdriver`、`service_pistol`、`steel_frame_shelves_01`、`utility_box_01`、`vintage_cabinet_01`、`vintage_flashlight`、`vintage_suitcase`、`wall_clock`、`wooden_crate_01`、`wooden_crate_02`。

每件的页面地址为 `https://polyhaven.com/a/<资产 ID>`。

## 墙面、地板与木饰面贴图：Poly Haven

- 来源与授权同上（CC0 1.0），1K JPG，每套包含 `diff`（颜色）、`nor_gl`（法线）、`arm`（AO/粗糙度/金属度）三张
- 位置：`Assets/ThirdParty/PolyHavenTextures/<资产 ID>/`
- 下载日期：2026-12-07

共 12 套：`dirty_carpet`、`herringbone_parquet`、`wood_floor_worn`、`concrete_floor_worn_001`、`beige_wall_001`、`decrepit_wallpaper`、`plastered_wall_04`、`wooden_panels`、`dark_paneled_wood`、`walnut_veneer`、`ceiling_interior`、`white_plaster_02`。

材质由 `Assets/Editor/NightSliceBuilder.cs` 生成到 `Assets/Art/NightSlice/Materials/`，目前只用了颜色和法线两张图。

## 音效

位置：`Assets/ThirdParty/Audio/`。只保留了游戏实际用到的 57 个文件（约 28 MB），**直接提交在 git 里**，不需要恢复脚本。下载日期：2026-12-07，全部来自 <https://opengameart.org>。

### 需要署名（CC-BY 3.0）

`LittleRobotSoundFactory_HorrorLibrary/`（18 个文件）取自 **Horror Sound Effects Library**，作者 **Little Robot Sound Factory**（www.littlerobotsoundfactory.com），授权 CC-BY 3.0，页面 <https://opengameart.org/content/horror-sound-effects-library>。用到的是惊恐呼吸、怪物与丧尸低吼、刺击与骨裂声、滴血循环、"Monster's Belly" 环境音。

**课程报告、演示视频的致谢里要写上这一条。**

### 无需署名（CC0）

`OpenGameArt_CC0/` 下按用途分目录：

| 目录 | 内容 | 来源页面 |
| --- | --- | --- |
| `ambience/` | 5 分钟循环环境音 | `/content/horror-atmosphere`（文件原名 Juhani Junkala - Post Apocalyptic Wastelands） |
| `doors_and_props/` | 开关门、门轴吱呀、锁、抽屉、开关、翻纸、钥匙、地板吱呀 | `/content/various-sound-effects`（laleksic） |
| `steps_and_hits/` | 脚步、木头撞击、拾取 | `/content/100-cc0-sfx-2`（rubberduck）、`/content/different-steps-on-wood-stone-leaves-gravel-and-mud` |
| `gun/` | 手枪枪声、上膛 | `/content/gunshot-sounds`（Tabasco）、`/content/gun-reload-sounds` |
| `body/` | 心跳 | `/content/heartbeat-sounds` |
| `creature/` | 短促低吼 | `/content/monster-sound-pack-volume-1` |

### 做过的处理

- `doors_and_props/` 的 15 个文件原始录音很轻，统一做了峰值归一化（最多放大 6 倍）。
- `gun/pistol_shot_1..3.wav` 是从一段连开四枪的 CZ-52 录音（`cz.wav`）里切出的后三枪，各加了淡入淡出。
- 其余文件原样复制，只改了个别文件名前缀。
