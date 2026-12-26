# 微信小游戏导入试玩、真机预览与提审上线指南

> 当前已导出可直接导入**微信开发者工具**的原生小游戏工程目录：
> **`D:\an\CartoonSurvivor\Builds\WeChatMiniGame\minigame`**

---

## 一、没有微信 AppID 怎么立刻在微信开发者工具与手机上试玩？

1. 下载并打开官方 **微信开发者工具（稳定版）** 并用你的个人微信扫码登录。
2. 点击 **「导入项目」**：
   - **项目目录**：选择 `D:\an\CartoonSurvivor\Builds\WeChatMiniGame\minigame`
   - **AppID**：直接点击输入框右侧蓝字 **「测试号」**（微信会自动为你分配一个免费个人测试 AppID，无需注册企业/主体；若保持默认 `touristappid` 游客模式也可在模拟器内直接运行，选「测试号」后还能点击顶部 **「预览」** 生成二维码，用自己手机微信扫码真机试玩！）。
3. **连接本地后端（可选，不连也能完整单机离线游玩）**：
   - 在微信开发者工具右上角点击 **「详情」 -> 「本地设置」**，确认已勾选 **「不校验合法域名、web-view（业务域名）、TLS 版本以及 HTTPS 证书」**（导出的 `project.config.json` 已默认设为 `"urlCheck": false`）。
   - 启动本地后端：`cd D:\an\CartoonSurvivorServer && npm run dev`（监听 `http://127.0.0.1:3000`），模拟器内左上角即会显示 `云端已连`。

---

## 二、后续申请到正式微信小游戏 AppID 后，只需改哪几处？

1. **客户端 AppID（1 处）**：
   - 打开 `D:\an\CartoonSurvivor\Builds\WeChatMiniGame\minigame\project.config.json`，把 `"appid": "touristappid"` 改为你的正式 `"wx..."` AppID（或在团结引擎 `Assets/WX-WASM-SDK-V3/Editor/MiniGameConfig.asset` 中填入 `Appid` 后重新点击菜单 `CartoonSurvivor -> 4. 导出微信小游戏原生工程 (双分包Brotli)`）。
2. **客户端正式 HTTPS 后端地址（1 处，零代码改动）**：
   - 新建文本文件 `D:\an\CartoonSurvivor\Assets\_Game\Resources\server_url.txt`，写入你的正式备案 HTTPS 域名（例如 `https://api.yourdomain.com`），重新导出即可自动覆盖默认的 `http://127.0.0.1:3000`。
3. **微信公众平台后台 -> 开发管理 -> 开发设置 -> 服务器域名**：
   - 在 **`request` 合法域名** 中填入 `https://api.yourdomain.com`（微信正式版强制 HTTPS + ICP 备案）。
4. **服务端生产环境变量（`CartoonSurvivorServer/.env` 或 Docker `-e`）**：
   - `NODE_ENV=production`
   - `DEV_MOCK_LOGIN=false`
   - `WX_APP_ID=你的正式wxAppID`
   - `WX_APP_SECRET=你的正式AppSecret`（切勿提交进 Git 仓库！）
   - `JWT_SECRET=<至少32位随机密钥>`
   - `ADS_ENABLED=false`（**提审技巧**：未开通流量主前先设为 `false`，客户端会自动隐藏全部看广告按钮、避免审核员点出报错；审核通过并开通 1000 UV 流量主后，填入 `AD_UNIT_*` 并把 `ADS_ENABLED=true` 热开启，无需重提客户端包！）。

---

## 三、微信提审合规自检清单（工程已内置完成）

- [x] **主包 `< 4 MB` 硬限制**：采用官方 `wasmcode` + `data-package` 双分包 + Brotli 压缩，主包仅含轻量胶水层脚本，**无需额外部署外部 CDN** 即可直接上传微信后台提审。
- [x] **右上角微信官方胶囊菜单避让**：通过 `wx.getMenuButtonBoundingClientRect()` 动态计算右侧安全留白，主界面金币栏与局内音效/暂停按钮均自动左移避开 `··· | ⊙` 胶囊。
- [x] **48 字《健康游戏忠告》与 `适龄 12+` 标识**：已内置于主界面底部合规栏，点击 `适龄 12+` 弹出完整适龄说明。
- [x] **正式包剔除 GM 调试面板**：`WEIXINMINIGAME` Release 编译宏已 100% 剔除 GM 按钮与面板代码。
- [x] **右上角原生转发与结算战绩分享**：已接入 `wx.showShareMenu` 与结算页「炫耀战绩」`wx.shareAppMessage`。
