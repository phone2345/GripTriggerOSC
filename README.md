# GripTriggerOSC

**English** | [繁體中文](README.zh-TW.md) | [简体中文](README.zh-CN.md) | [日本語](README.ja.md) | [한국어](README.ko.md)

Detects whether the triggers and grips of SteamVR controllers are pressed, and sends every change over OSC to VRChat and other OSC programs on the same computer. Supports Windows x64 and Linux x64, and does not affect the input your game receives.

## Installation

Download from [Releases](https://github.com/phone2345/GripTriggerOSC/releases/latest). Each file is a single executable with .NET included. Nothing else has to be installed.

| Platform | File |
| --- | --- |
| Windows x64 | `GripTriggerOSC-win-x64.exe` |
| Linux x64 | `GripTriggerOSC-linux-x64` |

1. Start SteamVR.
2. Run the program:
   - Windows: run `GripTriggerOSC-win-x64.exe`. The file is not digitally signed, so Windows may show a SmartScreen warning.
   - Linux: in a terminal, run `chmod +x GripTriggerOSC-linux-x64 && ./GripTriggerOSC-linux-x64`.
3. The window reports that GripTriggerOSC is running in the background, then closes by itself. If something goes wrong, it stays open and shows the reason.

Messages follow the system language: English, Traditional Chinese, Simplified Chinese, Japanese or Korean. Any other language shows English. The texts are in `src/GripTriggerOSC.Common/languages`.

The downloaded file is a launcher. It copies the programs to a fixed folder, registers them with SteamVR, sets them to start with SteamVR, and starts the background program `GripTriggerOSC-Reader`, which reads and sends the buttons. You can then delete the downloaded file.

| Platform | Install folder |
| --- | --- |
| Windows | `%LOCALAPPDATA%\GripTriggerOSC` |
| Linux | `~/.local/share/GripTriggerOSC` |

From then on the background program starts with SteamVR. It has no window and writes its messages to `log.txt` in the install folder. It exits when SteamVR closes.

- To stop it from starting automatically, turn off GripTriggerOSC under "Choose Startup Overlay Apps" in the SteamVR settings. The program never turns it back on.
- To update, close SteamVR and run the new version once.
- If the background program is already running, the launcher only tells you so.
- Windows Firewall may ask for permission because mDNS has to receive UDP 5353. The program only handles services on the same computer.

### Debug mode

To see each press and release, turn on "GripTriggerOSC debug mode" under "Choose Startup Overlay Apps" in the SteamVR settings. It is off by default. The next time the background program starts, it shows a console window:

- Windows: press B to open the SteamVR binding page, or Q to quit. Closing the window also ends the program.
- Linux: a terminal shows the contents of `log.txt`. Closing it does not end the program.

Debug mode only changes the window, so GripTriggerOSC itself must also be on in the same list to start with SteamVR.

### Command-line options

| Option | Effect |
| --- | --- |
| (none) | Registers with SteamVR and starts the background program |
| `--extract <folder>` | Only writes the program files to a folder, without installing |
| `--uninstall` | Removes the program from SteamVR |

To test OSC without SteamVR, run `GripTriggerOSC-Reader --simulate` from the install folder. It opens a window and presses the four buttons in turn.

## Adjusting how hard you have to press

The thresholds are part of the SteamVR binding.

1. Open the binding page: SteamVR Settings → Controllers → Manage Controller Bindings, then select GripTriggerOSC. In the debug window you can also press B.
2. Edit the current binding and open the advanced settings of the trigger's or grip's "Button" mode.
3. Adjust these two values and save:
   - **Click Activation Threshold** (default 0.5): above this counts as pressed. A higher value means pressing harder.
   - **Click Deactivation Threshold** (default 0.4): below this counts as released. Keep it lower than the first value so the state does not flicker at the edge.

| Controller | Trigger | Grip |
| --- | --- | --- |
| Index (knuckles) | Travel | Squeeze force (touch is not used, so simply holding the controller does not count) |
| Oculus / Meta Touch | Travel | Travel |
| HP Reverb G2 | Travel | Travel |
| Vive, Vive Cosmos, WMR | Travel | On/off only, no threshold |

Other controllers have no default binding, but you can create one on the same page.

Names inside SteamVR follow the SteamVR language: English, Traditional Chinese, Simplified Chinese, Japanese, Korean, German, French, Spanish, Brazilian Portuguese or Russian. To add a language, add `localization_<language>.json` to `src/GripTriggerOSC/assets`, then update `localization_files` in `actions.json` and `strings` in `griptriggerosc.vrmanifest`.

## VRChat parameters

In the VRChat action menu, turn on Options → OSC → Enabled. Add only the parameters your avatar needs. All of them are of type **Bool**:

| Parameter name | Meaning |
| --- | --- |
| `CtrlInput/LeftTriggerClick` | Left trigger is pressed |
| `CtrlInput/LeftGripClick` | Left grip is pressed |
| `CtrlInput/RightTriggerClick` | Right trigger is pressed |
| `CtrlInput/RightGripClick` | Right grip is pressed |

Names are case-sensitive. For other players to see the effect, set the parameters to Synced in Expression Parameters.

If you used OSC with the avatar before adding the parameters, choose Reset Config on the OSC page of the action menu.

The program finds VRChat's OSC port automatically and falls back to `127.0.0.1:9000`. It sends the current state again after you change avatars.

## Receiving in other programs

The program looks for OSCQuery services on the same computer. To receive the buttons:

1. Advertise a `_oscjson._tcp` service over mDNS.
2. Provide `OSC_PORT` (UDP) in `/?HOST_INFO`.
3. Publish the full addresses you need in the node tree `/`, with `ACCESS` set to 2 or 3 (writable):

```
/CtrlInput/LeftTriggerClick
/CtrlInput/LeftGripClick
/CtrlInput/RightTriggerClick
/CtrlInput/RightGripClick
```

These addresses are recommended. You can also receive `/avatar/parameters/CtrlInput/...`, but VRChat sends the same parameters itself, so you cannot tell which program a message came from.

- Every change is sent to both address sets, but you receive only the addresses you publish. Publishing just the parent `/avatar` or `/CtrlInput` is not enough.
- Values are OSC booleans: the type tag is `T` or `F`, with no argument data.
- You receive the current state once when you first connect, then only changes. Everything is set to false when the program exits normally.
- The node tree is read again every 5 seconds. After 3 failures in a row the service counts as offline.
- Only programs on the same computer are supported, over IPv4.

The program also publishes its own OSCQuery service, named `GripTriggerOSC-` plus 6 characters, where the current `VALUE` of each output can be read over HTTP.

## Uninstalling

1. Remove the registration. This also works while SteamVR or the background copy is running:
   - Windows: `%LOCALAPPDATA%\GripTriggerOSC\GripTriggerOSC.exe --uninstall`
   - Linux: `~/.local/share/GripTriggerOSC/GripTriggerOSC --uninstall`
2. When you see "Removed from SteamVR", delete the install folder.

## Building

Requires the .NET 10 SDK.

- Windows: `powershell -ExecutionPolicy Bypass -File build.ps1`
- Linux: `bash build.sh`

The executables are written to `dist/win-x64` and `dist/linux-x64`. When a tag such as `v1.0.0` is pushed, GitHub Actions runs the tests, builds both platforms and creates a release.

The end-to-end test uses fake OSCQuery receivers and `--simulate` to check the actual packets. Close any other GripTriggerOSC first:

```
dist/win-x64/GripTriggerOSC.exe --extract dist/files
dotnet run --project tests/FakeReceiver -c Release -- dist/files/GripTriggerOSC-Reader.exe
```

This project uses the [MIT License](LICENSE.txt). For third-party components, see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
