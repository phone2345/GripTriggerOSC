# GripTriggerOSC

[English](README.md) | [繁體中文](README.zh-TW.md) | **简体中文** | [日本語](README.ja.md) | [한국어](README.ko.md)

检测 SteamVR 控制器的扳机键与握持键“是否按下”，在状态改变时通过 OSC 发送给 VRChat 和本机的其他 OSC 程序。支持 Windows x64 与 Linux x64，不会影响游戏收到的输入。

## 安装

从 [Releases](https://github.com/phone2345/GripTriggerOSC/releases/latest) 下载。每个文件都是已包含 .NET 的单一可执行文件，无需另外安装任何东西。

| 平台 | 文件 |
| --- | --- |
| Windows x64 | `GripTriggerOSC-win-x64.exe` |
| Linux x64 | `GripTriggerOSC-linux-x64` |

1. 启动 SteamVR。
2. 运行程序：
   - Windows：运行 `GripTriggerOSC-win-x64.exe`。文件没有数字签名，Windows 可能会显示 SmartScreen 警告。
   - Linux：在终端运行 `chmod +x GripTriggerOSC-linux-x64 && ./GripTriggerOSC-linux-x64`。
3. 窗口显示 GripTriggerOSC 已在后台运行后，会自动关闭。如果发生问题，窗口会保留并显示原因。

程序的消息会跟随系统语言显示，支持英文、繁体中文、简体中文、日文与韩文，其他语言显示英文。语言文件位于 `src/GripTriggerOSC.Common/languages`。

下载的文件是启动器。它会把程序复制到固定文件夹、向 SteamVR 注册、设置为随 SteamVR 启动，再启动负责读取与发送按键的后台程序 `GripTriggerOSC-Reader`。之后可以删除下载的文件。

| 平台 | 安装文件夹 |
| --- | --- |
| Windows | `%LOCALAPPDATA%\GripTriggerOSC` |
| Linux | `~/.local/share/GripTriggerOSC` |

之后启动 SteamVR 时，后台程序会自动启动，不显示窗口，消息写入安装文件夹的 `log.txt`。SteamVR 关闭时程序也会退出。

- 不想自动启动：在 SteamVR 设置的“选择启动时的叠加界面应用”中关闭 GripTriggerOSC。程序不会再把它改回来。
- 更新版本：先关闭 SteamVR，再运行一次新版本。
- 后台程序已经在运行时，启动器只会提示已在运行。
- Windows 防火墙可能会询问是否允许连接，因为 mDNS 需要接收 UDP 5353。程序只处理本机的服务。

### 调试模式

想看到每次按下与松开，请在 SteamVR 设置的“选择启动时的叠加界面应用”中开启“GripTriggerOSC 调试模式”。默认是关闭的。后台程序下次启动时会显示控制台窗口：

- Windows：按 B 打开 SteamVR 绑定页面，按 Q 退出。关闭窗口也会结束程序。
- Linux：用终端显示 `log.txt` 的内容，关闭它不会结束程序。

调试模式只影响窗口。要随 SteamVR 启动，同一份列表中的 GripTriggerOSC 也必须开启。

### 运行选项

| 选项 | 作用 |
| --- | --- |
| （无） | 向 SteamVR 注册并启动后台程序 |
| `--extract <文件夹>` | 只把程序文件写入文件夹，不安装 |
| `--uninstall` | 从 SteamVR 移除 |

要在没有 SteamVR 时测试 OSC，请运行安装文件夹中的 `GripTriggerOSC-Reader --simulate`。它会打开窗口，让四个按键轮流按下。

## 调整力度

临界值由 SteamVR 的绑定设置决定。

1. 打开绑定页面：SteamVR 设置 → 控制器 → 管理控制器绑定，选择 GripTriggerOSC。在调试窗口中也可以直接按 B。
2. 编辑当前的绑定，在扳机键或握持键的“按钮”模式中打开高级设置。
3. 调整下面两个值并保存：
   - **点击激活临界值**（默认 0.5）：超过就算按下。数字越大，需要按得越用力。
   - **点击停用临界值**（默认 0.4）：低于就算松开。要比上一个值小，才不会在边缘反复跳动。

| 控制器 | 扳机键 | 握持键 |
| --- | --- | --- |
| Index（knuckles） | 行程 | 握力（不使用触摸感应，避免正常握持就触发） |
| Oculus / Meta Touch | 行程 | 行程 |
| HP Reverb G2 | 行程 | 行程 |
| Vive、Vive Cosmos、WMR | 行程 | 只有开关，没有临界值可调 |

其他控制器没有默认绑定，可以在同一个页面自行设置。

SteamVR 中的名称会跟随 SteamVR 的语言显示，支持英文、繁体中文、简体中文、日文、韩文、德文、法文、西班牙文、葡萄牙文（巴西）与俄文。

## VRChat 参数

在 VRChat 的动作菜单打开 Options → OSC → Enabled。模型只需添加用得到的参数，类型都是 **Bool**：

| 参数名称 | 含义 |
| --- | --- |
| `CtrlInput/LeftTriggerClick` | 左扳机键按下 |
| `CtrlInput/LeftGripClick` | 左握持键按下 |
| `CtrlInput/RightTriggerClick` | 右扳机键按下 |
| `CtrlInput/RightGripClick` | 右握持键按下 |

名称区分大小写。要让其他玩家也看到效果，参数必须在 Expression Parameters 中设为同步（Synced）。

如果模型在添加参数之前已经用过 OSC，请在动作菜单的 OSC 页面选择 Reset Config。

程序会自动找到 VRChat 的 OSC 端口；找不到时发送到 `127.0.0.1:9000`。更换模型后会自动重新发送当前状态。

## 在其他程序中接收

程序会寻找本机的 OSCQuery 服务。要接收按键，请：

1. 用 mDNS 公开 `_oscjson._tcp` 服务。
2. 在 `/?HOST_INFO` 提供 `OSC_PORT`（UDP）。
3. 在节点树 `/` 公开需要的完整地址，`ACCESS` 设为 2 或 3（可写入）：

```
/CtrlInput/LeftTriggerClick
/CtrlInput/LeftGripClick
/CtrlInput/RightTriggerClick
/CtrlInput/RightGripClick
```

建议使用上面这一组。`/avatar/parameters/CtrlInput/...` 也可以接收，但 VRChat 也会发送同名参数，无法分辨来源是 VRChat 还是本程序。

- 状态改变时两组地址都会发送，但只会收到已公开的地址。只公开上层的 `/avatar` 或 `/CtrlInput` 不算订阅。
- 值是 OSC Bool，使用 `T` / `F` 类型标签，没有参数数据。
- 刚连接时会收到一次当前状态，之后只在改变时收到。程序正常退出前会全部发送 false。
- 节点树每 5 秒重新读取一次，连续 3 次失败视为离线。
- 只支持同一台电脑上的程序，使用 IPv4。

本程序也公开自己的 OSCQuery 服务，名称是 `GripTriggerOSC-` 加 6 个字符，可以通过 HTTP 读取各输出当前的 `VALUE`。

## 移除

1. 执行移除（SteamVR 或后台版本运行时也可以）：
   - Windows：`%LOCALAPPDATA%\GripTriggerOSC\GripTriggerOSC.exe --uninstall`
   - Linux：`~/.local/share/GripTriggerOSC/GripTriggerOSC --uninstall`
2. 看到“已从 SteamVR 移除”后，删除安装文件夹。

## 自行编译

需要 .NET 10 SDK。

- Windows：`powershell -ExecutionPolicy Bypass -File build.ps1`
- Linux：`bash build.sh`

可执行文件会放在 `dist/win-x64` 与 `dist/linux-x64`。推送 `v1.0.0` 这类标签时，GitHub Actions 会运行测试、构建两个平台，并自动创建 Release。

端到端测试会启动模拟的 OSCQuery 接收端，配合 `--simulate` 检查实际数据包。运行前要先关闭其他 GripTriggerOSC：

```
dist/win-x64/GripTriggerOSC.exe --extract dist/files
dotnet run --project tests/FakeReceiver -c Release -- dist/files/GripTriggerOSC-Reader.exe
```

本项目采用 [MIT 许可证](LICENSE.txt)。第三方组件的许可证请见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
