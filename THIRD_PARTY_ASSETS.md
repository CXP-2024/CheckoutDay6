# 第三方素材来源记录

本项目的人物、动画和道具模型均为第三方素材，存放在 `Assets/ThirdParty/`。文件本体不进 git（约 1.8 GB），只提交 `.meta`；克隆后先运行下面的脚本恢复，再用 Unity 打开工程：

```powershell
python Tools/ThirdPartyAssets/fetch_third_party.py
```

每个文件的下载地址和大小记录在 [Tools/ThirdPartyAssets/manifest.json](Tools/ThirdPartyAssets/manifest.json)。下载日期：2026-12-07。2026-12-14 为另外两层楼、白天和感染者补了一批（各节里标了"2026-12-14 补充"），这一批还没有接进游戏。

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
| 餐厅里的三位住客（2026-12-14 补充）；`Male_Adult_13` 在第五夜是感染者 | `Female_Adult_09`、`Male_Adult_13`、`Male_Adult_14` |

感染者的脸（`Assets/Art/Characters/lin_infected_head.png`、`guest_b_infected_head.png`）是用 `Tools/CharacterArt/make_infected_heads.py` 在该库的面部贴图上改出来的：血色褪去、眼周和血管发暗，模型未改。仍按 MIT 授权使用。

动画共 88 个，取自该库的 `Assets/Animations/`，按原目录分为 `static`（原地）、`xy`、`xyz` 三类，文件名去掉了 `.max` 中缀。

2026-12-14 补充的 38 个，给白天的住客和管家用：餐桌前坐着的几种姿态、喝茶、推餐车、敲门听门试门把手（女性版本，夜班护士也要用）、发抖和摸脸、紧张或难过地听、发火、拒绝、交代工作、等人、醉酒般的摇晃、蹲着、伏案。文件名：`m_sit_table_idle_neutral_01`、`f_sit_table_idle_neutral_01`、`m_sit_table_idle_look_around`、`f_sit_table_idle_touch_face`、`m_sit_table_idle_nervous_01`、`m_sit_chair_idle_nervous_01`、`m_sit_chair_idle_neutral_01`、`m_drink_drinking`、`f_drink_drinking`、`f_drink_idle`、`f_trolley_idle`、`m_trolley_idle`、`f_knock_door`、`f_listen_door`、`f_try_door_inwards`、`f_try_door_outwards`、`f_idle_shake_arms_01`、`f_idle_touch_face_01`、`f_idle_look_around_01`、`f_gestic_listen_nervous_01`、`f_gestic_talk_femalestressed_01`、`f_gestic_listen_sad_01`、`m_gestic_talk_angry_02`、`m_gestic_listen_deny_01`、`m_gestic_listen_angry_01`、`m_gestic_presentation_right_01`、`m_gestic_talk_self_assured_01`、`m_gestic_listen_neutral_01`、`m_idle_waiting_01`、`m_idle_drunk_01`、`f_idle_drunk_01`、`f_crouch_idle`、`m_crouch_idle`、`m_work_table`、`f_work_mid`、`m_invite_sit`、`f_sit_down_table_left`、`f_sit_stand_up_table_left`。

其中 10 个是给玩家双手用的参考动作：`m_documents_take / in / idle / check / note / out`、`m_documentfile_idle`、`m_newspaper_hand_idle`、`m_newspaper_arm_idle`、`m_try_door_outwards`。它们是不带道具的全身表演（文件拿在腰腹高度），所以没有整段照搬到第一人称里；目前取用的是其中的手形——`m_documents_take` 1.6 秒处伸手去拿的手、`m_documents_check` 5.0 秒处托着文件的手——由 `HandPoseBaker.FromClip` 直接读出这两帧的手指肌肉数值。

## 家具与道具：Poly Haven

- 来源：<https://polyhaven.com>（通过其公开 API 获取 FBX 与 1K 贴图）
- 授权：CC0 1.0（公有领域，无需署名）
- 位置：`Assets/ThirdParty/PolyHaven/<资产 ID>/`

