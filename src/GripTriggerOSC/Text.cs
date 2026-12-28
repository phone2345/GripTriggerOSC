using System.Runtime.InteropServices;

namespace GripTriggerOSC;

enum Language { English, TraditionalChinese, SimplifiedChinese, Japanese, Korean }

/// <summary>
/// Every message shown to the user, in the system language or English.
/// All languages are arguments of the same call, so a missing translation does not compile.
/// </summary>
static class Text
{
    public static Language Language { get; internal set; } = DetectLanguage();

    public static string Usage => Pick(
        """
        Usage: GripTriggerOSC [option]
          (no option)     Normal run; shows presses and releases
          --background    Shows no window; writes messages to log.txt
          --simulate      Presses the four buttons in turn, without SteamVR
          --uninstall     Removes the program from SteamVR
        """,
        """
        用法：GripTriggerOSC [選項]
          （無選項）      一般執行，顯示按下與放開
          --background    不顯示視窗，訊息寫到 log.txt
          --simulate      不需 SteamVR，四個按鍵輪流按下
          --uninstall     從 SteamVR 移除
        """,
        """
        用法：GripTriggerOSC [选项]
          （无选项）      正常运行，显示按下与松开
          --background    不显示窗口，消息写入 log.txt
          --simulate      无需 SteamVR，四个按键轮流按下
          --uninstall     从 SteamVR 移除
        """,
        """
        使い方：GripTriggerOSC [オプション]
          （なし）        通常実行。押した・離した状態を表示
          --background    ウィンドウを表示せず、メッセージを log.txt に書き込む
          --simulate      SteamVR なしで 4 つのボタンを順番に押す
          --uninstall     SteamVR から削除
        """,
        """
        사용법: GripTriggerOSC [옵션]
          (없음)          일반 실행. 누름과 뗌을 표시
          --background    창을 표시하지 않고 메시지를 log.txt에 기록
          --simulate      SteamVR 없이 버튼 4개를 차례로 누름
          --uninstall     SteamVR에서 제거
        """);

    public static string PressAnyKey => Pick(
        "Press any key to close...",
        "按任意鍵關閉…",
        "按任意键关闭…",
        "何かキーを押すと閉じます…",
        "아무 키나 누르면 닫힙니다…");

    public static string Error(object details) => Pick(
        $"Error: {details}",
        $"發生錯誤：{details}",
        $"发生错误：{details}",
        $"エラーが発生しました：{details}",
        $"오류가 발생했습니다: {details}");

    public static string Button(int button) => button switch
    {
        0 => Pick("Left trigger", "左扳機", "左扳机键", "左トリガー", "왼쪽 트리거"),
        1 => Pick("Left grip", "左抓握", "左握持键", "左グリップ", "왼쪽 그립"),
        2 => Pick("Right trigger", "右扳機", "右扳机键", "右トリガー", "오른쪽 트리거"),
        _ => Pick("Right grip", "右抓握", "右握持键", "右グリップ", "오른쪽 그립"),
    };

    public static string ButtonChanged(int button, bool pressed) => Button(button) + " " + (pressed
        ? Pick("pressed", "按下", "按下", "押した", "누름")
        : Pick("released", "放開", "松开", "離した", "뗌"));

    // Starting and stopping

    public static string AlreadyRunning => Pick(
        "GripTriggerOSC is already running, possibly in the background after starting with SteamVR.",
        "GripTriggerOSC 已在執行中（可能是隨 SteamVR 啟動的背景版本）。",
        "GripTriggerOSC 已在运行（可能是随 SteamVR 启动的后台版本）。",
        "GripTriggerOSC はすでに実行中です（SteamVR と一緒にバックグラウンドで起動している可能性があります）。",
        "GripTriggerOSC가 이미 실행 중입니다(SteamVR과 함께 백그라운드에서 시작되었을 수 있습니다).");

    public static string HowToAdjust => Pick(
        "To adjust how hard you have to press, go to SteamVR Settings → Controllers → Manage Controller Bindings.",
        "要調整力道，請到 SteamVR 設定 → 控制器 → 管理控制器配置。",
        "要调整力度，请前往 SteamVR 设置 → 控制器 → 管理控制器绑定。",
        "押す強さを調整するには、SteamVR の設定 → コントローラ → コントローラのバインドを管理 を開いてください。",
        "누르는 힘을 조정하려면 SteamVR 설정 → 컨트롤러 → 컨트롤러 바인딩 관리로 이동하세요.");

