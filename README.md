# 都市割草大作战（CartoonSurvivor）

面向 **团结引擎（Tuanjie 2022.3 LTS）** 与 **微信小游戏 16:9 横屏** 的 2.5D 美式街头漫画风 360° 割草动作游戏。

- **配套权威后端仓库**：`CartoonSurvivorServer`（Node.js 22 + TypeScript + Fastify + SQLite）
- **微信开发者工具零 AppID 导入、真机预览与提审上线指南**：见 [WECHAT_LAUNCH_GUIDE.md](./WECHAT_LAUNCH_GUIDE.md)

---

## 核心特性

- **4 把差异化主武器 + 弹匣换弹 + 专属大招**：
  - 战术手枪（`绝命枪斗术`） / 突击步枪（3 连发，`火雨覆盖`） / 暴走机枪（80 发高射速，`弹幕风暴`） / 巴雷特重狙（高倍暴击贯穿，`天罚巨炮`），支持自动转向瞄准、空仓自动换弹与手动点按换弹。
- **5 大都市/废土关卡 × 15 波递进血量怪潮 + 3 大街区 Boss**：
  - 深夜便利店夜市街、早高峰 CBD 商业广场、霓虹天台电音节、狂沙荒野加油站、废土高速路障；第 5/10 波刷中期精英，第 4/8/12 波空投补给，搭配连环油桶与「街头合击」（`超载电爆` / `爆裂追击`）。
- **4 个 Lv.1–5 可升级局外战术技能 + 8 项联动永久天赋**：
  - 急救医疗包、电磁震撼弹、狂暴肾上腺素、防爆力场盾，均与局外永久天赋形成数值与机制联动。
- **原生微信小游戏就绪**：
  - 官方 `com.qq.weixin.minigame`（`v0.1.35`）`wasmcode` + `data-package` 双分包 Brotli 导出（主包 `< 4 MB`，零外部 CDN 依赖）；
  - 真实 `wx.login`、`wx.getStorageSync/setStorageSync`、`wx.createRewardedVideoAd`（带免广告远程审核开关兜底）、`wx.vibrateShort` 震动反馈、`wx.shareAppMessage` 战绩分享；
  - 右上角微信胶囊按钮动态避让、主界面 48 字《健康游戏忠告》+ `适龄 12+` 合规提示、正式包自动剥离 GM 调试面板。

---

## 团结引擎菜单一键构建

使用 **团结引擎 2022.3.62t20** 打开工程后，顶部菜单栏 `CartoonSurvivor` 提供 4 个自动化入口：

1. **`1. 一键生成5关配置资产与主场景`**：自动生成 5 关 × 15 波配置、武器/怪物资产与 `Assets/_Game/Scenes/Main.unity`。
2. **`2. 应用微信小游戏横屏与裁剪设置`**：锁定 16:9 横屏、`ManagedStrippingLevel.High` 与 `Il2CppCodeGeneration.OptimizeSize`。
3. **`3. 构建 WebGL 本地试玩包`**：输出浏览器直玩包至 `Builds/WebGL`。
4. **`4. 导出微信小游戏原生工程 (双分包Brotli)`**：一键导出微信开发者工具工程至 `Builds/WeChatMiniGame/minigame`（默认预置 `touristappid` 测试号配置）。
