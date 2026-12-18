# 《第六日退房》（`CheckoutDay6`）

Unity 6（`6000.5.7f1`）+ URP 的第一人称潜行恐怖游戏。从头到尾可以通关：第四夜 → 第五日白天 → 第五夜 → 第六日清晨 → 第六日 17:30 封楼，共三层楼（一楼门厅、客房层、负一层），四个结局。故事与玩法的总规划见 [DESIGN_STORY_BIBLE.md](DESIGN_STORY_BIBLE.md)。

## 1. 怎么跑

**直接玩打包好的版本**：运行 `Builds/NightSlice/CheckoutDay6.exe`。

**在 Unity 里打开**（需要 Unity `6000.5.7f1`）：

0. 克隆：`git clone https://github.com/CXP-2024/CheckoutDay6.git`
1. 克隆后先恢复第三方素材（模型、贴图不进 git，见 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)）：`python Tools/ThirdPartyAssets/fetch_third_party.py`
   - 可选：装有 Blender 时再跑一次 `blender -b --factory-startup --python Tools/ThirdPartyAssets/glb_to_fbx.py`，把 Mesh2Motion 的动作片段转成 FBX。只有重新生成场景（`NightSliceBuilder`）时才用得到；没有这些文件也能生成，伸手动作会退回普通缓动，并在构建报告里给出 WARNING。
2. 用 Unity Hub 打开本目录，打开 `Assets/Scenes/NightSlice.unity`，点 Play。

场景是代码生成的，**不要手改场景文件**。改布局、灯光、道具请改 `Assets/Editor/NightSliceBuilder.cs`，然后用菜单 **CheckoutDay6 → Build Night Slice Scene** 重新生成。

## 2. 操作

| 按键 | 功能 |
| --- | --- |
| `W A S D` / 鼠标 | 移动 / 视角 |
| `Shift` | 奔跑（脚步声传得很远） |
| `C` / `Ctrl` | 蹲下（脚步轻、不容易被看见；蹲着开门是"轻轻推开"） |
| `E` | 互动：开关门、拿起纸条（再按一次放回去或折好带走）、拿东西、躲进衣柜或木箱、上床 |
| `F` | 手电（开着更容易被看见） |
| 对话时 | 滚轮（或 `W` / `S`、方向键）换选项；`E`、`F`、左键、空格或回车确认，也用来看下一句 |
| `H` | 用医疗包 |
| `Tab` | 按住看便签：这一步去哪、怎么做，以及随身物品和按键（大目标一直在左上角） |
| `Esc` | 暂停；手里拿着纸条时是放下纸条 |
| `R` | 死亡或暂停时从上一个检查点重来 |

## 3. 流程

**第四夜**：在员工宿舍醒来，看前任留下的纸条 → 去布草间找档案室的备用钥匙 → 进档案室读到封楼通知（拿走时会弄出很大的响声）→ 回宿舍躺下。

**第五日 · 晨**（没有敌人，做什么、怎么做都会留到晚上）：

1. 去餐厅见管家，领钥匙和当天的活。他手边那杯写着"08"的茶，喝或不喝自己定。
2. 给 002 的林女士、005 的周先生送早餐。
3. 擦掉 008 门口的"酒渍"，并在登记簿上写下它是什么。
4. 去负一层工具间清点。撬棍可以照实放回、藏起来，或者直接带走。
5. 回宿舍等天黑。

**第五夜**：目标是进疗程室，看看那杯茶里是什么。有三条路，准备得越多越轻松：

| 办法 | 前提 | 代价 |
| --- | --- | --- |
| 让二号闸跳掉，电磁锁会自己松开 | 白天拧松了二号闸，夜里插上茶水间的电水壶（也可以直接下楼拉总闸） | 整层变黑，护士会下楼修 |
| 用撬棍撬门 | 手里有撬棍 | 响声整层都听得见 |
| 从负一层的梯子爬回布草间 | 用撬棍撬开盖板 | 开出一条可以反复走的近路 |

**第六日 · 晨**（没有敌人，左下角开始倒数到 18:00）：

1. 去一楼前台见管家。他会把昨夜留下的痕迹一件件摆在台面上。痕迹越多，傍晚越难：累计到 3 分，楼梯的铁门会上锁，护士改在门厅巡逻，门厅里还会多一个住客。把撬棍还给他，或者交出剂量单，能减 2 分。
2. 核对登记簿；从配电室拿保险丝修好货梯（之后三层都能坐）；向 002 和 005 收回房门钥匙。
3. 002 的林女士醒着。最后一支抑制剂，留给她还是自己留着，只能选一样。
4. 005 的周先生如果信得过你，会给你管家办公室的钥匙；信不过，也会告诉你正门磁锁归哪个闸管。

**第六日 · 暮**（17:30–18:00，实际约 12 分钟）：从一楼正门出去，下台阶，穿过前院，走出院门才算逃脱。开正门有两个办法，可以混着用：