    public static string OtherDidNotExit => Pick(
        "The running GripTriggerOSC did not exit. Close it yourself and try again.",
        "執行中的 GripTriggerOSC 沒有結束，請手動關閉後再試一次。",
        "正在运行的 GripTriggerOSC 没有退出，请手动关闭后重试。",
        "実行中の GripTriggerOSC が終了しませんでした。手動で終了してから、もう一度お試しください。",
        "실행 중인 GripTriggerOSC가 종료되지 않았습니다. 직접 종료한 뒤 다시 시도하세요.");

    public static string CannotReceiveStop(string details) => Pick(
        $"Cannot receive requests to exit: {details}",
        $"無法接收結束要求：{details}",
        $"无法接收退出请求：{details}",
        $"終了要求を受信できません：{details}",
        $"종료 요청을 받을 수 없습니다: {details}");

    public static string Simulating => Pick(
        "Simulation: the four buttons are pressed in turn. Press Q to quit.",
        "模擬模式：四個按鍵輪流按下。按 Q 結束。",
        "模拟模式：四个按键轮流按下。按 Q 退出。",
        "シミュレーション：4 つのボタンを順番に押します。Q で終了します。",
        "시뮬레이션: 버튼 4개를 차례로 누릅니다. Q를 누르면 종료합니다.");

    // Installation

    public static string Installed(string folder) => Pick(
        $"Installed to {folder}",
        $"已安裝到 {folder}",
        $"已安装到 {folder}",
        $"{folder} にインストールしました",
        $"{folder}에 설치했습니다");

    public static string DevelopmentBuild => Pick(
        "This is a development build. Use the single executable made by build.ps1 or build.sh instead.",
        "這是開發用的組建，請改用 build.ps1 或 build.sh 產生的單一執行檔。",
        "这是开发版本，请改用 build.ps1 或 build.sh 生成的单一可执行文件。",
        "これは開発用ビルドです。build.ps1 または build.sh で作成した単一の実行ファイルを使用してください。",
        "개발용 빌드입니다. build.ps1 또는 build.sh로 만든 단일 실행 파일을 사용하세요.");

    public static string NothingToUninstall(string folder) => Pick(
        $"No installed files were found ({folder}). There is nothing to remove.",
        $"沒有找到安裝檔案（{folder}），不需要移除。",
        $"未找到安装文件（{folder}），无需移除。",
        $"インストールされたファイルが見つかりません（{folder}）。削除するものはありません。",
        $"설치된 파일을 찾을 수 없습니다({folder}). 제거할 것이 없습니다.");

    public static string NotUninstalledYet => Pick(
        "Not removed yet. Start SteamVR, then run --uninstall again.",
        "尚未移除。請先開啟 SteamVR，再執行一次 --uninstall。",
        "尚未移除。请先启动 SteamVR，再运行一次 --uninstall。",
        "まだ削除されていません。SteamVR を起動してから、もう一度 --uninstall を実行してください。",
        "아직 제거되지 않았습니다. SteamVR을 실행한 뒤 --uninstall을 다시 실행하세요.");

    public static string Uninstalled => Pick(
        "Removed from SteamVR.",
        "已從 SteamVR 移除。",
        "已从 SteamVR 移除。",
        "SteamVR から削除しました。",
        "SteamVR에서 제거했습니다.");

    public static string MayDeleteFolder(string folder) => Pick(
        $"You can now delete this folder: {folder}",
        $"可以自行刪除資料夾：{folder}",
        $"现在可以自行删除文件夹：{folder}",
        $"次のフォルダーを削除できます：{folder}",
        $"이제 다음 폴더를 삭제해도 됩니다: {folder}");

    // SteamVR

    public static string SteamVrNotFound => Pick(
        "SteamVR was not found. Install it from Steam and start it at least once.",
        "找不到 SteamVR。請先從 Steam 安裝 SteamVR，並至少開啟過一次。",
        "找不到 SteamVR。请先从 Steam 安装 SteamVR，并至少启动过一次。",
        "SteamVR が見つかりません。Steam からインストールし、一度起動してください。",
        "SteamVR을 찾을 수 없습니다. Steam에서 설치한 뒤 한 번 이상 실행하세요.");

    public static string SteamVrTooOld => Pick(
        "This version of SteamVR is too old. Update it and try again.",
        "SteamVR 版本太舊，請更新後再試一次。",
        "SteamVR 版本太旧，请更新后重试。",
        "SteamVR のバージョンが古すぎます。更新してから、もう一度お試しください。",
        "SteamVR 버전이 너무 오래되었습니다. 업데이트한 뒤 다시 시도하세요.");

    public static string WaitingForSteamVr => Pick(
        "Waiting for SteamVR to start...",
        "等待 SteamVR 開啟…",
        "等待 SteamVR 启动…",
        "SteamVR の起動を待っています…",
        "SteamVR이 시작되기를 기다리는 중…");

