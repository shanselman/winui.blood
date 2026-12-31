# winui.blood

Samples, guidance and reusable code for writing Windows apps in [Blood](https://github.com/anomalyco/blood): plain Windows functions, COM, WinRT and real WinUI 3 windows, with no C files.

![A WinUI window written in Blood, with a text box, a button and the reply "Hello again, Ada! That's 2 clicks."](docs/images/hello-winui.png)

This is a sample by Scott Hanselman, not a Microsoft product. Blood is pre-alpha, so expect things here to break as it changes.

**Tested with** Blood 0.0.28, Windows 11 x64 (build 26340) and Windows App Runtime 2.7.2. Not tried: ARM64 and Windows 10.

## Try it

You need:

- Windows 11
- [Blood 0.0.28](https://github.com/anomalyco/blood) and what it needs on Windows: Visual Studio's C++ build tools, with Clang
- [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) 2.5.1 or newer, for the WinUI samples only

In PowerShell:

```powershell
git clone https://github.com/shanselman/winui.blood
cd winui.blood
blood run hello_win32.main
blood run hello_winui.main
```

| Sample | Shows how to | Run |
|---|---|---|
| [hello-win32](samples/hello-win32/src/main.blood) | Call a plain Windows function, pass text both ways and handle errors | `blood run hello_win32.main` |
| [hello-winrt](samples/hello-winrt/src/main.blood) | Use WinRT classes: objects, enums, static methods and failures | `blood run hello_winrt.main` |
| [hello-com](samples/hello-com/src/main.blood) | Use an older COM interface that you declare by hand. It creates `Notepad.lnk` in this folder | `blood run hello_com.main` |
| [hello-winui](samples/hello-winui/src/main.blood) | Open a WinUI window and handle a click | `blood run hello_winui.main` |
| [winui-controls](samples/winui-controls/src/main.blood) | Fill a list, show a dialog, change theme and work on another thread | `blood run winui_controls.main` |

**Then read a full app:** [credentialexplorer.blood](https://github.com/shanselman/credentialexplorer.blood) uses Win32, WinRT and WinUI together, and compares its size, speed and code with the C# original.

- **Run it with `--demo`.** Without that, it opens your real Windows credentials and shows their names and usernames.
- **Copy code from here, not from there.** It uses an earlier COM layer of its own that's easier to get wrong.

## Start your own app

```powershell
.\scripts\new-app.ps1 my-app D:\code\my-app
```

That makes a separate folder with a copy of `hello-winui` and the libraries it needs.

You can't add this repo with `blood pkg add`, because Blood 0.0.28 doesn't let downloaded packages use raw memory, and every COM call needs it. [Sharing code](docs/sharing-code.md) explains the rule, what you *can* publish as a package, and how to stay up to date.

## Learn how it works

1. [Calling Windows](docs/calling-windows.md): plain functions, COM and WinRT, from the ground up
2. [WinUI](docs/winui.md): windows, events, app state and threads, and when to choose Blood's own `ui` package instead
3. [Shipping your app](docs/shipping.md): the two things a clean PC is missing, and how to test for them
4. [Sharing code](docs/sharing-code.md): packages, copying, and adding more Windows types
5. [Known problems](docs/problems.md): what doesn't work in Blood 0.0.28, with workarounds

## What's in the repo

| Folder | Contents |
|---|---|
| `winrt` | COM and WinRT: IDs, errors, strings, objects and event handlers. Any program can use it |
| `winui` | Starts WinUI, plus typed bindings for about 40 WinUI types |
| `samples` | The samples above |
| `tools/winmd` | Reads Windows' metadata and writes typed Blood bindings. Needs the .NET 10 SDK or newer, and only when you add types |
| `scripts` | Start an app, publish one, and test every sample |
| `upstream` | Related Blood issues, what our testing adds, and a script that reproduces the package limit |

To run the tests:

```powershell
blood test                    # the libraries, against real Windows objects in memory
.\scripts\test-samples.ps1    # builds, runs and clicks through every sample
```

Every pull request runs `blood check` and `blood test` automatically. Run `test-samples.ps1` yourself, because it opens real windows.

## Related work

Others are using Blood on Windows too:

- [BloodCam](https://github.com/saboorsarem/BloodCam) by saboorsarem is a screen recorder with its interface, encoder and file writer in Blood. Its COM calls for screen capture are in one C file, and its notes list sound capture and Windows Graphics Capture as blocked by the lack of COM and WinRT support. The techniques here may help with both.
- [kouhe3](https://github.com/anomalyco/blood/issues/5384) is generating Blood bindings from Microsoft's Win32 metadata, which would cover thousands of functions and COM interfaces. This repo's generator reads WinRT metadata only.
- [gdblood](https://github.com/Den1zzDev/gdblood) by Den1zzDev connects Blood to the Godot engine and meets many of the same problems with tables of functions.
- Blood's own [`ui`](https://github.com/anomalyco/blood/tree/v0.0.28/pkg/ui) package draws windows on Windows, macOS and Linux.
- This code started in [credentialexplorer.blood](https://github.com/shanselman/credentialexplorer.blood), a port of the C# app [Credential Explorer](https://github.com/shanselman/CredentialExplorer).

## License

[MIT](LICENSE)
