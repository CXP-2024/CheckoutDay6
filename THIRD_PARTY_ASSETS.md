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
| 夜班护士（持枪查房的人） | `Medical_Female_01` |
| 原先的持枪检查员（已不用） | `Police_Male_02` |
| 002 房 · 林女士 | `Female_Adult_14` |
| 005 房 · 周先生 | `Male_Adult_03` |
| 008 房 · 前任员工 | `Construction_Male_02` |
| 疗程医生（备用） | `Medical_Male_03` |

动画共 50 个，取自该库的 `Assets/Animations/`，按原目录分为 `static`（原地）、`xy`、`xyz` 三类，文件名去掉了 `.max` 中缀。

其中 10 个是给玩家双手用的参考动作：`m_documents_take / in / idle / check / note / out`、`m_documentfile_idle`、`m_newspaper_hand_idle`、`m_newspaper_arm_idle`、`m_try_door_outwards`。它们是不带道具的全身表演（文件拿在腰腹高度），所以没有整段照搬到第一人称里；目前取用的是其中的手形——`m_documents_take` 1.6 秒处伸手去拿的手、`m_documents_check` 5.0 秒处托着文件的手——由 `HandPoseBaker.FromClip` 直接读出这两帧的手指肌肉数值。

## 家具与道具：Poly Haven

- 来源：<https://polyhaven.com>（通过其公开 API 获取 FBX 与 1K 贴图）
- 授权：CC0 1.0（公有领域，无需署名）
- 位置：`Assets/ThirdParty/PolyHaven/<资产 ID>/`

共 33 件：`ArmChair_01`、`Chandelier_01`、`ClassicConsole_01`、`ClassicNightstand_01`、`CoffeeCart_01`、`GothicBed_01`、`Sofa_01`、`WetFloorSign_01`、`WoodenChair_01`、`WoodenTable_01`、`desk_lamp_arm_01`、`drawer_cabinet`、`fancy_picture_frame_01`、`fire_alarm`、`hanging_picture_frame_01`、`korean_fire_extinguisher_01`、`medical_box`、`metal_toolbox`、`modern_ceiling_lamp_01`、`modern_wooden_cabinet`、`ornate_mirror_01`、`power_box_01`、`screwdriver`、`service_pistol`、`small_plastic_torch`、`steel_frame_shelves_01`、`utility_box_01`、`vintage_cabinet_01`、`vintage_flashlight`、`vintage_suitcase`、`wall_clock`、`wooden_crate_01`、`wooden_crate_02`。

每件的页面地址为 `https://polyhaven.com/a/<资产 ID>`。

`small_plastic_torch`（作者 Abiyyu Panggalih）是玩家右手握的手电：构建时缩到 18 cm 长，并去掉了会穿过手指的腕绳（只删网格里那两块独立的绳子，机身未改）。原先的 `vintage_flashlight` 是带顶部提把的方盒提灯，握在手里不自然，现在只作为找不到新模型时的后备。

## 伸手动作：Mesh2Motion

- 来源：<https://github.com/Mesh2Motion/mesh2motion-app>（`main` 分支，`static/assets/human/animations/`）
- 授权：CC0 1.0（模型、骨架、动画），原文见 `Assets/ThirdParty/Mesh2Motion/LICENSE-CC0.md`
- 位置：`Assets/ThirdParty/Mesh2Motion/`；下载到的 GLB 在 `Source~/`（Unity 不导入），由 `Tools/ThirdPartyAssets/glb_to_fbx.py` 用 Blender 转成 FBX，再由 `Assets/Editor/ClipLab.cs` 设为 Humanoid 动画
- 共 22 个片段（约 1.4 MB）：`chest-open`、`consume`、`crouch-idle`、`hit-chest`、`hit-head`、`hit-knockback`、`idle-lantern`、`idle-torch`、`interact`、`kneel`、`knock`、`laytoidle`、`open-door`、`pick-up`、`pickup-table`、`push`、`rest-pose`、`sitting-writing`、`sleeping`、`texting-walk`、`walk-cautious`、`weapon-draw`，外加 `skeleton.glb`

另有 11 个手枪片段（约 0.6 MB，2026-12-13 下载）：`pistol-idle`、`pistol-idle-aim`、`pistol-aim-up`、`pistol-aim-neutral`、`pistol-aim-down`、`pistol-shoot`、`pistol-fire`、`pistol-walk`、`pistol-reload`、`pistol-reload-2`、`pistol-prone`。夜班护士用到其中两个，整段播放：`pistol-idle-aim` 是她举枪的站姿（左臂那部分同时用作巡逻时举手电的姿势），`pistol-fire` 的第一下后坐是她开枪的动作。

片段文件里没有网格，Unity 读到的"默认姿势"其实是动画第一帧，用它生成的人形骨架会把前倾的持枪站姿当成直立。所以转换脚本另外导出一个 `t_pose.fbx`（同一副骨架的真正 T 字姿势，无动画），手枪片段和 `idle_torch` 的人形骨架都取自它（`ClipLab.ConfigureWholeBody`）；早先那 22 个片段只取手的轨迹，仍用各自的骨架。

其余片段是第三人称全身动画，没有整段播放。目前用到三个片段里"手从身侧伸到目标"的那一段（`ClipLab.BakeReach`）：手沿直线走了多远、偏离直线多少、手腕转了多少、手指途中张开多少，逐帧取出后套到游戏里的伸手动作上，起点和终点仍由游戏决定。