| 办法 | 怎么做 | 代价 |
| --- | --- | --- |
| 刷卡 | 进一楼管家办公室（钥匙或撬棍），从铁盒里拿总门禁卡，在正门右边刷 | 插销要退六秒多，整个门厅都听得见 |
| 撬门 | 正门上下两根插销随时可以用撬棍撬断；磁锁要么去负一层配电室拉掉第三个闸，要么带电硬撬两下 | 护士会下楼合闸；带电硬撬的动静很大。插销已经撬断时，一断电门会自己弹开，来电也关不回去 |

上一楼可以走楼梯，也可以坐货梯；铁门锁着时，撬棍能撬断链子。17:50 开始拉警报。

**四个结局**：

| 结局 | 条件 |
| --- | --- |
| 仓皇脱身 | 逃出去了，但没带齐剂量单和封楼通知 |
| 失控档案 | 带着剂量单和封楼通知逃出去 |
| 最后一次清醒 | 同上，并且把抑制剂留给了林女士（护士截住你时，她会弄出声响把人引开） |
| 第六日入住 | 到 18:00 还没出去，或者自己躺回床上 |

结局之后按 `E` 回到 17:30，可以接着试别的结局；结算页会显示见过几个。

每完成一步自动存档；暂停页（`Esc`）里可以随时"保存进度"，从暂停页退出时也会再存一次。存档记着进度和人站的位置，退出后标题页会出现"继续游戏"，并写着存档是哪一天、什么时候存的。有人正盯着、躲在柜子里或者在货梯里时存不了，暂停页会说明原因。死亡后按 `R` 读取最近一次存档；读档后楼里的人回到各自的路线上。

## 4. 规则（为什么会暴露）

- **视线**：夜班护士只在真的看得见你时才知道你在哪。准星外的圆环是她的察觉程度，填满即被发现。蹲下更难被看见，开手电更容易。
- **听觉**：声音穿墙、穿关着的门会大幅衰减，沿走廊拐弯也会衰减。隔着墙正常走路听不见，奔跑听得见。
- **开枪**：她开枪前一定先站定、喊"站住。别动。"、双手举枪瞄准约 1.4 秒（没有瞄准线，看她的姿势、听上膛声）。这段时间里任何声音都不会打断她，但只要你躲到拐角或门后让她看不见，这一枪就落空。中一枪掉一半血。
- **追踪**：看不见你之后，她只去最后看见或听见你的位置，在那附近按远近查两三个躲藏点，然后放弃，回去巡逻。
- **躲藏**：钻进衣柜或木箱要一两秒，门（盖）合上之前你仍然看得见；她亲眼看见你躲进去会直接来开门，只是听到动静时，才会查附近的躲藏点。
- **看纸条**：纸条是拿在手里看的，时间不会停，夜班护士照常巡逻。
- **008 房**：正常走过会惊动里面的东西，撞门声会把夜班护士引过来。蹲着走不会。
- **感染的住客**（第五夜）：眼睛不好，耳朵很灵。听见声音就过去；普通的门会被他们砸开，宿舍的门砸不开。手电照到脸，他们会缩一下，然后冲过来。
- **三方**：护士看见感染者会喊话、开枪；感染者听见枪声会围过去，也会从背后扑她。把其中一方引到另一方跟前，是过走廊最省事的办法。中枪的感染者只是倒下，过一会儿会再起来。
- **茶的后劲**：第五日早上喝了那杯茶，第六日傍晚会不时发作：眼前发花，喘气声会被听见。抑制剂能压住，但那样就没有第二支留给别人了。
- **货梯**：慢，出发和到站都有响动，但没有人能跟着你坐。
- **声音提示**：心跳声说明她离你近（隔墙也算）或者正在注意你；出现急促的喘息声说明你已经被盯上了。

## 5. 目录

