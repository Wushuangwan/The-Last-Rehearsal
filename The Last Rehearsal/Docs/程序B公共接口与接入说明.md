# 程序 B 公共接口与七场景接入说明

更新时间：2026-12-03。对应 A0 初版；用户担任 A。本次未提交或推送 Git，尚不视为双方已经完成版本交接。

## 1. 先打开哪里

- Unity 固定使用 **2022.3.62f3c1**。
- 正式入口：`Assets/_Project/Scenes/SCN_01_StageWide.unity`。
- Build Settings 已设置为七个新内容场景。旧 `SCN_Intro / Backstage / Stage / Exit` 只作历史备份，不再测试其原来的开发按钮。
- 每个场景都包含 `Main Camera`、`BG_Background`、`GM_GameManager`、`UI_CommonCanvas`、`EventSystem`。
- 五个物件场景目前复用后台背景，不代表七张正式美术已经齐全。不要把平面背景误当成可单独交互的物件图层。

## 2. 文件边界和挂点

B 接收版本后负责 02—06；A 继续负责公共脚本、公共 UI Prefab、01/07 和构建清单。

- `Content_ProgramB_Mount/ObjectVisuals_Mount`：物件表现。
- `Content_ProgramB_Mount/Hotspots_Mount`：世界空间热点。
- `Content_ProgramB_Mount/LocalAudio_Mount`：局部 AudioSource。
- `UI_CommonCanvas/LocalUI_ProgramB_Mount`：屏幕空间物件控件。
- 公共 UI 源 Prefab：`Assets/_Project/Prefabs/UI/PFB_CommonCanvas.prefab`，由 A 编辑，B 不解包或覆盖公共组件。
- B 可在自己场景内给 LocalUI 挂点增加子对象；不需要修改 UI Prefab 的源文件。
- 不要运行“创建七场景”来重做场景。该工具会拒绝覆盖；已有场景应直接编辑。

## 3. 固定枚举

```csharp
// 七个内容场景，枚举数值 1—7。
SceneId.StageWide, Mirror, Script, Metronome, Recording, Lighting, StageClose
// 五个物件，枚举数值 0—4。
ObjectId.Mirror, Script, Metronome, Microphone, Spotlight
```

阶段 `GamePhase`：Menu、Prologue、Preparation、KeywordFailure、Replay、LoopEnd、SecondLoopPreparation、Performance、PerformanceChoice、PerformanceContinue、CurtainCall、EndingExplore、FinalText。

**05 场景必须判断 Phase**：Preparation 是旧录制，Replay 是回放，SecondLoopPreparation 是新长按，EndingExplore 是只读。不能只看场景名或周目。

## 4. B 调用接口

```csharp
// 交互开始前及拖拽/长按更新时检查，跨场景或锁输入期间返回 false。
if (!LoopState.CanUse(ObjectId.Script)) return;

// 真实旧操作成功一次，报告一次；计数不是幂等接口！
bool accepted = LoopState.RegisterOldAction(ObjectId.Script);

// 真实新操作完成；仅二周目准备、且在对应物件页接收。
// 首次成功为 true；重复/非法阶段/错页为 false，不重复发完成事件。
bool firstCompletion = LoopState.TryCompleteNewAction(ObjectId.Script);

// 读取供表现恢复用的状态。
int cumulative = LoopState.GetOldActionCount(ObjectId.Script);
int thisLoop = LoopState.GetCurrentLoopOldActionCount(ObjectId.Script);
bool completed = LoopState.IsNewActionComplete(ObjectId.Script);

// 可存储局部中途进度/表现值；仅当前页交互权限有效时可写。
// 字典按物件隔离，只接受有限 float。约定 key 后不要自行改名。
float p = LoopState.ReadNumber(ObjectId.Microphone, "hold.progress", 0f);
LoopState.TryWriteNumber(ObjectId.Microphone, "hold.progress", p);

// 请求导航；A 校验路线/门槛，执行取消输入、淡出、加载、淡入。
bool acceptedNavigation = GameManager.EnsureInstance().RequestNavigate(SceneId.Script);
```

提供 `Scripts/Examples/ObjectApiExample.cs` 作为最小可编译调用示例；**它未挂入正式场景，不是物件玩法实现**。

### 状态观察

- `LoopState.StateChanged`：刷新 UI / 表现；订阅后记得反订阅，不能在刷新函数中再次无条件写入状态。
- `LoopState.OldActionRegistered(ObjectId)`：每次被接收的旧操作。
- `LoopState.NewActionCompleted(ObjectId)`：某物件首次新操作完成。
- `GameManager.InputCancelled`：立即取消拖拽、按压、计时协程和未完成的临时反馈；**不清空已保存进度**。
- `GameManager.SceneReady(SceneId, GamePhase)`：淡入完成、场景可输入。
- `GameManager.DialogueFinished(string nodeId)`：公共字幕完成。

`OnDisable` 也必须取消当前输入并退订事件。不要依赖对象销毁前才收到鼠标松开。

### 局部数值键约定

| 物件 | 建议 key | 含义 |
| --- | --- | --- |
| 镜子 | `reflection.offset` | 二周目镜面偏移 |
| 本子 | `highlight.layers` | 可见高亮层数，0—3；不等于累计划线次数 |
| 麦克风 | `hold.progress` | 归一化中途进度，松开后允许续接 |