| 游戏动作 | 片段 | 取用时间段 |
| --- | --- | --- |
| 伸手握门把手 | `open-door`（右手，镜像给左手） | 0.00–1.25 秒 |
| 伸手掀木箱盖 | `chest-open`（左手） | 0.42–0.83 秒 |
| 伸手拿钥匙、伸手拿纸条 | `pickup-table`（左手） | 0.00–0.42 秒 |

## 枪口火焰、烟与碎屑贴图：Kenney Particle Pack

- 来源：<https://opengameart.org/content/particle-pack-80-sprites>（`kenney_particlePack.zip`，9.8 MB，作者 Kenney Vleugels，kenney.nl），下载日期 2026-12-13
- 授权：CC0 1.0，原文见 `Assets/Art/FX/Kenney/License.txt`
- 位置：`Assets/Art/FX/Kenney/`，只取了用得上的 17 张（每张 512×512，随仓库提交）：`muzzle_01`–`05`（枪口火焰侧面）、`scorch_01`/`02`（枪口火焰正面）、`smoke_01`/`04`/`05`/`07`（硝烟与墙灰）、`dirt_01`–`03`（墙皮碎屑）、`circle_05`（火药火星）、`trace_01`、`flare_01`
- 处理：贴图本身是黑底白图、没有透明通道，导入时把亮度当作透明度（`SliceFx.KenneyTexture`），图片文件未改动

## 手势数据：VoxHands

- 来源：<https://github.com/hiroki-o/VoxHands>（Hiroki Omae）
- 授权：MIT License
- 用到的内容：三组手势预设的 Humanoid 肌肉数值（"Relaxed"、"Pick up a thin object"、"Grab a dial control"），写在 `Assets/Editor/HandPoseBaker.cs` 的 `Defs` 里，没有拷贝它的代码
- 用法：构建场景时用 Unity 的 `HumanPoseHandler` 把这些肌肉数值套到玩家手臂所用的 Rocketbox 人物上，读出每根指骨的旋转存进场景；其余手势按同一套肌肉数值自行调出，握手电的手势则是让手指逐节合拢到碰到筒身为止

## 墙面、地板与木饰面贴图：Poly Haven

- 来源与授权同上（CC0 1.0），1K JPG，每套包含 `diff`（颜色）、`nor_gl`（法线）、`arm`（AO/粗糙度/金属度）三张
- 位置：`Assets/ThirdParty/PolyHavenTextures/<资产 ID>/`
- 下载日期：2026-12-07

共 12 套：`dirty_carpet`、`herringbone_parquet`、`wood_floor_worn`、`concrete_floor_worn_001`、`beige_wall_001`、`decrepit_wallpaper`、`plastered_wall_04`、`wooden_panels`、`dark_paneled_wood`、`walnut_veneer`、`ceiling_interior`、`white_plaster_02`。

材质由 `Assets/Editor/NightSliceBuilder.cs` 生成到 `Assets/Art/NightSlice/Materials/`，目前只用了颜色和法线两张图。

## 界面字体

界面与纸条用的字体全部随游戏打包（不依赖系统字体），位于 `Assets/ThirdParty/Fonts/`，授权文本与字体放在同一目录。

| 字体 | 文件 | 用途 | 授权 | 来源 |
| --- | --- | --- | --- | --- |
| 钟齐志莽行书 Zhi Mang Xing | `ZhiMangXing-Regular.ttf` | 大标题、菜单选项、字幕里的说话人（毛笔行书） | SIL OFL 1.1 | `github.com/google/fonts`（`ofl/zhimangxing`） |
| 龙藏体 Long Cang | `LongCang-Regular.ttf` | 手写：纸条正文、随身便笺、当前目标、交接单 | SIL OFL 1.1 | `github.com/google/fonts`（`ofl/longcang`） |
| 思源宋体 Source Han Serif CN | `SourceHanSerifCN-Regular.otf`、`-ExtraLight.otf` | 楼方印刷品与界面小字（正文、极细标注）、门牌 | SIL OFL 1.1 | `github.com/adobe-fonts/source-han-serif`（release 分支 `SubsetOTF/CN`） |
| Special Elite | `SpecialElite-Regular.ttf` | 时间码、按键标注（打字机体） | Apache 2.0 | `github.com/google/fonts`（`apache/specialelite`） |

界面上的绘制素材（主标题字、撕边旧纸、「已退房」印章、红色枯笔划痕、钥匙牌、绷带）在 `Assets/Art/UI/CodexPack/`，由项目成员提供并直接提交在工程里，不是从外部站点下载的。其中「已退房」印章原先盖在死亡页上，2026-12-13 起界面不再使用，文件保留。

死亡页的标题"你没能撑过这一夜"是一张图（`Assets/Art/UI/death_head_red.png`），由 `Tools/UiArt/make_ui_art.py` 用龙藏体的字形画成血字：笔画加粗、边缘干涸发暗、局部蘸血不足、几处向下淌。`Assets/Art/UI/` 下其余几张（胶片噪点、黑雾、从标题字里裁出的小红印）由 `Tools/UiArt/make_ui_art.py` 生成。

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
- 界面音效（`Assets/Art/Audio/UI/` 下 5 个文件）不是另找的素材，而是用 `Tools/UiAudio/make_ui_audio.py` 从 `doors_and_props/` 的 CC0 录音里裁出来的：`menu_tick`、`menu_confirm` 取自开关声，`menu_latch` 取自门锁声，`paper_out`、`paper_flick` 取自翻纸声。只做了裁切和首尾淡入淡出，没有合成。
- `gun/pistol_shot_1..3.wav` 是从一段连开四枪的 CZ-52 录音（`cz.wav`）里切出的后三枪，各加了淡入淡出。
- 其余文件原样复制，只改了个别文件名前缀。