最初的 33 件：`ArmChair_01`、`Chandelier_01`、`ClassicConsole_01`、`ClassicNightstand_01`、`CoffeeCart_01`、`GothicBed_01`、`Sofa_01`、`WetFloorSign_01`、`WoodenChair_01`、`WoodenTable_01`、`desk_lamp_arm_01`、`drawer_cabinet`、`fancy_picture_frame_01`、`fire_alarm`、`hanging_picture_frame_01`、`korean_fire_extinguisher_01`、`medical_box`、`metal_toolbox`、`modern_ceiling_lamp_01`、`modern_wooden_cabinet`、`ornate_mirror_01`、`power_box_01`、`screwdriver`、`service_pistol`、`small_plastic_torch`、`steel_frame_shelves_01`、`utility_box_01`、`vintage_cabinet_01`、`vintage_flashlight`、`vintage_suitcase`、`wall_clock`、`wooden_crate_01`、`wooden_crate_02`。

2026-12-14 补充 101 件（共 134 件），按用途分：

- **负一层 · 工具间**：`adjustable_wrench`、`pipe_wrench`、`pliers`、`bolt_cutters_01`、`crowbar_01`、`cross_pein_hammer`、`ratchet_wrench`、`flathead_screwdriver`、`measuring_tape_01`、`retro_multimeter`、`metal_tool_chest`、`tool_cart`、`hand_truck`、`wooden_ladder`、`lightbulb_01`、`pull_chain_light_socket`
- **负一层 · 配电与管道**：`utility_box_02`、`portable_generator`、`modular_electric_cables`、`modular_industrial_pipes_01`、`modular_airduct_rectangular_01`、`mounted_fluorescent_lights`、`caged_hanging_light`、`industrial_wall_lamp`、`rollershutter_door`
- **负一层 · 仓储清洁**：`worn_metal_rack`、`cardboard_box_01`、`plastic_crate_01`、`industrial_storage_cart`、`plastic_broom`、`dustpan`、`bleach_bottle`、`trashbag`、`metal_trash_can`、`wicker_basket_01`、`old_bed_frame`、`plastic_thermos`、`modified_thermos`
- **客房层 · 餐厅**：`dining_table`、`dining_chair_02`、`round_wooden_table_01`、`tea_set_01`、`brass_goblets`、`jug_01`、`wine_bottles_01`、`carved_wooden_plate`、`wooden_bowl_01`、`croissant`、`carrot_cake`、`strawberry_chocolate_cake`、`vintage_electric_kettle`、`brass_pot_01`
- **客房层 · 客房**：`vintage_day_bed`、`GothicCabinet_01`、`GothicCommode_01`、`painted_wooden_nightstand`、`throw_pillows_01`、`side_table_01`、`Rockingchair_01`、`round_spectacles`、`alarm_clock_01`、`book_encyclopedia_set_01`、`standing_picture_frame_01`、`potted_plant_01`、`vintage_oil_lamp`、`ceramic_vase_01`
- **客房层 · 疗程室**：`wheelchair_01`、`vintage_crutches_01`、`medical_tape`、`chemistry_set`、`vintage_microscope`、`metal_office_desk`、`metal_stool_01`
- **客房层 · 档案**：`binder_notebook`、`clipboard`、`office_notepads`、`stationery_supplies`、`vintage_stapler`、`wooden_bookshelf_worn`、`Shelf_01`、`vintage_wooden_drawer_01`、`filmstrip_projector_8mm`
- **门厅层**：`large_castle_door`、`large_iron_gate`、`CashRegister_01`、`vintage_telephone_wall_clock`、`mantel_clock_01`、`vintage_grandfather_clock_01`、`sofa_02`、`CoffeeTable_01`、`Chandelier_02`、`potted_plant_02`、`marble_bust_01`、`security_camera_01`、`Megaphone_01`、`vintage_radio_transceiver`、`Ottoman_01`、`hanging_picture_frame_02`、`fancy_picture_frame_02`、`pocket_watch`、`gate_latch_01`

2026-12-18 补充 15 件楼外用的（共 149 件）：