```text
Assets/
├─ Editor/
│  ├─ NightSliceBuilder.cs       # 生成整个场景：墙体门窗、摆放道具、灯光、玩家、夜班护士、烘焙 NavMesh
│  ├─ NightSliceBuilder.Floors.cs # 餐厅、疗程室、002/005 房、楼梯、负一层
│  ├─ NightSliceBuilder.Phases.cs # 各时段的灯光与调色、白天的人、感染者、巡逻路线、音效槽位
│  ├─ NightSliceBuilder.Lobby.cs  # 一楼门厅、前台、管家办公室、上行楼梯与铁门、货梯、正门
│  ├─ NightSliceBuilder.DaySix.cs # 第六日两段的灯光与人物、四个结局的画面
│  ├─ SliceKit.cs                # 以米为 UV 单位的盒体网格、PBR 材质、按包围盒摆放道具
│  ├─ RocketboxImportSettings.cs # Rocketbox 人物的导入规则
│  └─ ThirdPartyImportCheck.cs   # 第三方人物、动画、道具的导入检查
├─ Scripts/
│  ├─ Core/   GameManager（目标、字幕、检查点、结算） GameInput  SoundEmitter  GameAudio（全部音效）
│  ├─ Player/ FirstPersonController  PlayerInteractor  IInteractable
│  ├─ Story/  StoryState（跨昼夜的状态与存档） PhaseDirector（按时段布置同一栋楼）
│  │          Chapter 及 NightFour / DayFive / NightFive / DaySix / LastHour（各段的目标、门、对话） Talk  Npc  StoryProp
│  ├─ AI/     InspectorAI（夜班护士） InfectedAI（感染的住客） Threats  Hearing（声音遮挡） AimRig（举枪）
│  ├─ World/  DoorInteractable  HidingSpot  NoteInteractable  PickupInteractable  BedInteractable
│  │          NoiseReactiveDoor（008）  SoundBlocker  NavMeshDataLoader  FlickerLight  SceneAtmosphere  PowerGrid（停电与电磁锁）  GoodsLift（货梯）
│  ├─ UI/     GameHUD（全部用代码搭建）  EndingStage（结局画面）
│  └─ Dev/    DevAutoTest（第四夜自测） DevStoryTest（第五日、第五夜自测） DevEndingTest（第六日与结局自测）
├─ Art/Audio/Story/              # 由 Tools/StoryAudio 裁剪出的音效
├─ Art/Characters/               # 由 Tools/CharacterArt 改出的感染者面部贴图
├─ Art/Props/                    # 由 Tools/PropArt 生成的自制道具：模型和烘焙贴图
├─ Art/Outside/                  # 楼外的树贴片和镂空叶片贴图（由素材渲染、合成）
├─ Art/NightSlice/               # 生成的材质、网格、NavMesh、后处理配置、动画控制器
└─ ThirdParty/                   # 第三方素材（本体不进 git）
Tools/
├─ run_selftest.ps1              # 重建场景 + 打包 + 自测
├─ ThirdPartyAssets/             # 素材清单与恢复脚本
├─ PropArt/                      # 自制道具（冷柜、灯具、餐具、窗帘、床品等）的 Blender 建模与烘焙脚本
└─ LegacyPrototype/              # 上一版原型的流程代码和场景，仅留作参考，不参与编译
```

## 6. 自测

```powershell
powershell -File Tools\run_selftest.ps1
```

会重新生成场景、打包，再让游戏自己跑一遍：NavMesh 是否加载、巡逻、隔墙听觉、008 房、被发现到开枪、瞄准不被打断、断视线躲枪、搜索后放弃、躲藏点检查、死亡重开、宿舍内是否安全、准星提示、整条目标线；然后接着玩第五日（对话、送餐、拆灯、擦渍、走楼梯、清点、从硬盘读档还原）和第五夜（遇见、砸门、手电、扑咬、护士与感染者互斗、停电与修复、撬门、死亡后还原）、第六日清晨（清点、登记簿、修货梯并坐上去、002、005）、两条出门路线、四个结局，以及主线走不到的分支（喝下 08 号茶、直接带走撬棍、留下抑制剂、交出又拿回剂量单）。结果写在 `Temp/SelfTest/autotest.txt`，同时存一组截图。测试窗口在屏幕外运行，静音，不接收键鼠输入。改了便签或目标文字，另用 `-ckStory slips` 把每个阶段的便签各截一张，并检查有没有字写出纸外。

改自制道具：`blender -b --factory-startup -P Tools/PropArt/make_props.py -- cold_cabinet`（可写多组名字，不写就全部重做），磨损贴图、灯罩和员工证用 `python Tools/PropArt/make_surfaces.py`，然后重新生成场景。楼外的门廊、立面线脚和院墙是 `porch`、`facade`、`yard` 三组；树林的贴片用 `blender -b --factory-startup -P Tools/PropArt/make_tree_cards.py` 重做。

只想跑其中一段，给游戏加参数 `-ckStory day`、`night`、`pry`、`six`（第六日清晨）、`last`（两条出门路线）、`ends`（其余结局）、`tea`（主线外的分支）、`shots` 或 `shots6`（只截各场景的图）。自测用自己的存档文件，不会动玩家的存档。

## 7. 署名

游戏里实际用到、授权要求署名的素材：

- 结局配乐 "Peaceful Desolation"，Kevin MacLeod（<https://incompetech.com>），CC BY 4.0
- 抽泣声 Woman crying，bulbastre（Wikimedia Commons），CC BY 3.0
- Horror Sound Effects Library，Little Robot Sound Factory（<http://www.littlerobotsoundfactory.com>），CC BY 3.0

其余素材的来源和授权见 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)。

## 8. 已知不足

- 第六日的难度（12 分钟的时限、护士的巡逻强度）是按自测和估算定的，没有真人从头玩过计时。
- 自测里，护士和住客多数时候是停住的，或者被放到指定位置；它证明每条路走得通，不证明好不好玩。
- 音效的选用和音量是按文件名、时长和波形数据定的，没有人耳听过，哪条不合适直接换 `GameAudio` 上对应的槽位即可。没有人声，所有台词只有字幕。
- 夜班护士试门把手用的还是原来男性角色的动作，手里的枪没有收起来。
