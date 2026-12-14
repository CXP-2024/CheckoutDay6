# 《第六日退房》— 第四夜切片（`CheckoutDay6`）

Unity 6（`6000.5.7f1`）+ URP 的第一人称潜行恐怖游戏。当前版本是**一个夜晚的可玩切片**：一层客房楼、一个持枪查房的夜班护士、一条完整的夜间目标线。设计基准是《第六日退房》Proposal v2（设计文档不在本仓库里）。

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
| `H` | 用医疗包 |
| `Tab` | 按住显示当前目标和随身物品 |
| `Esc` | 暂停；手里拿着纸条时是放下纸条 |
| `R` | 死亡或暂停时从上一个检查点重来 |

## 3. 这一夜的流程

1. 在员工宿舍醒来，看桌上前任留下的纸条。
2. 去布草间，在最里面那排货架上找到档案室的备用钥匙。
3. 用钥匙进档案室，读到第六日的封楼通知（拿走时会弄出很大的响声）。
4. 回宿舍躺下，这一夜结束。

每完成一步自动存检查点，死亡后按 `R` 从检查点重来。

## 4. 规则（为什么会暴露）

- **视线**：夜班护士只在真的看得见你时才知道你在哪。准星外的圆环是她的察觉程度，填满即被发现。蹲下更难被看见，开手电更容易。
- **听觉**：声音穿墙、穿关着的门会大幅衰减，沿走廊拐弯也会衰减。隔着墙正常走路听不见，奔跑听得见。
- **开枪**：她开枪前一定先站定、喊"站住。别动。"、双手举枪瞄准约 1.4 秒（没有瞄准线，看她的姿势、听上膛声）。这段时间里任何声音都不会打断她，但只要你躲到拐角或门后让她看不见，这一枪就落空。中一枪掉一半血。
- **追踪**：看不见你之后，她只去最后看见或听见你的位置，在那附近按远近查两三个躲藏点，然后放弃，回去巡逻。
- **躲藏**：钻进衣柜或木箱要一两秒，门（盖）合上之前你仍然看得见；她亲眼看见你躲进去会直接来开门，只是听到动静时，才会查附近的躲藏点。
- **看纸条**：纸条是拿在手里看的，时间不会停，夜班护士照常巡逻。
- **008 房**：正常走过会惊动里面的东西，撞门声会把夜班护士引过来。蹲着走不会。
- **声音提示**：心跳声说明她离你近（隔墙也算）或者正在注意你；出现急促的喘息声说明你已经被盯上了。

## 5. 目录

```text
Assets/
├─ Editor/
│  ├─ NightSliceBuilder.cs       # 生成整个场景：墙体门窗、摆放道具、灯光、玩家、夜班护士、烘焙 NavMesh
│  ├─ SliceKit.cs                # 以米为 UV 单位的盒体网格、PBR 材质、按包围盒摆放道具
│  ├─ RocketboxImportSettings.cs # Rocketbox 人物的导入规则
│  └─ ThirdPartyImportCheck.cs   # 第三方人物、动画、道具的导入检查
├─ Scripts/
│  ├─ Core/   GameManager（目标、字幕、检查点、结算） GameInput  SoundEmitter  GameAudio（全部音效）
│  ├─ Player/ FirstPersonController  PlayerInteractor  IInteractable
│  ├─ AI/     InspectorAI（状态机） Hearing（声音遮挡） AimRig（举枪）
│  ├─ World/  DoorInteractable  HidingSpot  NoteInteractable  PickupInteractable  BedInteractable
│  │          NoiseReactiveDoor（008）  SoundBlocker  NavMeshDataLoader  FlickerLight  SceneAtmosphere
│  ├─ UI/     GameHUD（全部用代码搭建）
│  └─ Dev/    DevAutoTest（游戏内自测）
├─ Art/NightSlice/               # 生成的材质、网格、NavMesh、后处理配置、动画控制器
└─ ThirdParty/                   # 第三方素材（本体不进 git）
Tools/
├─ run_selftest.ps1              # 重建场景 + 打包 + 自测
├─ ThirdPartyAssets/             # 素材清单与恢复脚本
└─ LegacyPrototype/              # 上一版原型的流程代码和场景，仅留作参考，不参与编译
```

## 6. 自测

```powershell
powershell -File Tools\run_selftest.ps1
```

会重新生成场景、打包，再让游戏自己跑一遍：NavMesh 是否加载、巡逻、隔墙听觉、008 房、被发现到开枪、瞄准不被打断、断视线躲枪、搜索后放弃、躲藏点检查、死亡重开、宿舍内是否安全、准星提示、整条目标线。结果写在 `Temp/SelfTest/autotest.txt`，同时存一组截图。测试窗口在屏幕外运行，静音，不接收键鼠输入。

## 7. 已知不足

- 音效已全部换成真实录音，但选用和音量是按文件名、时长和波形数据定的，没有人耳听过，哪条不合适直接换 `GameAudio` 上对应的槽位即可。没有人声，夜班护士的喊话只有字幕。
- 只有夜班护士一个敌人；感染者、白天任务、另外两层楼、多结局都还没做。
- 夜班护士只有巡逻、张望、查看、举枪、开枪这几个动作；试门把手用的还是原来男性角色的动作，手里的枪没有收起来。
- 另外两层楼、白天和感染者要用的模型、动作、音效已经下载备好（见 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)），还没有接进游戏。