- **前院与院门**：`street_lamp_01`、`street_lamp_02`、`covered_car`、`painted_wooden_bench`、`tree_stump_01`、`rock_moss_set_01`
- **下山路**：`modular_electricity_poles`、`concrete_road_barrier`、`mountainside`、`dead_tree_trunk_02`
- **植物**：`fir_sapling`、`pine_sapling_small`、`shrub_03`、`shrub_04`、`fern_02`

植物的叶片轮廓在素材里是单独一张 `*_alpha` 图。生成场景时把它并进颜色贴图的透明通道，另存到 `Assets/Art/Outside/<材质名>_cut.png`，叶片按这张图镂空。远处的树林是贴片：`Tools/PropArt/make_tree_cards.py` 用 Blender 把 `fir_sapling`、`pine_sapling_small` 一层层叠成十二米高的整树，渲染成 `Assets/Art/Outside/tree_*.png`，这三张图是由 CC0 素材渲染出来的衍生图，随仓库提交。

每件的页面地址为 `https://polyhaven.com/a/<资产 ID>`。

`small_plastic_torch`（作者 Abiyyu Panggalih）是玩家右手握的手电：构建时缩到 18 cm 长，并去掉了会穿过手指的腕绳（只删网格里那两块独立的绳子，机身未改）。原先的 `vintage_flashlight` 是带顶部提把的方盒提灯，握在手里不自然，现在只作为找不到新模型时的后备。

## 伸手动作：Mesh2Motion

- 来源：<https://github.com/Mesh2Motion/mesh2motion-app>（`main` 分支，`static/assets/human/animations/`）
- 授权：CC0 1.0（模型、骨架、动画），原文见 `Assets/ThirdParty/Mesh2Motion/LICENSE-CC0.md`
- 位置：`Assets/ThirdParty/Mesh2Motion/`；下载到的 GLB 在 `Source~/`（Unity 不导入），由 `Tools/ThirdPartyAssets/glb_to_fbx.py` 用 Blender 转成 FBX，再由 `Assets/Editor/ClipLab.cs` 设为 Humanoid 动画
- 共 22 个片段（约 1.4 MB）：`chest-open`、`consume`、`crouch-idle`、`hit-chest`、`hit-head`、`hit-knockback`、`idle-lantern`、`idle-torch`、`interact`、`kneel`、`knock`、`laytoidle`、`open-door`、`pick-up`、`pickup-table`、`push`、`rest-pose`、`sitting-writing`、`sleeping`、`texting-walk`、`walk-cautious`、`weapon-draw`，外加 `skeleton.glb`

另有 11 个手枪片段（约 0.6 MB，2026-12-13 下载）：`pistol-idle`、`pistol-idle-aim`、`pistol-aim-up`、`pistol-aim-neutral`、`pistol-aim-down`、`pistol-shoot`、`pistol-fire`、`pistol-walk`、`pistol-reload`、`pistol-reload-2`、`pistol-prone`。夜班护士用到其中两个，整段播放：`pistol-idle-aim` 是她举枪的站姿（左臂那部分同时用作巡逻时举手电的姿势），`pistol-fire` 的第一下后坐是她开枪的动作。

2026-12-14 补充 32 个片段（约 2 MB），给感染者和白天的动作用：`zombie-idle`、`zombie-idle-2`、`zombie-rise`、`zombie-run`、`zombie-scratch`、`zombie-walk`、`zombie-walk-2`、`zombie-walk-3`、`zombie-yell`、`melee-hook`、`punch-cross`、`kick-breach`、`death-a`、`death-b`、`death-c`、`death-d`、`shiver`、`tired-hunched`、`idle-hurt`、`sit-ground-crying`、`sit-ground-idle`、`crawl`、`walk-carry`、`walk-injured`、`fixing-kneeling`、`hammering`、`climb-ladder`、`idle-foldarms`、`head-nod`、`reject`、`sitting-idle`、`confused`。这些都是在整个身体上播放的，人形骨架同样取自 `t_pose.fbx`。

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

