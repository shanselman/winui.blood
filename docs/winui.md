# WinUI from Blood

WinUI 3 is Microsoft's current toolkit for Windows apps: the controls you see in Windows 11's own apps. These are the real controls, not lookalikes.

## WinUI, or Blood's own `ui`?

Blood has its own [`ui`](https://github.com/anomalyco/blood/tree/v0.0.28/pkg/ui) package. Try it first unless you have a reason to need WinUI.

| | WinUI, with this repo | Blood's `ui` |
|---|---|---|
| Runs on | Windows 11 | Windows, macOS, Linux and more. Its README calls Windows "experimental" |
| Looks like | Windows 11 | Its own style, drawn on the GPU |
| Controls | All of WinUI's, once you generate bindings | Its own set, including buttons, text fields, switches and lists |
| How you write it | XAML, events, objects to release | A `draw` function and an `on` function, all in Blood |
| Raw memory | Everywhere (`std.Unsafe`) | None in your code |
| Install | Copy the code in | `blood pkg add ui` |
| Users need | The Windows App Runtime | Nothing more |
| Small release build | 0.15 MB | 1.4 MB |
| Screen readers | Yes, from Windows | Yes. In our test app they could read and press the switch and button |

The last three rows come from building a small app each way on Blood 0.0.26. In the `ui` app, UI Automation (which Windows screen readers use) found a named checkbox, text and button. We didn't test either app with a screen reader itself.

**Choose WinUI** when the app should look and act like part of Windows 11, or needs a control such as `NavigationView`.

**Choose `ui`** when you want the simplest code, more than one operating system, or nothing extra to install.

Both need `VCRUNTIME140.dll`: see [shipping](shipping.md).

## The shape of an app

[hello-winui](../samples/hello-winui/src/main.blood) is the whole pattern:

```blood
pub fn main() -> u8 {
    let app = std.hot.box_new(App {})
    provide { std.Unsafe } { provide { winui.WinUI, Callbacks } {
        winui.run("Hello WinUI", Callbacks.launched(), app)
    } }
}
```

1. `winui.run` starts the Windows App Runtime and WinUI, then calls your `launched` function.
2. `launched` builds the page from XAML, connects events and shows the window.
3. Windows calls your event functions until the last window closes. Then `run` returns the exit code.

If something is missing, `run` shows a message box that says what to install.

## Where the app's state lives

Blood has no global variables, and Windows calls your event functions with nothing of yours but one number. So:

- Put your state in a box with `std.hot.box_new`. It gives you a number for it.
- Pass that number to `run` and to each event handler. Windows hands it back every time.
- Get the state back with that number.

**Take the state out while you use it:**

```blood
let .Some(a) = std.hot.try_box_take<App>(app) else { return }
…
std.hot.box_put(app, move a)
```

This solves a classic UI problem. Changing a control can raise an event *immediately*, before your change returns. That second event finds the box empty and does nothing, instead of running on half-changed state. Other toolkits need an `isUpdating` flag for this.

## XAML

Pages are XAML text inside a Blood string, read when the app runs. That has two costs: your editor treats it as plain text, and a XAML mistake appears at run time. Blood can't include a file at build time yet: see [#1547, "No way to put a file of the package into the program at build time"](https://github.com/anomalyco/blood/issues/1547).

Name a control with `x:Name="SaveButton"`, then get it with `winui.Button.take(page.find_name("SaveButton")?)?`.

## Other threads

Only the thread that made a window may touch it. To work in the background and then show the result, as [winui-controls](../samples/winui-controls/src/main.blood) does:

1. Before starting, get the window's `DispatcherQueue` and make a `DispatcherQueueHandler`.
2. Do the work on another thread, and leave the answer in a box made with `std.hot.box_new_shared`. An ordinary box belongs to one thread.
3. Call `queue.try_enqueue(handler)`. Windows runs the handler on the window's thread.

## How it works underneath

You don't need this to use the library. It's here because each step took some finding.

- **Starting the runtime.** WinUI isn't part of Windows. Packaged apps name the Windows App Runtime in a manifest. An ordinary exe has to ask for it, and most guides add a "bootstrapper" DLL. Windows 11 can do it with two built-in functions, `TryCreatePackageDependency` and `AddPackageDependency`, so this needs no DLL.
- **The Application object.** WinUI requires each app to subclass `Application`. [app.blood](../winui/src/app.blood) does that in Blood, by wrapping Windows' object in one of ours.
- **Finding newer controls.** XAML asks the application object about controls such as `InfoBar`. If it can't answer, the page fails to load. Ours passes the question to `XamlControlsXamlMetaDataProvider`, which comes with WinUI.
- **Styles.** WinUI keeps its controls' Windows 11 styles in `XamlControlsResources`, and the app has to add them. `run` does.
- **`MicaBackdrop` can't be created the simple way.** `RoActivateInstance` returns `E_NOTIMPL`, so the generator uses the class's factory instead. It does the same for every class that allows it.
- **Sharp text.** Windows needs to know that a program handles high-resolution screens. That normally goes in a manifest, which Blood can't set, so `run` calls `SetProcessDpiAwarenessContext`.
