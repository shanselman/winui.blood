# Calling Windows from Blood

Windows has three kinds of API. All three work from Blood without C.

| Kind | Looks like | How you call it |
|---|---|---|
| Plain functions (Win32) | `GetTickCount64` | Declare the function and call it |
| COM | `IShellLinkW` | Get an object, then call methods through its table |
| WinRT | `Windows.Globalization.Calendar` | The same as COM, with types generated for you |

Prefer them in that order when more than one does the job. Plain functions are the simplest, and Blood checks the most.

## Plain functions

Declare each function in an `extern service`, and list its name in `package.blood`:

```blood
extern service Windows {
    fn uptime() -> u64 = "GetTickCount64"
}

pub fn main() needs { std.sys.Stdio } {
    provide { Windows } { std.sys.Stdio.eprintln("${Windows.uptime()} ms") }
}
```

```blood
ffi: Ffi { symbols: ["GetTickCount64"] }
```

`provide { Windows }` is Blood's way of saying "this block may call these functions". Functions that use them say `needs { Windows }`.

If the function isn't in `kernel32`, add its library too: `windows: Link { libs: ["user32"] }`. Its page on [Microsoft Learn](https://learn.microsoft.com/windows/win32/api/) names the library at the bottom.

**Match C types by size:**

| C | Blood |
|---|---|
| `DWORD`, `UINT` | `u32` |
| `int`, `BOOL`, `HRESULT` | `i32` |
| `HANDLE`, `HWND`, any pointer you don't look inside | `u64` |
| `DWORD *` that receives a value | `mut x: u32` |
| `LPCWSTR`, text going in | `@ptr text: [u16]`, ending in a zero |
| `LPWSTR` buffer, text coming out | `@ptr mut text: [u16]` |

Windows uses UTF-16 text and Blood uses UTF-8, so convert with `std.utf16`. [hello-win32](../samples/hello-win32/src/main.blood) does it in both directions, and shows how to report `GetLastError`.

## COM

A plain function lives at an address that Windows looks up by name. A COM *method* belongs to an object, and you find it through a table:

```text
object ──► ┌───────────────┐      ┌─► table: 0 QueryInterface
           │ table address ├──────┘          1 AddRef
           │ private data  │                 2 Release
           └───────────────┘                 3 the first method of its own
                                             4 the next one …
```

So a method call is: read the table's address from the object, read entry *n*, and call it with the object as the first argument. In Blood:

```blood
extern service Ole {
    @indirect fn set_text(fp: u64, this: u64, @ptr text: [u16]) -> i32
}

winrt.check(Ole.set_text(winrt.method(link, 20)?, link, winrt.wide("C:\\app.exe")))?
```

`@indirect` means "call whatever address I pass first". Add `"@indirect"` to `symbols` to allow it. `winrt.method` does the two reads, and `winrt.check` turns a failed result into a Blood failure.

**Blood can't check that the address or the number is right.** A wrong one crashes the program or, worse, calls a different method. That's why these calls need `std.Unsafe`, and why this repo generates them where it can.

### The three rules of COM

**1. An object can have several interfaces, each with its own table.** Never use one interface's methods on another. Ask for the interface you want with `winrt.query(object, id)`, which fails cleanly if the object doesn't have it.

**2. You release what you're given.** Each object counts its users. When a call gives you an object, that's one count, and you give it back with `release`. Put `defer x.release()` on the next line and it happens however the function ends. Forgetting leaks memory. Doing it twice can crash.

**3. Start COM first.** Call `winrt.init(.Multi)` once per thread, or `.Single` on a thread that shows windows. `winui.run` does this for you.

[hello-com](../samples/hello-com/src/main.blood) uses an interface declared by hand.

## WinRT

WinRT is COM with descriptions that programs can read. `tools/winmd` turns those into Blood types, so you write this:

```blood
let day = Calendar.new()?
defer day.release()
day.set_to_now()?
let name = day.day_of_week_as_full_string()?
```

Each generated type is one reference to an object. The generator gets the interface IDs, table positions and argument types from Windows' own metadata.

| In Windows' documentation | In Blood |
|---|---|
| `new Calendar()` | `Calendar.new()?` |
| `calendar.Day` | `calendar.day()?` |
| `calendar.Day = 3` | `calendar.set_day(3)?` |
| `Uri.EscapeComponent(text)` | `Uri.escape_component(text)?` |
| `button.Click += handler` | `button.on_click(handler)?` |
| `(Button)thing` | `Button.cast(thing)?` |
| `DayOfWeek.Friday` | `DayOfWeek.Friday` |

`cast` gives you a second reference and leaves the first alone. `take` does the same but also releases the original, which suits a value you just got: `Button.take(page.find_name("Save")?)?`.

**Mistakes that used to crash are now compile errors.** The app this came from had two bugs like that: a method called on the wrong interface, and a guessed number for a theme. With generated types, both are refused:

```text
[check] rejected dot_call: append (winui_controls.fill)
152 |         collection.append(text)?

[check] rejected type_mismatch: expected another type, found `u64`
196 |             a.page.set_requested_theme(2)?
```

**Still up to you:** releasing objects. The compiler won't notice if you forget.

To use a class that isn't generated yet, see [adding Windows types](sharing-code.md#adding-windows-types).

## Errors

Every COM and WinRT call can fail. Here that's a `winrt.Failed`, which you pass on with `?` or handle with `catch`. `f.message()` gives Windows' own words:

```text
The parameter is incorrect. (0x80070057)
```

Search for the number if the words don't help. Two common ones: `0x80004002` means the object doesn't have that interface, and `0x80040154` means the class isn't registered, often because its runtime isn't installed.

## Letting Windows call you

Events work the other way round: Windows calls your function. Three pieces make that work.

**1. A function Windows can call.** `@c_fn` gives it a name and C's calling rules. It has to open its own access, because no Blood code called it:

```blood
@c_fn("hello_clicked")
pub fn clicked(app: u64, sender: u64, args: u64) {
    provide { std.Unsafe } { provide { winui.WinUI } { … } }
}
```

**2. Its address.** `@c_symbol` with the same name gets it. The compiler checks that the two signatures match:

```blood
extern service Callbacks {
    @c_symbol("hello_clicked") fn clicked() -> std.ffi.CFn<fn(u64, u64, u64) -> ()>
}
```

**3. An object that holds it.** WinRT wants a COM object, not an address. `RoutedEventHandler.new(Callbacks.clicked(), app)` makes one. [delegate.blood](../winrt/src/delegate.blood) builds it by hand: a block of memory with a table inside, filled with addresses from `@c_symbol`. The same method lets Blood implement any COM interface.

`@c_symbol` isn't in Blood's FFI guide yet. [#347, "Support zero-C runtime-loaded C-plugin / GDExtension bindings"](https://github.com/anomalyco/blood/issues/347) asks for it to be documented and for confirmation that filling tables this way is supported. It works here in ordinary programs. We haven't tried it in a DLL.
