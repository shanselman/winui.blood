# Shipping your app

A Blood program that runs on your PC won't run on a new one. Two things are missing there:

| Missing | Who needs it | What to do |
|---|---|---|
| `VCRUNTIME140.dll` | Every Blood program | Put a copy beside your exe |
| Windows App Runtime | WinUI apps | Users install it once |

Your PC has both because Visual Studio and other apps installed them, so you won't notice until someone else tries your app.

## Put it together

```powershell
.\scripts\publish.ps1 hello-winui
```

That builds a release and creates `publish\hello-winui` with two files. Send people the folder.

```text
hello-winui.exe    154 KB
vcruntime140.dll   176 KB
```

Microsoft lets you ship that DLL with your app. The script takes it from Visual Studio, not from `C:\Windows\System32`.

## The missing DLL

Without it, Windows ends the program before any of its code runs. A console program prints nothing. Its exit code is `-1073741515`, which is `0xC0000135`, "DLL not found".

This is a known problem: [#1470, "Windows: programs need VCRUNTIME140.dll, which Windows does not come with"](https://github.com/anomalyco/blood/issues/1470). People in that thread have tested a change that builds the code into your exe instead. When Blood adopts one, you can skip this step.

## The Windows App Runtime

WinUI comes in a separate installer from Microsoft. Users need version 2.5.1 or newer. The current one is on the [downloads page](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads); choose "Installer (x64)". Your own installer can run it silently:

```powershell
WindowsAppRuntimeInstall-x64.exe --quiet
```

If it's missing, `winui.run` says so instead of failing silently:

![A message box: "This app needs Windows 11 and Windows App Runtime 2.5.1 or newer (x64)", with a link](images/no-runtime.png)

It's 125 MB, and one copy serves every app that uses it.

## Test on a clean PC

You need a Windows that has never seen Visual Studio. [Windows Sandbox](https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/) is one: a fresh Windows in a window, deleted when you close it. It needs Windows Pro, Enterprise or Education. Windows Home and Windows Server don't have it.

**By hand:** open Windows Sandbox, copy your `publish` folder, paste it onto the sandbox's desktop and run it.

**With commands:** [sandbox-mcp](https://github.com/shanselman/sandbox-mcp) runs the same sandbox from a script or an AI agent, and tells you what went wrong. It's Scott's own project, it's free, and nothing in this repo needs it. Download the ZIP from its [releases page](https://github.com/shanselman/sandbox-mcp/releases/latest), extract it, and run `.\sbx.cmd doctor` to see if your PC is ready. Below, `sbx` means that `sbx.cmd`.

Skip all this for everyday work. `blood test` and `scripts\test-samples.ps1` run on your own PC and are much faster. Use a clean PC before you give an app to someone, and whenever you change what goes in the folder.

### A program without the DLL, then with it

First, a folder holding only `hello-win32.exe`:

```text
> sbx run without-dll --console

FAIL  hello-win32.exe on a fresh Windows Sandbox (36.9s)
  why      exited with code -1073741515; Missing dependency: VC++ redistributable. Install the latest
           official Microsoft Visual C++ v14 x64 redistributable (at least as recent as the app's build
           tools), or ship its permitted runtime DLLs app-local.
```

Then the folder that `publish.ps1` made:

```text
> sbx run publish\hello-win32 --console

PASS  hello-win32.exe on a fresh Windows Sandbox (32.1s)
  deps     0 potentially missing on the clean baseline (static diagnosis)
  process  exited with code 0
```

### A WinUI app

`sbx run` always starts from a new Windows, which has no Windows App Runtime. So start a sandbox, install the runtime, then run the app:

```powershell
sbx start
sbx push WindowsAppRuntimeInstall-x64.exe
sbx exec "C:\apps\WindowsAppRuntimeInstall-x64.exe --quiet"
sbx push publish\hello-winui
sbx launch C:\apps\hello-winui\hello-winui.exe --wait 5
sbx ui set --id NameBox --value Ada
sbx ui click --id GreetButton
sbx ui wait --name "Hello, Ada!"
sbx stop
```

The last few lines type a name, click the button and check the answer:

```text
Started pid 10328, window "Hello WinUI"
setvalue: Edit "Your name" #NameBox = "Ada" {setvalue}
invoke: Button "Greet" #GreetButton {invoke}
found after 19ms: Text "Hello, Ada!" #Greeting
```

Leave out the installer lines to see what your users see without the runtime.

**Its limits:** one sandbox at a time, and the ZIP is for x64 PCs only.

*Tested with sandbox-mcp 1.2.0 on Windows 11 Pro. The sandbox was Windows 11 build 26100.*

## Not covered here

- **ARM64.** `publish.ps1` copies the x64 DLL, and we haven't tried an ARM64 build.
- **MSIX packages, signing and the Microsoft Store.** Without a signature, Windows may warn people who download your app.
- **Including the Windows App Runtime inside your app.** Microsoft supports it for other languages. We haven't tried it from Blood.
