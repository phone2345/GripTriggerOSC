# GripTriggerOSC

[English](README.md) | **繁體中文** | [简体中文](README.zh-CN.md) | [日本語](README.ja.md) | [한국어](README.ko.md)

偵測 SteamVR 控制器的扳機與抓握「是否按下」，在狀態改變時用 OSC 傳給 VRChat 和本機的其他 OSC 程式。支援 Windows x64 與 Linux x64，不會影響遊戲收到的輸入。

## 安裝

從 [Releases](https://github.com/phone2345/GripTriggerOSC/releases/latest) 下載。每個檔案都是已包含 .NET 的單一執行檔，不需要另外安裝任何東西。

| 平台 | 檔案 |
| --- | --- |
| Windows x64 | `GripTriggerOSC-win-x64.exe` |
| Linux x64 | `GripTriggerOSC-linux-x64` |

1. 開啟 SteamVR。
2. 執行程式：
   - Windows：執行 `GripTriggerOSC-win-x64.exe`。檔案沒有數位簽章，Windows 可能會顯示 SmartScreen 警告。
   - Linux：在終端機執行 `chmod +x GripTriggerOSC-linux-x64 && ./GripTriggerOSC-linux-x64`。
3. 視窗顯示 GripTriggerOSC 已在背景執行後，會自動關閉。如果發生問題，視窗會留著並顯示原因。

程式的訊息會跟著系統語言顯示，支援英文、繁體中文、簡體中文、日文與韓文，其他語言顯示英文。語系檔在 `src/GripTriggerOSC.Common/languages`。

下載的檔案是啟動器。它會把程式複製到固定資料夾、向 SteamVR 註冊、設定隨 SteamVR 啟動，再啟動負責讀取與傳送按鍵的背景程式 `GripTriggerOSC-Reader`。之後原本下載的檔案可以刪除。

| 平台 | 安裝資料夾 |
| --- | --- |
| Windows | `%LOCALAPPDATA%\GripTriggerOSC` |
| Linux | `~/.local/share/GripTriggerOSC` |

之後開啟 SteamVR 時，背景程式會自動啟動，不顯示視窗，訊息寫在安裝資料夾的 `log.txt`。SteamVR 關閉時程式也會結束。

- 不想自動啟動：在 SteamVR 設定的「選擇啟動時的內嵌介面應用程式」關閉 GripTriggerOSC。程式不會再把它改回來。
- 更新版本：先關閉 SteamVR，再執行新版一次。
- 背景程式已經在執行時，啟動器只會提示已在執行。
- Windows 防火牆若詢問是否允許連線，是因為 mDNS 需要接收 UDP 5353。程式只處理本機的服務。

### 除錯模式

想看到每次按下與放開，請在 SteamVR 設定的「選擇啟動時的內嵌介面應用程式」開啟「GripTriggerOSC 除錯模式」。預設是關閉的。背景程式下次啟動時會顯示主控台視窗：

- Windows：按 B 開啟 SteamVR 綁定頁面，按 Q 結束。關閉視窗也會結束程式。
- Linux：用終端機顯示 `log.txt` 的內容，關閉它不會結束程式。

除錯模式只影響視窗。要隨 SteamVR 啟動，同一份清單裡的 GripTriggerOSC 也必須開啟。

### 執行選項

| 選項 | 作用 |
| --- | --- |
| （無） | 向 SteamVR 註冊並啟動背景程式 |
| `--extract <資料夾>` | 只把程式檔案寫到資料夾，不安裝 |
| `--uninstall` | 從 SteamVR 移除 |

要在沒有 SteamVR 時測試 OSC，請執行安裝資料夾裡的 `GripTriggerOSC-Reader --simulate`。它會開啟視窗，讓四個按鍵輪流按下。

## 調整力道

門檻由 SteamVR 的綁定設定決定，程式裡沒有寫死。

1. 開啟綁定頁面：SteamVR 設定 → 控制器 → 管理控制器配置，選擇 GripTriggerOSC。在除錯視窗也可以直接按 B。
2. 編輯目前的配置，在扳機或抓握的「按鈕」模式開啟進階設定。
3. 調整下面兩個值並儲存：
   - **點擊啟動臨界值**（預設 0.5）：超過就算按下。數字越大，要按得越用力。
   - **點擊關閉臨界值**（預設 0.4）：低於就算放開。要比上一個值小，才不會在邊緣反覆跳動。

| 控制器 | 扳機 | 抓握 |
| --- | --- | --- |
| Index（knuckles） | 行程 | 握力（不用觸碰感應，避免正常握持就觸發） |
| Oculus / Meta Touch | 行程 | 行程 |
| HP Reverb G2 | 行程 | 行程 |
| Vive、Vive Cosmos、WMR | 行程 | 只有開關，沒有門檻可調 |

其他控制器沒有預設綁定，可以在同一個頁面自行設定。

SteamVR 裡的名稱會跟著 SteamVR 的語言顯示，支援英文、繁體中文、簡體中文、日文、韓文、德文、法文、西班牙文、葡萄牙文（巴西）與俄文，其他語言顯示英文。要新增語言，請在 `src/GripTriggerOSC/assets` 加入 `localization_<語言>.json`，並更新 `actions.json` 的 `localization_files` 與 `griptriggerosc.vrmanifest` 的 `strings`。

## VRChat 參數

在 VRChat 的動作選單開啟 Options → OSC → Enabled。角色需要的參數如下，類型都是 **Bool**，只加需要的即可：

| 參數名稱 | 意義 |
| --- | --- |
| `CtrlInput/LeftTriggerClick` | 左扳機按下 |
| `CtrlInput/LeftGripClick` | 左抓握按下 |
| `CtrlInput/RightTriggerClick` | 右扳機按下 |
| `CtrlInput/RightGripClick` | 右抓握按下 |

名稱大小寫要相同。要讓其他玩家也看到效果，參數必須在 Expression Parameters 設為同步（Synced）。

如果角色在加入參數之前已經用過 OSC，請在動作選單的 OSC 頁面選擇 Reset Config。

程式會自動找到 VRChat 的 OSC port；找不到時送到 `127.0.0.1:9000`。換角色後會自動補送目前狀態。

每次狀態改變時，除了上面的參數，也會同時送出 `/CtrlInput/...` 這一組位址（見下一節）。VRChat 用不到第二組。

## 其他程式如何訂閱

程式會尋找本機的 OSCQuery 服務。要接收按鍵，請：

1. 用 mDNS 公開 `_oscjson._tcp` 服務。
2. 在 `/?HOST_INFO` 提供 `OSC_PORT`（UDP）。
3. 在節點樹 `/` 公開需要的完整位址，`ACCESS` 設為 2 或 3（可寫入）：

```
/CtrlInput/LeftTriggerClick
/CtrlInput/LeftGripClick
/CtrlInput/RightTriggerClick
/CtrlInput/RightGripClick
```

建議使用上面這一組。另一組 `/avatar/parameters/CtrlInput/...` 也可以訂閱，但 VRChat 會把同名的參數再送出來，收到時無法分辨來源是 VRChat 還是本程式。

- 兩組會同時送出，但只會收到有公開的位址；兩組都公開就兩組都收到。只公開上層的 `/avatar` 或 `/CtrlInput` 不算訂閱。
- 值是 OSC Bool，使用 `T` / `F` 型別標籤，沒有參數資料。
- 剛訂閱時會收到一次目前狀態，之後只在改變時收到。程式正常結束前會全部送 false。
- 節點樹每 5 秒重新讀取一次，連續 3 次失敗視為離線。
- 只支援同一台電腦上的程式，使用 IPv4。

本程式也公開自己的 OSCQuery 服務，名稱是 `GripTriggerOSC-` 加 6 個字元，可以直接用 HTTP 讀取兩組輸出目前的 `VALUE`。

## 移除

1. 執行移除（SteamVR 或背景版本執行中也可以）：
   - Windows：`%LOCALAPPDATA%\GripTriggerOSC\GripTriggerOSC.exe --uninstall`
   - Linux：`~/.local/share/GripTriggerOSC/GripTriggerOSC --uninstall`
2. 看到「已從 SteamVR 移除」後，刪除安裝資料夾。

## 自行編譯

需要 .NET 10 SDK。

- Windows：`powershell -ExecutionPolicy Bypass -File build.ps1`
- Linux：`bash build.sh`

執行檔會放在 `dist/win-x64` 與 `dist/linux-x64`。

推送 `v1.0.0` 這類標籤時，GitHub Actions 會執行測試、建置兩個平台，並自動建立 Release。

端對端測試會啟動假的 OSCQuery 接收端，搭配 `--simulate` 檢查實際封包。執行前要先關閉其他 GripTriggerOSC：

```
dist/win-x64/GripTriggerOSC.exe --extract dist/files
dotnet run --project tests/FakeReceiver -c Release -- dist/files/GripTriggerOSC-Reader.exe
```

本專案採用 [MIT 授權](LICENSE.txt)。第三方元件的授權請見 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