最初的 12 套：`dirty_carpet`、`herringbone_parquet`、`wood_floor_worn`、`concrete_floor_worn_001`、`beige_wall_001`、`decrepit_wallpaper`、`plastered_wall_04`、`wooden_panels`、`dark_paneled_wood`、`walnut_veneer`、`ceiling_interior`、`white_plaster_02`。

2026-12-14 补充 16 套（共 28 套）：`marble_01`、`marble_tiles`、`long_white_tiles`、`floor_tiles_06`、`concrete_wall_008`、`brick_wall_001`、`metal_plate`、`rusty_metal_02`、`metal_grate_rusty`、`rough_linen`、`velour_velvet`、`fabric_pattern_07`、`old_linoleum_flooring_01`、`painted_plaster_wall`、`rough_pine_door`、`leather_red_02`。其中 `fabric_pattern_07` 和 `leather_red_02` 的颜色图有多个配色，取的是第一个（`col_1` / `coll1`）。

2026-12-18 补充 12 套楼外用的（共 40 套）：`gravel_floor_02`（前院碎石）、`cobblestone_floor_08`（台阶前的铺石）、`road_damaged`（下山路）、`forrest_ground_01`、`brown_mud_leaves_01`（林地与墙根）、`worn_plaster_wall`（外墙）、`grey_plaster_03`（线脚与转角石）、`worn_mossy_plasterwall`（院墙）、`grey_roof_tiles_02`（屋面）、`red_brick_03`（烟囱）、`mossy_stone_wall`、`concrete_moss`（备用）。

2026-12-14 下载 3 张窗外天空（2K HDR，约 11 MB），放在 `Assets/ThirdParty/PolyHavenSkies/`：`kloofendal_misty_morning_puresky`（清晨薄雾）、`kloofendal_overcast_puresky`（阴天）、`belfast_sunset_puresky`（黄昏）。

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

另有一条：`Assets/Art/Audio/Story/weeping.ogg`（bulbastre，CC BY 3.0，见下）。

**课程报告、演示视频的致谢里要写上这两条。**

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

### 第五日、第五夜的音效（`Assets/Art/Audio/Story/`）

35 个短文件（约 11 MB，直接提交），由 `Tools/StoryAudio/make_story_audio.py` 从下面"备用素材"一节的录音里裁剪、滤波得到，每条取自哪个文件写在脚本里。来源：

- BigSoundBank（CC0）：敲门、衣料、餐盘、灯泡、赤脚脚步、倒地、倒水（改成电水壶烧开）、窗外风声、电流声、餐具
- OpenGameArt（CC0）：电闸（CleytonKauffman）、机器停转（Cough-E）、杯子（TinyWorlds）、金属与木头撞击（rubberduck）、梯子（BMacZero）、感染者的低吼与叫声（artisticdude，Zombies Sound Pack）
- Wikimedia Commons：留声机 *Homesick*（Ted Lewis and his Band，公有领域）；**抽泣声 `weeping.ogg`：Woman crying，作者 bulbastre，CC BY 3.0，<https://commons.wikimedia.org/wiki/File:Woman_crying.ogg>，必须署名**

### 第六日的音效（同一目录）

由同一个脚本的 `day_six()` 裁剪，约 30 个文件：

- BigSoundBank（CC0）：货梯运行、前台的铃、电锁与读卡器、警报、铁链、正门、闸门落下、喘息、窗外的风、电话铃
- OpenGameArt（CC0）：货梯门、到站铃、插销的绞盘与撞击、钟的滴答、玻璃碎裂、金属撞击
- Nox Sound（CC0）：碎石脚步
- **结局配乐 `ending_theme.mp3`："Peaceful Desolation"，Kevin MacLeod（incompetech.com），CC BY 4.0，<https://creativecommons.org/licenses/by/4.0/>，必须署名**

### 做过的处理

