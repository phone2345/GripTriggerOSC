# GripTriggerOSC

[English](README.md) | [繁體中文](README.zh-TW.md) | [简体中文](README.zh-CN.md) | **日本語** | [한국어](README.ko.md)

SteamVR コントローラーのトリガーとグリップが「押されているかどうか」を検出し、状態が変わったときに OSC で VRChat と同じ PC 上の他の OSC プログラムへ送信します。Windows x64 と Linux x64 に対応し、ゲームが受け取る入力には影響しません。

## インストール

[Releases](https://github.com/phone2345/GripTriggerOSC/releases/latest) からダウンロードしてください。どちらも .NET を含む単一の実行ファイルで、他に何もインストールする必要はありません。

| プラットフォーム | ファイル |
| --- | --- |
| Windows x64 | `GripTriggerOSC-win-x64.exe` |
| Linux x64 | `GripTriggerOSC-linux-x64` |

1. SteamVR を起動します。
2. プログラムを実行します。
   - Windows：`GripTriggerOSC-win-x64.exe` を実行します。デジタル署名がないため、SmartScreen の警告が表示されることがあります。
   - Linux：ターミナルで `chmod +x GripTriggerOSC-linux-x64 && ./GripTriggerOSC-linux-x64` を実行します。
3. GripTriggerOSC がバックグラウンドで起動したことが表示され、ウィンドウは自動的に閉じます。問題がある場合は、ウィンドウが開いたまま理由が表示されます。

メッセージはシステムの言語に合わせて、英語、繁体字中国語、簡体字中国語、日本語、韓国語で表示されます。その他の言語では英語になります。言語ファイルは `src/GripTriggerOSC.Common/languages` にあります。

ダウンロードしたファイルはランチャーです。プログラムを固定フォルダーへコピーし、SteamVR に登録し、SteamVR と一緒に自動起動するよう設定してから、ボタンの読み取りと送信を行うバックグラウンドプログラム `GripTriggerOSC-Reader` を起動します。その後、ダウンロードしたファイルは削除できます。

| プラットフォーム | インストール先 |
| --- | --- |
| Windows | `%LOCALAPPDATA%\GripTriggerOSC` |
| Linux | `~/.local/share/GripTriggerOSC` |

次回からはバックグラウンドプログラムが SteamVR と一緒に起動します。ウィンドウは表示されず、メッセージはインストール先の `log.txt` に書き込まれます。SteamVR を終了するとプログラムも終了します。

- 自動起動を止める：SteamVR の設定の「スタートアップオーバーレイアプリを選択」で GripTriggerOSC をオフにします。プログラムが勝手にオンへ戻すことはありません。
- 更新する：SteamVR を終了してから、新しいバージョンを一度実行します。
- バックグラウンドプログラムがすでに動作中の場合、ランチャーは実行中であることを表示するだけです。
- Windows ファイアウォールの確認が出ることがあります。mDNS が UDP 5353 を受信するためで、処理するのは同じ PC 上のサービスだけです。

### デバッグモード

押した・離した状態を確認するには、SteamVR の設定の「スタートアップオーバーレイアプリを選択」で「GripTriggerOSC デバッグモード」をオンにします。既定ではオフです。バックグラウンドプログラムの次回起動時に、コンソールウィンドウが表示されます。

- Windows：B で SteamVR のバインド画面を開き、Q で終了します。ウィンドウを閉じてもプログラムは終了します。
- Linux：ターミナルに `log.txt` の内容を表示します。閉じてもプログラムは終了しません。

デバッグモードはウィンドウの表示だけを変えます。SteamVR と一緒に起動するには、同じ一覧の GripTriggerOSC もオンにしてください。

### 起動オプション

| オプション | 動作 |
| --- | --- |
| （なし） | SteamVR に登録し、バックグラウンドプログラムを起動 |
| `--extract <フォルダー>` | プログラムのファイルをフォルダーに書き出すだけで、インストールしない |
| `--uninstall` | SteamVR から登録を解除 |

SteamVR なしで OSC をテストするには、インストール先の `GripTriggerOSC-Reader --simulate` を実行します。ウィンドウが開き、4 つのボタンが順番に押されます。

## 押す強さの調整

しきい値は SteamVR のバインド設定で決まります。

1. バインド画面を開きます：SteamVR の設定 → コントローラ → コントローラのバインドを管理 で GripTriggerOSC を選びます。デバッグウィンドウでは B キーでも開けます。
2. 現在のバインドを編集し、トリガーまたはグリップの「ボタン」モードの詳細設定を開きます。
3. 次の 2 つの値を調整して保存します。
   - **クリック有効化のしきい値**（既定値 0.5）：これを超えると「押した」になります。大きいほど強く押す必要があります。
   - **クリック無効化のしきい値**（既定値 0.4）：これを下回ると「離した」になります。境目で状態が何度も切り替わらないよう、上の値より小さくしてください。

| コントローラー | トリガー | グリップ |
| --- | --- | --- |
| Index（knuckles） | 引いた量 | 握力（普通に持っただけで反応しないよう、タッチ検出は不使用） |
| Oculus / Meta Touch | 引いた量 | 引いた量 |
| HP Reverb G2 | 引いた量 | 引いた量 |
| Vive、Vive Cosmos、WMR | 引いた量 | オン・オフのみ。しきい値なし |

他のコントローラーには既定のバインドがありませんが、同じ画面で設定できます。

SteamVR 内の名称は SteamVR の言語に合わせて表示されます。対応言語は英語、繁体字中国語、簡体字中国語、日本語、韓国語、ドイツ語、フランス語、スペイン語、ポルトガル語（ブラジル）、ロシア語です。

## VRChat のパラメーター

VRChat のアクションメニューで Options → OSC → Enabled をオンにします。アバターには次のうち必要なものだけを追加してください。型はすべて **Bool** です。

| パラメーター名 | 意味 |
| --- | --- |
| `CtrlInput/LeftTriggerClick` | 左トリガーが押されている |
| `CtrlInput/LeftGripClick` | 左グリップが押されている |
| `CtrlInput/RightTriggerClick` | 右トリガーが押されている |
| `CtrlInput/RightGripClick` | 右グリップが押されている |

大文字と小文字は区別されます。他のプレイヤーにも見せるには、Expression Parameters で同期（Synced）に設定してください。

パラメーターを追加する前にそのアバターで OSC を使ったことがある場合は、アクションメニューの OSC で Reset Config を選んでください。

VRChat の OSC ポートは自動で検出し、見つからない場合は `127.0.0.1:9000` に送信します。アバターを変更すると、現在の状態を再送します。

## 他のプログラムで受信する

同じ PC 上の OSCQuery サービスを自動で探します。ボタンの状態を受け取るには：

1. mDNS で `_oscjson._tcp` サービスを公開します。
2. `/?HOST_INFO` で `OSC_PORT`（UDP）を返します。
3. ノードツリー `/` に必要なアドレスを完全な形で公開し、`ACCESS` を 2 または 3（書き込み可能）にします。

```
/CtrlInput/LeftTriggerClick
/CtrlInput/LeftGripClick
/CtrlInput/RightTriggerClick
/CtrlInput/RightGripClick
```

このアドレスの使用をおすすめします。`/avatar/parameters/CtrlInput/...` も受信できますが、VRChat も同じパラメーターを送信するため、送信元を区別できません。

- 状態が変わると両方のアドレスに送信しますが、届くのは公開したアドレスだけです。上位の `/avatar` や `/CtrlInput` だけを公開しても受信できません。
- 値は OSC の Bool で、型タグ `T` / `F` のみです。引数データはありません。
- 受信開始時に現在の状態が一度届き、その後は変化したときだけ届きます。プログラムが正常に終了するときは、すべて false を送信します。
- ノードツリーは 5 秒ごとに読み直し、3 回続けて失敗するとオフラインとみなします。
- 同じ PC 上のプログラムのみ、IPv4 で対応します。

本プログラムも `GripTriggerOSC-` に 6 文字を加えた名前で OSCQuery サービスを公開しており、HTTP で現在の `VALUE` を読み取れます。

## アンインストール

1. 登録を解除します（SteamVR やバックグラウンド版の動作中でも可能です）。
   - Windows：`%LOCALAPPDATA%\GripTriggerOSC\GripTriggerOSC.exe --uninstall`
   - Linux：`~/.local/share/GripTriggerOSC/GripTriggerOSC --uninstall`
2. 「SteamVR から削除しました」と表示されたら、インストール先のフォルダーを削除します。

## ビルド

.NET 10 SDK が必要です。

- Windows：`powershell -ExecutionPolicy Bypass -File build.ps1`
- Linux：`bash build.sh`

実行ファイルは `dist/win-x64` と `dist/linux-x64` に出力されます。`v1.0.0` のようなタグをプッシュすると、GitHub Actions がテストとビルドを行い、Release を自動で作成します。

エンドツーエンドテストは、偽の OSCQuery 受信側と `--simulate` を使って実際のパケットを確認します。先に他の GripTriggerOSC を終了してください。

```
dist/win-x64/GripTriggerOSC.exe --extract dist/files
dotnet run --project tests/FakeReceiver -c Release -- dist/files/GripTriggerOSC-Reader.exe
```

本プロジェクトは [MIT ライセンス](LICENSE.txt)です。第三者コンポーネントのライセンスは [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) をご覧ください。