    public static string Connected => Pick(
        "Connected to SteamVR.",
        "已連上 SteamVR。",
        "已连接 SteamVR。",
        "SteamVR に接続しました。",
        "SteamVR에 연결되었습니다.");

    public static string Keys => Pick(
        "Press B to open the binding page, or Q to quit.",
        "按 B 開啟綁定頁面，按 Q 結束。",
        "按 B 打开绑定页面，按 Q 退出。",
        "B でバインド画面を開き、Q で終了します。",
        "B를 누르면 바인딩 화면이 열리고, Q를 누르면 종료합니다.");

    public static string QuitKey => Pick(
        "Press Q to quit.",
        "按 Q 結束。",
        "按 Q 退出。",
        "Q で終了します。",
        "Q를 누르면 종료합니다.");

    public static string RetryingConnection(string details) => Pick(
        $"Cannot connect to SteamVR yet, still trying: {details}",
        $"暫時無法連上 SteamVR，持續重試：{details}",
        $"暂时无法连接 SteamVR，正在重试：{details}",
        $"SteamVR にまだ接続できません。再試行を続けます：{details}",
        $"아직 SteamVR에 연결할 수 없어 다시 시도하는 중입니다: {details}");

    public static string CannotConnect(string details) => Pick(
        $"Cannot connect to SteamVR: {details}",
        $"無法連上 SteamVR：{details}",
        $"无法连接 SteamVR：{details}",
        $"SteamVR に接続できません：{details}",
        $"SteamVR에 연결할 수 없습니다: {details}");

    public static string SteamVrClosed => Pick(
        "SteamVR has closed.",
        "SteamVR 已關閉。",
        "SteamVR 已关闭。",
        "SteamVR が終了しました。",
        "SteamVR이 종료되었습니다.");

    public static string Registered => Pick(
        "Registered with SteamVR.",
        "已向 SteamVR 註冊。",
        "已向 SteamVR 注册。",
        "SteamVR に登録しました。",
        "SteamVR에 등록했습니다.");

    public static string AutoLaunchEnabled => Pick(
        "Set to start with SteamVR. You can turn this off in the SteamVR settings.",
        "已設定隨 SteamVR 啟動，可在 SteamVR 設定中關閉。",
        "已设置为随 SteamVR 启动，可在 SteamVR 设置中关闭。",
        "SteamVR と一緒に起動するよう設定しました。SteamVR の設定でオフにできます。",
        "SteamVR과 함께 시작되도록 설정했습니다. SteamVR 설정에서 끌 수 있습니다.");

    /// <summary>The call is the OpenVR function name, which is the same in every language.</summary>
    public static string SteamVrCallFailed(string call, object error) => Pick(
        $"SteamVR error in {call}: {error}",
        $"SteamVR 執行 {call} 失敗：{error}",
        $"SteamVR 执行 {call} 失败：{error}",
        $"SteamVR の {call} でエラーが発生しました：{error}",
        $"SteamVR {call} 오류: {error}");

    public static string BindingPageOpened => Pick(
        "Opened the SteamVR binding page.",
        "已開啟 SteamVR 綁定頁面。",
        "已打开 SteamVR 绑定页面。",
        "SteamVR のバインド画面を開きました。",
        "SteamVR 바인딩 화면을 열었습니다.");

    public static string CannotOpenBindingPage(object error) => Pick(
        $"Cannot open the binding page: {error}",
        $"無法開啟綁定頁面：{error}",
        $"无法打开绑定页面：{error}",
        $"バインド画面を開けません：{error}",
        $"바인딩 화면을 열 수 없습니다: {error}");

    public static string NoInput => Pick(
        "A controller is connected but its buttons cannot be read. It may have no binding:",
        "控制器已連線，但讀不到按鍵，可能是目前的控制器沒有綁定：",
        "控制器已连接，但读不到按键，可能是当前控制器没有绑定：",
        "コントローラーは接続されていますが、ボタンを読み取れません。バインドがない可能性があります：",
        "컨트롤러가 연결되었지만 버튼을 읽을 수 없습니다. 바인딩이 없을 수 있습니다:");

    public static string NoInputDetails(bool left, string? type, IEnumerable<int> buttons)
    {
        var hand = left
            ? Pick("Left hand", "左手", "左手", "左手", "왼손")
            : Pick("Right hand", "右手", "右手", "右手", "오른손");
        type ??= Pick("unknown", "未知", "未知", "不明", "알 수 없음");
        var names = string.Join(", ", buttons.Select(Button));
        return Pick(
            $"{hand}: controller type {type}, cannot read {names}",
            $"{hand}：控制器類型 {type}，讀不到 {names}",
            $"{hand}：控制器类型 {type}，读不到 {names}",
            $"{hand}：コントローラーの種類 {type}、読み取れないボタン {names}",
            $"{hand}: 컨트롤러 종류 {type}, 읽을 수 없는 버튼 {names}");
    }

