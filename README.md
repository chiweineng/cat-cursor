# 猫咪光标（Cat Cursor）

把你的鼠标指针变成一只追着鼠标跑的小猫——或者小狐狸、小白兔。

![角色奔跑与叫声演示](docs/demo.gif)

**[下载 macOS 版（原版 Release）](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip)** · macOS 14 及以上，同时支持 Apple Silicon 与 Intel 芯片

**[下载 Windows 版（原版 Release）](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip)** · Windows 10 或 11（较新版本，测试相对较少）

[观看宣传视频](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

> 本仓库为中文汉化版本，包含 Windows 端、macOS 端界面与内置角色/台词/文档的完整简体中文适配；如需使用汉化版，请参考下方「自行编译」说明构建运行。

## macOS 安装方式

1. 下载并解压 zip 压缩包，将 **Cat Cursor** 拖入「应用程序（Applications）」文件夹。
2. 首次打开时，macOS 会拦截提示（因应用未在 Apple 开发者账号下公证，需要付费开发者账号）。
3. 前往 **系统设置 > 隐私与安全性**，向下滚动并点击 **仍要打开**。只需操作一次即可。

## Windows 安装方式

1. 下载 zip 压缩包，右键选择 **全部解压缩**。
2. 双击运行 **Cat Cursor.exe**。Windows SmartScreen 可能会弹出蓝色安全警告（因程序未购买代码签名证书），点击 **更多信息 > 仍要运行** 即可。

无需安装其他运行库或组件。应用图标会停留在任务栏右下角时间旁，按 `Ctrl + Alt + Shift + C` 可随时开启或关闭。如需卸载，从托盘图标菜单退出后直接删除文件即可。

## 关闭与隐私说明

应用不申请额外权限，也不会收集或上传任何个人数据；Windows 端仅在检查应用更新时连接固定更新源（可在 **光标设置** 中随时关闭「自动检查更新」）。在 macOS 上，可按 `Control + Option + Command + C` 或通过顶部菜单栏图标随时关闭；退出应用后即可恢复系统默认指针。

## 互动功能

![全部互动反应一览](docs/reactions.png)

点击、滚轮滚动、呼噜撒娇以及摇晕摔倒都配有轻柔音效，每种小动物还有专属叫声。可在菜单栏/托盘图标菜单中一键开关音效，或在 **光标设置** 标签页中调节音量。

此外还内置了一颗可以在屏幕上随意抛甩的毛线球（同样可在图标菜单中开启或收起）。

## 12 款内置角色

![12 款内置角色](docs/characters.png)

内置小黑、橘猫、警长猫、三花、暹罗、烟灰、小狐狸、小白兔、小棕熊、小奶狗、圣诞喵与表情贴纸共 12 款风格。

## 6 位超级英雄（目前仅限 macOS）

![雷霆爪、烈焰狐、冰霜兔、巨岩熊、暗影爪与星辰犬](docs/heroes.png)

快速移动鼠标或点击即可触发专属超能力特效：闪电、烈焰、寒冰、地震、暗影烟雾与星尘。它们位于 **样式列表** 末尾。你也可以给自定义角色自由搭配英雄披风、英雄战衣与超能力。

[观看超级英雄实机演示](https://www.youtube.com/shorts/15-0VEQwVsY)

## 打造你的专属样式

你可以自由调整毛色、花纹、眼睛、耳朵、尾巴与配饰，使用任意表情符号或上传自己的图片，也可以点击 **随机生成** 获取灵感。任务栏/程序坞和菜单栏图标会随当前角色同步变化。

![自定义外观窗口](docs/make-your-own.png)

## 自行编译

在 macOS 上执行 `./build.sh` 即可完成编译、打包 zip 并安装到 `~/Applications`（加 `--no-install` 可仅打包不安装），只需安装 Xcode 命令行工具即可，无其他第三方依赖。

| 文件 | 职责说明 |
|---|---|
| `Pose.swift` | 动作与姿态定义 |
| `Rig.swift` | 骨骼绑定与投影 |
| `Renderer.swift` | GPU 渲染管线 |
| `Follower.swift` | 鼠标追踪与互动状态机 |
| `Style.swift` | 内置角色与外观配置 |
| `Powers.swift` | 超级英雄特效系统 |

Windows 版本位于 `windows/` 目录（C# / .NET Framework 4.8，无额外 NuGet 依赖）。在 Windows 上运行 `dotnet build windows` 即可构建，GitHub Actions 也会对每次变更自动执行构建与测试。

### Windows 自动更新与签名发布

Windows 端内置基于 **RSA-3072 + SHA-256 签名清单** 的自动更新能力，固定更新源为 `https://cat.icodex.fun/updates/windows/stable.json`，支持：
- **防篡改 / 防降级 / 防重放**：客户端内嵌公钥（`windows/UpdatePublicKey.txt`），强制校验清单签名、有效期（最长 90 天）、单调递增序号、同域 HTTPS 下载地址（禁止重定向）与 EXE 的大小、SHA-256 及内置版本号；
- **断点续传与原子替换回滚**：支持 HTTP Range 206 断点续传；替换前同卷预暂存、退出时自动恢复系统指针、由临时执行器原子替换并启动新版健康检查，若新版启动异常或超时则自动原子回滚到旧版并保留全部样式配置；
- **可控提醒**：托盘菜单与「光标设置」均支持手动检查更新，普通更新支持「今日稍后提醒」，亦支持 `auto` 静默更新与 `minimumVersion` 强制更新策略。

签发新版本更新源示例（需 PowerShell 7 `pwsh`，私钥经当前用户 DPAPI 加密存放在仓库外 `%LOCALAPPDATA%\CatCursorPublishing\release-private.bin`）：

```powershell
# 1. 首次初始化签名密钥对（已有公钥时切勿随意重生成）
pwsh -File scripts/new-update-signing-key.ps1

# 2. 构建新版本（先递增 windows/CatCursor.csproj 的 <Version>）
dotnet build windows -c Release -o windows/out

# 3. 签发 stable.json、不可变版本化 EXE 与 SHA256SUMS.txt，并自动执行离线验签核验
pwsh -File scripts/publish-update.ps1 `
  -Executable "windows/out/Cat Cursor.exe" `
  -Mode prompt `
  -MinimumVersion 1.3.0 `
  -Notes "本次更新说明"
```

签发完成后，将 `dist/update-feed/` 中的 `CatCursor-<版本>-win.exe` 与 `SHA256SUMS.txt` 先上传至 `/updates/windows/`，最后原子替换 `stable.json` 即可。

在 macOS 上，自定义样式保存在 `~/Library/Application Support/Cat Cursor/styles.json`；在 Windows 上保存在 `%APPDATA%\Cat Cursor\styles.json`（两端配置格式互通）。在 macOS 上运行 `CATCURSOR_DIR=$(mktemp -d) "build/Cat Cursor.app/Contents/MacOS/CatCursor" --logictest` 可在不移动真实指针的情况下运行逻辑自测。`promo/` 目录用于生成宣传视频与展示图，`promo/sound.py` 用于合成所有音效与配乐。

灵感来源于 [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) 的 “Cat cursor” 创意，所有代码与绘制均为从零编写。