- `doors_and_props/` 的 15 个文件原始录音很轻，统一做了峰值归一化（最多放大 6 倍）。
- 界面音效（`Assets/Art/Audio/UI/` 下 5 个文件）不是另找的素材，而是用 `Tools/UiAudio/make_ui_audio.py` 从 `doors_and_props/` 的 CC0 录音里裁出来的：`menu_tick`、`menu_confirm` 取自开关声，`menu_latch` 取自门锁声，`paper_out`、`paper_flick` 取自翻纸声。只做了裁切和首尾淡入淡出，没有合成。
- `gun/pistol_shot_1..3.wav` 是从一段连开四枪的 CZ-52 录音（`cz.wav`）里切出的后三枪，各加了淡入淡出。
- 其余文件原样复制，只改了个别文件名前缀。

## 备用素材（已下载，还没接进游戏）

下载日期：2026-12-14。这一批是给另外两层楼、白天和感染者准备的原始素材：小道具还是作者给的格式（OBJ、.blend、压缩包），音效是成包的录音，用哪条还要逐条挑。它们放在名字以 `~` 结尾的 `Source~` 目录里，Unity 不会导入，也不进 git。真正用到某个文件时，再把它转好格式、拷进 `Assets/ThirdParty/` 的正式目录，并在上面相应的小节里登记。

恢复方法（只有要动这些素材的人才需要）：

```powershell
python Tools/ThirdPartyAssets/fetch_third_party.py staging_manifest.json
```

每个文件的地址、大小、来源页面、授权和作者记录在 [Tools/ThirdPartyAssets/staging_manifest.json](Tools/ThirdPartyAssets/staging_manifest.json)，共 118 个文件、313.2 MB。下面按来源汇总。

### 小道具模型与血迹贴图（`Props/Source~/`）

| 内容 | 来源页面 | 作者 | 授权 | 文件 |
| --- | --- | --- | --- | --- |
| 病床 | <https://app.gazebosim.org/OpenRobotics/fuel/models/CGMClassic> | OpenRobotics | CC BY 4.0 | `CGMClassic.zip`，1.5 MB |
| 枕头 | <https://app.gazebosim.org/OpenRobotics/fuel/models/HospitalPillow> | OpenRobotics | CC BY 4.0 | `HospitalPillow.zip`，0.4 MB |
| 输液架 | <https://app.gazebosim.org/OpenRobotics/fuel/models/IVStand> | OpenRobotics | CC BY 4.0 | `IVStand.zip`，0.7 MB |
| 器械车 | <https://app.gazebosim.org/OpenRobotics/fuel/models/InstrumentCart1> | OpenRobotics | CC BY 4.0 | `InstrumentCart1.zip`，0.1 MB |
| 布草车 | <https://app.gazebosim.org/OpenRobotics/fuel/models/ScrubsTrolley> | OpenRobotics | CC BY 4.0 | `ScrubsTrolley.zip`，0.4 MB |
| 转运推床 | <https://app.gazebosim.org/OpenRobotics/fuel/models/TrolleyBed> | OpenRobotics | CC BY 4.0 | `TrolleyBed.zip`，1.0 MB |
| 血溅图 | <https://opengameart.org/content/blood-splat> | TobiasM | CC0 | `blood_splat.png`，86 KB |
| 血迹纹理 | <https://opengameart.org/content/blood-splatter> | ExileGL | CC0 | `blood.png`，2.5 MB |
| 铁链（PBR 贴图） | <https://opengameart.org/content/chain> | Kutejnikov | CC-BY 4.0 | `chain.7z`，35.1 MB |
| 密码挂锁 | <https://opengameart.org/content/dial-padlock-asset> | AlexanderZotov | CC0 | `3DPadlockPackage.zip`，6.2 MB |
| 天花板通风口 | <https://opengameart.org/content/office-air-vent> | GeekGirl.Joy | CC0 | `air_vent.zip`，2.3 MB |
| 注射器 | <https://opengameart.org/content/syringe> | Arido | CC0 | `Syringe.blend`，0.7 MB |
| 木板门 | <https://opengameart.org/content/wooden-door-0> | Lucian Pavel | CC0 | `Wooden Door.zip`，3.4 MB |

医院那一套（Gazebo Fuel，OpenRobotics）是 OBJ 加一张颜色贴图，没有法线和粗糙度图；器械车是带显示器的现代内镜台车，和老疗养院的年代不太合，用之前要再看。注射器是没有贴图的简单模型。木板门是谷仓式的拼板门，只适合负一层。