    public static string HowToCheckBinding => Pick(
        "Go to SteamVR Settings → Controllers → Manage Controller Bindings and check the binding of GripTriggerOSC. In a normal run you can also press B.",
        "請到 SteamVR 設定 → 控制器 → 管理控制器配置，選擇 GripTriggerOSC 檢查綁定。一般執行時也可以按 B 開啟。",
        "请前往 SteamVR 设置 → 控制器 → 管理控制器绑定，选择 GripTriggerOSC 检查绑定。正常运行时也可以按 B 打开。",
        "SteamVR の設定 → コントローラ → コントローラのバインドを管理 で GripTriggerOSC のバインドを確認してください。通常実行中は B でも開けます。",
        "SteamVR 설정 → 컨트롤러 → 컨트롤러 바인딩 관리에서 GripTriggerOSC의 바인딩을 확인하세요. 일반 실행 중에는 B를 눌러도 열 수 있습니다.");

    // OSC

    public static string ServiceConnected(string name, object endPoint) => Pick(
        $"Connected to {name} ({endPoint})",
        $"已連上 {name}（{endPoint}）",
        $"已连接 {name}（{endPoint}）",
        $"{name}（{endPoint}）に接続しました",
        $"{name}({endPoint})에 연결되었습니다");

    public static string ServiceUnsubscribed(string name) => Pick(
        $"{name} no longer subscribes",
        $"{name} 已取消訂閱",
        $"{name} 已取消订阅",
        $"{name} が受信を停止しました",
        $"{name}이(가) 수신을 중지했습니다");

    public static string ServiceOffline(string name) => Pick(
        $"{name} is offline",
        $"{name} 已離線",
        $"{name} 已离线",
        $"{name} がオフラインになりました",
        $"{name}이(가) 오프라인 상태입니다");

    public static string MdnsUnavailable(string details, object fallback) => Pick(
        $"mDNS is unavailable ({details}). Sending only to the default VRChat address {fallback}.",
        $"無法使用 mDNS（{details}），只會送到 VRChat 預設位置 {fallback}。",
        $"无法使用 mDNS（{details}），只会发送到 VRChat 默认地址 {fallback}。",
        $"mDNS を使用できません（{details}）。VRChat の既定の宛先 {fallback} にのみ送信します。",
        $"mDNS를 사용할 수 없습니다({details}). VRChat 기본 주소 {fallback}(으)로만 전송합니다.");

    static string Pick(string english, string traditionalChinese, string simplifiedChinese, string japanese, string korean) =>
        Language switch
        {
            Language.TraditionalChinese => traditionalChinese,
            Language.SimplifiedChinese => simplifiedChinese,
            Language.Japanese => japanese,
            Language.Korean => korean,
            _ => english,
        };

    // CultureInfo cannot be used, because it is always invariant when InvariantGlobalization is on.
    static Language DetectLanguage() => OperatingSystem.IsWindows()
        ? FromWindowsLanguage(GetUserDefaultUILanguage())
        : FromPosixLocale(new[] { "LC_ALL", "LC_MESSAGES", "LANG" }
            .Select(Environment.GetEnvironmentVariable).FirstOrDefault(value => !string.IsNullOrEmpty(value)));

    internal static Language FromWindowsLanguage(ushort id) => (id & 0x3FF) switch // The low 10 bits are the language without the region.
    {
        0x04 => id is 0x0404 or 0x0C04 or 0x1404 or 0x7C04 // Taiwan, Hong Kong, Macau, no region
            ? Language.TraditionalChinese : Language.SimplifiedChinese,
        0x11 => Language.Japanese,
        0x12 => Language.Korean,
        _ => Language.English,
    };

    internal static Language FromPosixLocale(string? locale)
    {
        var parts = (locale ?? "").Split('.', '@')[0].Split('_', '-');
        return parts[0].ToLowerInvariant() switch
        {
            "zh" => parts.Skip(1).Any(p => p.ToUpperInvariant() is "TW" or "HK" or "MO" or "HANT")
                ? Language.TraditionalChinese : Language.SimplifiedChinese,
            "ja" => Language.Japanese,
            "ko" => Language.Korean,
            _ => Language.English,
        };
    }

    [DllImport("kernel32.dll")]
    static extern ushort GetUserDefaultUILanguage();
}