这些是保存通道，不会自动实现表现或修改计数。B 自己做取值范围约束，并补充其余物件使用的 key 清单。音频播放位置、拖拽中物体等瞬态不要存为跨页事实。

## 5. A 服务

```csharp
var presenter = FindObjectOfType<DialoguePresenter>();
presenter.Show("script.notice", "内心", new[] { "提示文字" }, () => { /* 段落结束 */ });
// Show 默认最后一句还需要点“继续”结束；stopAtLastLine=true 用于开场第七句自动停住。
// 单一公共字幕面板，不支持重叠段落/队列；正在播放时不要抢占。

AudioManager.Instance.PlaySfx(clip); // clip=null 时安全忽略
AudioManager.Instance.PlayMusic(musicClip);
AudioManager.Instance.StopMusic();
```

公共 AudioManager 不提供真实录音/识别。B 的节拍声、波形回放等长时间音源放本地挂点，页面离开停止；公共 SFX 是一次性音效通道。

## 6. 门槛和重置范围

- 镜子与另外四件物品一样，新操作完成后计入 `NewActionCount`；重复完成不重复计数。
- 镜子/本子/节拍器/麦克风/灯光任意三项完成，准备页允许玩家请求上场；不自动跳场景。
- 三灯数为 `ProgressLightCount = min(NewActionCount, 3)`。
- 一周目路线严格 02→03→04→05→06→07。镜子、本子暂依明确规则设三次操作；后三项的**强制导航次数暂为 0**，不擅自替策划定案。均可由 A 在 `Resources/CFG_Flow.asset` 调整。
- 新游戏/返回菜单：清所有运行状态；不是硬盘存档。
- 换二周目：保留累计旧次数和局部数值，清本周旧次数及新完成项。
- 返回物件页：保留状态，仅取消输入。
- 二周目重演：只回 Performance，不清物件进度。
- 结尾：可浏览对象页，但旧操作、新完成与局部数值写入全部拒绝。

## 7. 当前交付边界

- 已提供：七场景、公共 Canvas/挂点、路由校验、状态 API、字体/音频占位服务、开场及一周目剧情闭环、五件物品的正式交互接入和跨页恢复。
- 待完成：二周目舞台演出、谢幕和出口等 A3 剧情表现、正式美术与音频、双机和发布构建验收。现有录制与回放使用占位表现，不采集真实声音。
- 01 到 02 通过菜单/开灯/字幕推进；02 到 03 需完成镜子真实三次检查；03 到 04 需完成台词本累计三次划线。公共 UI 不含“模拟完成”按钮。
- 当前中文运行字体使用系统字体动态加载；未把 Windows 字体复制进仓库。正式跨平台发行前需补可分发中文字体及授权。
- A0 只是运行时内存状态，无存档、退出续玩功能。

## 2026-12-05 接入更新

- 当前流程配置恢复完整周目衔接（`skipFirstLoopInterlude=false`）：07 关键词消散 → 05 Replay → 07 LoopEnd 重来冻结 → 黑屏觉察 → 02 二周目准备。B 仍只读取正式周目与阶段，保留一周目记录；五选三门槛含镜子，临时二周目入口保留。
- Replay 复用协作者原版 `RecordingInteraction` 的播放／重播和逐层波形。回放从空波形开始，按 `ReplayCount` 叠加，保留 `recording.takes` 的旧痕迹；按钮播放中禁用，结束显示“重播”，三次之后仍可播放。公共剧情按配置时间离页，不把三遍播放作为门槛；离页必须取消播放。尚未绑定正式音频，暂用原版约 5 秒占位时长。

- 当前七个交互脚本保留在 `Assets/Scripts/InteractiveObjects/`，继承 `InteractiveObjectBehaviour`；保留原场景／Prefab GUID。基类负责订阅输入取消、场景准备和状态变化，派生类分别实现恢复、控件可用性和输入取消。
- 正式模式只读取 `LoopState.CurrentLoop / Phase`；原 `testSecondLoop / testReplay` 不再控制正式玩法。兼容的 `SetSecondLoop / EnterSecondLoop / EnterReplayMode` 方法只恢复正式状态。
- 旧／新操作在成功路径直接报告，UnityEvent 用于局部反馈。不要再给普通旧操作事件额外挂第二次 `RegisterOldAction`。镜子的旧绑定由 pending 标记兼容，不重复计数；麦克风新接口幂等。
- 05 的 Replay 使用专门的 `LoopState.RegisterReplay()` 与 `ReplayCount`，不混入旧操作计数；其写入受阶段、物件页、预览、转场和锁输入限制。其余普通数值仍只能在对应准备页写入。
- 二周目交互以协作者分支 `origin/feature/interactive-objects` 的 `358aea0` 为基准：镜子只拖动，节拍器默认不播放、停止后连续长按两秒，录音隐藏旧按钮并在原位置长按累计四秒，灯光隐藏旧滑块／开关并在扩大完成后锁定。台词本沿用原词条拖放成功方式。
- 灯光二周目宽度／暗度使用独立数值键，从原版 100／0.65 开始，保留一周目的位置痕迹；返回页面恢复本周表现。公共 HUD 每页先显示操作提示，再随状态更新；录音页导航使用独立排序，避免被波形面板遮挡。
- 完整数值键、操作和验证边界见 [四项接入说明与验证](四项接入说明与验证.md)。
