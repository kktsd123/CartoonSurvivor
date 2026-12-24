# 都市割草大作战（CartoonSurvivor）

面向 **Unity 2022.3 LTS / 团结引擎（2D）** 与 **微信小游戏 16:9 横屏** 的 360° 都市卡通广场割草原型工程。全向走位 + 360° 无敌帧翻滚闪避、四面八方怪潮与街区 Boss、全对象池酷炫光效（VfxManager）、零资源程序化街机音效（SoundManager）、3 个都市主题广场与 4 把可进化武器、局外天赋与纯 IAA 广告变现钩子。

---

## 1. 打开工程（团结引擎 / Unity 2022.3 LTS）

1. 使用 **Unity 2022.3.48f1**（或任意 2022.3 LTS / 对应版本团结引擎）打开目录 `D:\an\CartoonSurvivor`。
2. 首次打开会解析 `Packages/manifest.json`（2D URP、UGUI 等内置包）。
3. 建议在 Game 视图将分辨率切换为 **1920x1080 (16:9 Landscape)** 以预览最佳横屏布局与安全区适配。

---

## 2. 一键生成资产并运行

打开工程后，直接点击顶部菜单栏：

1. **`CartoonSurvivor -> 1. 一键生成3关配置资产与主场景`**
   - 自动在 `Assets/_Game/Data/` 下生成：
     - 3 个都市关卡配置（`StageConfig`）：深夜便利店夜市街 / 早高峰CBD商业广场 / 霓虹天台电音节
     - 4 把都市武器配置（`WeaponConfig`）：珍珠奶茶加特林 / 碳酸汽水手雷 / 暴走霓虹滑板 / 共享充电宝落雷
     - 7 种都市小怪 + 3 个街区 Boss 配置（`EnemyConfig`）
     - 总目录 `Assets/_Game/Data/GameCatalog.asset`
   - 自动创建并保存主场景 `Assets/_Game/Scenes/Main.unity`（已挂载 `GameBootstrap` 并绑定 `GameCatalog.asset`），同时加入 Build Settings。
2. **`CartoonSurvivor -> 2. 应用微信小游戏横屏与裁剪设置`**
   - 一键配置横屏锁定（`LandscapeLeft/Right`）、WebGL 16:9 分辨率、高强度代码裁剪（`ManagedStrippingLevel.High`）与 WASM/Brotli 导出设置。
3. **`CartoonSurvivor -> 3. 构建 WebGL 本地试玩包`**
   - 自动构建无压缩 WebGL 预览包到 `Builds/WebGL`（便于本地静态 HTTP 试玩），并在结束后自动恢复微信小游戏 Brotli 压缩配置。
4. 直接点击 **Play** 即可游玩（即使跳过菜单 1，在空场景中给任意物体挂载 `GameBootstrap` 运行也会自动生成内存配置与全部运行时对象）。

---

## 3. 操作说明

| 平台 | 360° 全向移动 | 360° 闪避翻滚（0.3s 无敌帧） | 主动大招 / 组合大招 | 自动攻击与音效 |
| --- | --- | --- | --- | --- |
| **PC 键盘** | `W` / `A` / `S` / `D` 或方向键 | `Space` 或 `Left Shift` | `E` / `Q` / `R` 释放充能大招 | 自动 360° 索敌开火；右上角可切换 `音效: 开/关` |
| **触屏 / 鼠标** | 左下角 360° 虚拟摇杆拖动 | 右下角 `[闪避 DASH]` 按钮 | 右下角金色 `[大招 E]` 按钮 | 自动 360° 索敌开火；右上角可切换 `音效: 开/关` |

- **组合大招系统**：击杀怪物与随时间自动充能（开局自带 50% 能量）。仅装备主武器时释放基础大招「霓虹冲击波」；解锁不同副武器后自动升级为专属**组合大招**（汽水弹幕狂欢 / 烈焰风暴环 / 城市天雷矩阵 / 3 武器终极「都市终极狂潮」）。

- **局内体验**：屏幕左上显示血条、等级经验与已装备武器；顶部居中显示关卡倒计时与 Boss 血条；击杀精英怪掉落幸运盲盒触发三选一，升级弹窗提供「看广告刷新」「看广告全都要」两个 IAA 入口。
- **结算与局外**：战败支持「看广告复活」，结算支持「看广告双倍金币」，主界面可升级 4 项永久天赋（改装扳手 / 加厚卫衣 / 潮牌跑鞋 / 加班补贴）。

---

## 4. 替换卡通正式美术资源

当前原型使用 `ProceduralArt` 动态绘制带粗黑描边的 Q 版几何占位图，零美术依赖即可跑通玩法。替换正式美术时无需修改战斗逻辑：

- **敌人与 Boss 贴图**：打开 `Assets/_Game/Data/Enemies/*.asset`，将正式卡通 `Sprite` 拖入 **`Custom Sprite`** 字段即可自动替换占位图形（`Visual Scale` 可微调缩放）。
- **武器弹体贴图**：打开 `Assets/_Game/Data/Weapons/*.asset`，将子弹/手雷/滑板贴图拖入 **`Projectile Sprite`** 字段。
- **关卡城市配色**：打开 `Assets/_Game/Data/Stages/*.asset`，调整 `Sky Top Color`、`Skyline Color`、`Shop Accent Color`、`Road Color` 即可切换三层视差街景主题色。

---

## 5. 微信小游戏导出与 IAA SDK 接入

1. **安装官方转换插件**：在 Unity / 团结引擎中导入微信小游戏转换插件（`minigame-unity-webgl-transform`）。
2. **执行横屏设置菜单**：运行 `CartoonSurvivor -> 2. 应用微信小游戏横屏与裁剪设置`。
3. **开启平台宏**：在 `Project Settings -> Player -> WebGL -> Scripting Define Symbols` 添加 `WEIXINMINIGAME`。
4. **接入激励视频与云存档**：
   - 打开 `Assets/_Game/Scripts/Platform/PlatformServices.cs`。
   - 当前默认使用 `MockAdService`（编辑器内立即回调成功，便于无广告环境测试完整 IAA 闭环）与 `JsonFileSaveStorage`。
   - 取消 `#if WEIXINMINIGAME` 分支注释并接入微信 `WX.CreateRewardedVideoAd`（绑定 `IAdService.ShowRewardedAd`）与 `WX.StorageSetStringSync / WX.StorageGetStringSync`（绑定 `ISaveStorage`）。
   - 已内置 4 个核心广告位 ID：`levelup_refresh`、`levelup_take_all`、`ad_revive`、`ad_double_gold`。
5. **配置 `game.json`**：参考 `WeChatConfig/game.json.template`，确认导出后的微信小游戏根目录 `game.json` 中 `"deviceOrientation": "landscape"` 已生效。
6. **字体与包体优化提示**：
   - 工程内置免费可商用（SIL OFL）卡通中文字体 `Assets/_Game/Resources/Fonts/CartoonCN.ttf`，由 UI 与伤害飘字优先通过 `Resources.Load<Font>("Fonts/CartoonCN")` 加载（并回退到 `LegacyRuntime.ttf` / `Arial.ttf`），避免引入 TextMeshPro 20MB+ 静态 CJK 图集膨胀。
   - 导出微信小游戏时（团结引擎原生支持 `BuildTarget.WeixinMiniGame`），可进一步改用微信小游戏内置的 `WX.GetWXFont` 接口加载系统字体以继续压缩首包体积；后续高分辨率贴图与音频可按 `WeChatConfig/game.json.template` 中的 `subpackages` 划分关卡分包。