### 音效与音乐（`Audio/Source~/`）

**BigSoundBank（<https://bigsoundbank.com>，实地录音）**：39 个文件，127.5 MB；授权 CC0（39 个）。

内容：Barn lock, unlocking、Beeps of digital code、Body Fall #1、Boiler at the Geofón、Breathless Man、Cartridge case 9 mm on concrete #1、Cloth、Counter bell #1、Creaking metallic door、Cutlery, Manipulations on Plate、Dial Phone #1、Door、Door Slamming #1、Electric strike #1、Elevator, 3 floors、Evacuation Alarm #1、feet (slipper on floor)、Fire Alarm: Communities #3、Flashing Light Bulb #4、Footsteps (barefoot on wooden stairs)、Footsteps, Shoe on Concrete、Grandfather clock, ticking、Hot water in mug #1、Industrial switch #1、Knock on a light door、Man cough #1、Medium chain、Mouth Noises #1、Neon or transformer #1、Scissors、Small plate, set on table、Socotel ringtones #3、Step, Shoe on Stone Staircase、Steps (slipper on tiling)、Strangled man #1、Thunder #1、Whistling of the Wind #1、Wind from inside #1、Wooden barn door。作者除注明外都是 Joseph Sardin；`Door Slamming #1` 是 charlesdu76，`Evacuation Alarm #1` 是 Axeline T.，`Mouth Noises #1` 是 DavidGreck。

**OpenGameArt（<https://opengameart.org>）**：47 个文件，53.1 MB；授权 CC0（47 个）。

| 内容 | 页面 | 页面上的作者 |
| --- | --- | --- |
| 100 CC0 metal and wood SFX | `/content/100-cc0-metal-and-wood-sfx` | rubberduck |
| 100 CC0 SFX | `/content/100-cc0-sfx` | rubberduck |
| 30 CC0 SFX loops | `/content/30-cc0-sfx-loops` | rubberduck |
| 68 Workshop Sounds | `/content/68-workshop-sounds` | bart |
| Airvent Loop | `/content/airvent-loop` | Longor |
| Ambient Bird Sounds | `/content/ambient-bird-sounds` | isaiah658 |
| Bell dings/chimes | `/content/bell-dingschimes` | PWL |
| Chain winch sounds | `/content/chain-winch-sounds` | bart |
| cutlery sounds | `/content/cutlery-sounds` | TinyWorlds |
| Door Open, Door Close Set | `/content/door-open-door-close-set` | qubodup |
| Elevator_Door | `/content/elevatordoor` | PagDev |
| Footsteps | `/content/footsteps-0` | GboxMikeFozzy |
| Generator (loop) | `/content/generator-loop` | YCbCr |
| Machine shutting down | `/content/machine-shutting-down` | Cough-E |
| Mechanical Sounds | `/content/mechanical-sounds` | BMacZero |
| Metal footsteps on concrete | `/content/metal-footsteps-on-concrete` | Thimras |
| Metal Interactions | `/content/metal-interactions` | qubodup |
| old elevator door | `/content/old-elevator-door` | sinny |
| Rain + Long Thunder | `/content/rain-long-thunder` | WuxiaScrub |
| Rain (loopable) | `/content/rain-loopable` | Ylmir |
| SFX - Circuit breaker | `/content/sfx-circuit-breaker` | CleytonKauffman |
| Sick Noises | `/content/sick-noises` | frosty ham |
| Ticking clock. | `/content/ticking-clock` | bart |
| Undead Moans | `/content/undead-moans` | AntumDeluge |
| Zombies Sound Pack | `/content/zombies-sound-pack` | artisticdude |

**Wikimedia Commons**：8 个文件，8.1 MB；授权 Public domain（5 个）、CC BY 4.0（2 个）、CC BY 3.0（1 个）。

