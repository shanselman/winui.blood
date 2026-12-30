# Sharing code

Blood has no central package site. You publish a package by pushing a Git repository with a tag, and others add it with `blood pkg add github:owner/repo@v1.0.0`.

**That works for some Windows libraries, but not for COM, WinRT or WinUI ones.**

| Your library | Can others fetch it as a package? |
|---|---|
| Calls plain Windows functions | Yes. The app sets `allow_ffi: true` |
| Also has functions that Windows calls back | Yes. The app also lists each one in `allow_callbacks` |
| Reads or writes memory through a pointer | No |
| Calls COM methods, so anything WinRT or WinUI | No |

You can check this yourself: [fetched-packages.ps1](../upstream/fetched-packages.ps1) builds one of each and fetches them. On Blood 0.0.28 it prints:

```text
=== plain function
fetched: ok: check
runs:    up for 132776250 ms

=== plain callback
fetched: ok: check
runs:    Windows called back 1 time(s)

=== reading memory
fetched: [check] rejected service_wiring: `lib.read` needs `std.Unsafe` (`.Unsafe`), which an external dependency may never hold …

=== calling a COM method
fetched: [check] rejected service_wiring: `lib.release` needs `lib.Vtbl` (`.Unsafe`), which its external package was not granted …
```

All four pass when the library is a folder in your own workspace.

## Why

It's a safety rule: code you download can't use raw memory, whatever the app allows. A COM call reads an address from memory and jumps to it, so it counts. Splitting a library doesn't help either, because the part that makes the calls needs the permission wherever the callbacks live.

The rule is being discussed in [#3764, "Let the root approve `std.Unsafe` for a fetched package, and let a package keep it out of its public API"](https://github.com/anomalyco/blood/issues/3764). If that lands, `winrt` and `winui` here could become ordinary packages.

One commenter there gets around it by reading memory through C's `memcpy`, and asks whether that's all right to rely on. Nobody from the project has answered, so this repo doesn't do it.

**Use `blood check`, not `blood run`, to test a package.** `run` only looks at functions the app uses, so a refused package can seem fine until someone calls the wrong function.

## How to share COM and WinUI code

Put it in the app's own workspace. There are two ways:

**Copy it.** `scripts/new-app.ps1` does this for a new app. For an existing one, copy the `winrt` folder, and `winui` if you need windows. List them as `members` in `workspace.blood`, then add them to your app's `package.blood`:

```blood
deps: [Dep { name: "winrt", allow_ffi: true }, Dep { name: "winui", allow_ffi: true }]
ffi: Ffi { symbols: ["@indirect"] }
```

**Use a Git submodule,** and list its folders as `members`, such as `vendor/winui.blood/winrt`. The [bloodbit](https://github.com/anything-that-has-blood/bloodbit) game engine is shared this way. You can update it with Git, but `package.lock` doesn't cover it and every clone needs `git submodule update --init`.

## How a library calls your app

A library can't name your functions, so you pass it an address. That's what `Callbacks.clicked()` is in the samples. Your app declares the function and its address, and the library stores the address and calls it later. The compiler checks the signature on your side.

A Blood closure won't work here. Blood doesn't let you store one that captures anything, and Windows couldn't call it.

## Adding Windows types

`winui` covers about 40 types. To use another, add a line to `winui/bindings.txt`:

```text
Microsoft.UI.Xaml.Controls.NavigationView : SelectedItem IsPaneOpen
```

Then generate and check:

```powershell
dotnet run --project tools/winmd -- gen winui/bindings.txt winui/src/bindings.blood
blood check
```

For other WinRT classes, give your app its own `bindings.txt`, as [hello-winrt](../samples/hello-winrt/bindings.txt) does.

To find names and members:

```powershell
dotnet run --project tools/winmd -- find NavigationView
dotnet run --project tools/winmd -- dump Microsoft.UI.Xaml.Controls.NavigationView
```

If a method takes a type you haven't listed, the tool tells you which line to add. The first run downloads Microsoft's metadata packages from NuGet.

### What the generator can't do

It stops with an error for the first three. The rest need more work from you.

- Arrays, as arguments or results
- Structs that contain text, objects or GUIDs
- Events with more than two arguments, arguments that are structs or decimal numbers, or a return value
- Subclassing. `app.blood` shows how to do it by hand
- Waiting for async methods. They return an untyped object, and you'd need to generate its `IAsyncOperation` type
- Older COM interfaces and Win32 functions, which aren't in WinRT metadata

### How we know it's right

A wrong interface ID compiles and then fails at run time, so the tool can check itself. This compares the IDs it works out with every one it can read from Microsoft's own C++ headers:

```powershell
dotnet run --project tools/winmd -- test "${env:ProgramFiles(x86)}\Windows Kits\10\Include\10.0.26100.0\winrt"
```

```text
3628 of 3628 interface IDs are right.
```

Without the folder it checks seven known IDs, which works on any PC. Either way, it also checks that things on the list above are refused, because wrong bindings would compile and then misbehave.