| 文件 | 作者 | 授权 |
| --- | --- | --- |
| [Ben_Selvin_-_I'm_Forever_Blowing_Bubbles.ogg](https://commons.wikimedia.org/wiki/File:Ben_Selvin_-_I%27m_Forever_Blowing_Bubbles.ogg) | John Kellette | Public domain |
| [Elevator_door_closing.ogg](https://commons.wikimedia.org/wiki/File:Elevator_door_closing.ogg) | stephan | Public domain |
| [Emptying_syringe_in_water_slow.ogg](https://commons.wikimedia.org/wiki/File:Emptying_syringe_in_water_slow.ogg) | ezwa | Public domain |
| [Homesick_Ted_Lewis_and_his_Band.ogg](https://commons.wikimedia.org/wiki/File:Homesick_Ted_Lewis_and_his_Band.ogg) | Ted Lewis and his Band | Public domain |
| [Hydraulic_elevator_ride.ogg](https://commons.wikimedia.org/wiki/File:Hydraulic_elevator_ride.ogg) | stephan | Public domain |
| [Pill_bottle_rattle_(Gravity_Sound).wav](https://commons.wikimedia.org/wiki/File:Pill_bottle_rattle_(Gravity_Sound).wav) | Gravity Sound | CC BY 4.0 |
| [WWS_Firedepartmentbell.ogg](https://commons.wikimedia.org/wiki/File:WWS_Firedepartmentbell.ogg) | Work With Sounds / Konrad Gutkowski | CC BY 4.0 |
| [Woman_crying.ogg](https://commons.wikimedia.org/wiki/File:Woman_crying.ogg) | bulbastre | CC BY 3.0 |

两张老唱片（1919 年的 *I'm Forever Blowing Bubbles*、1922 年的 *Homesick*）在 Commons 上标的是公有领域，依据是美国的版权期限，其他法域没有核对。

**Kevin MacLeod 的配乐（<https://incompetech.com>）**：11 个文件，70.1 MB；授权 CC BY 4.0（11 个）。

曲目：*Chase Pulse*、*Darkness Speaks*、*Heartbreaking*、*Interloper*、*Lightless Dawn*、*Long Note Two*、*Mystery Sting*、*Ominous*、*Past the Edge*、*Peaceful Desolation*、*Stay the Course*。

**Nox Sound「Essentials Series」音效包**：<https://nox-sound-design.itch.io/essentials-series-sfx-nox-sound>，作者 Nox_Sound_Design，页面写明 "All sounds are released under CC0"。一个压缩包 `Essentials_Series_NOX_SOUND.zip`，1,036,374,981 字节（约 988 MB），1,644 条 WAV（48 kHz / 24 bit）：12 种地面的脚步声（金属 74 条、瓷砖 20 条、石头 31 条、木头 24 条等）、两男两女的喘息咳嗽痛呼约 650 条、电器和日光灯的电流声、雨和风。itch.io 的下载地址是临时签发的，写不进清单：要用的人在页面上点 Download Now →"No thanks, just take me to the downloads"，把压缩包放到 `Assets/ThirdParty/Audio/Source~/NoxSound/`。

### 用到时要署名的

下面几项是 CC BY，**只要游戏里实际用了其中的文件，课程报告和演示视频的致谢里就要写上**：

- 医院套件：OpenRobotics（Gazebo Fuel），CC BY 4.0
- 铁链：Kutejnikov（OpenGameArt），CC BY 4.0
- 配乐：Kevin MacLeod（incompetech.com），CC BY 4.0
- Wikimedia Commons：Gravity Sound（药瓶声，CC BY 4.0）、Work With Sounds / Konrad Gutkowski（警钟，CC BY 4.0）、bulbastre（抽泣声，CC BY 3.0）

### 看过但没有用的来源

- **ShareTextures**（钥匙、旧电话、楼梯）：标的是 CC0，但条款另外写了不许自动下载、不许把直链写进第三方工具、不许用于暴力内容。恢复脚本和这个题材都踩线，所以没有下载。
- **Sonniss GDC 音效合集**：可以免费商用，但不是 CC 授权，原始文件不许公开分发，体积几十 GB，没有下载。
- 两段餐厅环境录音里能听清法语对话，不适合这个场景，没有下载。
