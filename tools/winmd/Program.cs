using System.Reflection;
using System.Text.RegularExpressions;

const string usage = """
    Reads WinRT metadata and writes Blood bindings.

      gen BINDINGS OUTPUT    write typed wrappers for the types listed in a bindings file
      find TEXT              list types whose name contains TEXT
      dump TYPE...           show a type's interfaces, methods or values
      test [HEADERS]         check computed interface IDs against known ones, and against
                             Microsoft's C++ headers if you name their folder
    """;

var info = typeof(Metadata).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(a => a.Key, a => a.Value!);
try
{
    if (args is not [var verb, .. var rest]) { Console.WriteLine(usage); return 2; }
    var md = new Metadata(info["WinMetadata"].Split(';'));
    switch (verb)
    {
        case "gen" when rest is [var bindings, var output]:
            File.WriteAllText(output, new Generator(md, info["Versions"]).Run(bindings));
            return 0;
        case "find" when rest is [var text]:
            foreach (var n in md.Names.Where(n => n.Contains(text, StringComparison.OrdinalIgnoreCase)).Order()) Console.WriteLine(n);
            return 0;
        case "dump" when rest.Length > 0:
            foreach (var n in rest) Dump(md, md.Canonical(n));
            return 0;
        case "test":
            return Test(md, rest.FirstOrDefault());
        default:
            Console.WriteLine(usage);
            return 2;
    }
}
catch (UserError e) { Console.Error.WriteLine("error: " + e.Message); return 1; }

static void Dump(Metadata md, string name)
{
    if (!md.Has(name)) throw new UserError($"No type called {name}. Try: find {name.Split('.')[^1]}");
    if (md.IsEnum(name))
    {
        Console.WriteLine("enum " + name);
        foreach (var (n, v) in md.EnumValues(name)) Console.WriteLine($"  {n} = {v}");
    }
    else if (md.IsStruct(name))
    {
        Console.WriteLine("struct " + name);
        foreach (var (n, t) in md.Fields(name)) Console.WriteLine($"  {n}: {t}");
    }
    else if (md.IsInterface(name) || md.IsDelegate(name)) Methods(name, name);
    else
    {
        Console.WriteLine($"class {name} : {md.Base(name)}");
        foreach (var (i, d) in md.Interfaces(name)) Methods(i, i + (d ? "  (default)" : ""));
        foreach (var kind in new[] { "Static", "Activatable", "Composable" })
            foreach (var i in md.Factories(name, kind + "Attribute"))
                if (i == "") Console.WriteLine("  new()"); else Methods(i, $"{i}  ({kind.ToLowerInvariant()})");
    }
    void Methods(string iface, string title)
    {
        Console.WriteLine($"  {title} {md.Iid(iface)}");
        foreach (var m in md.Methods(iface)) Console.WriteLine($"    {m.Slot,3} {m}");
    }
}

static int Test(Metadata md, string? headers)
{
    // Copied from Microsoft's Windows SDK headers.
    (string Name, string Iid)[] known =
    [
        ("Windows.Foundation.Collections.IVector<String>", "98b9acc1-4b56-532e-ac73-03d5291cca90"),
        ("Windows.Foundation.Collections.IVectorView<String>", "2f13c006-a03a-5f69-b090-75a43e33423e"),
        ("Windows.Foundation.Collections.IMap<String, Object>", "1b0d3570-0877-5ec2-8a2c-3b9539506aca"),
        ("Windows.Foundation.IReference<Windows.Foundation.Point>", "84f14c22-a00a-5272-8d3d-82112e66df00"),
        ("Windows.Foundation.IReference<Windows.Foundation.DateTime>", "5541d8a7-497c-5aa4-86fc-7713adbf2a2c"),
        ("Windows.Foundation.IAsyncOperation<Windows.Storage.StorageFile>", "5e52f8ce-aced-5a42-95b4-f674dd84885e"),
        ("Windows.Foundation.TypedEventHandler<Windows.UI.ViewManagement.UISettings, Object>", "2dbdba9d-20da-519d-9078-09f835bc5bc7"),
    ];
    var bad = 0;
    var count = 0;
    void Check(string name, string want)
    {
        count++;
        var got = md.Iid(name).ToString();
        if (got == want) return;
        bad++;
        Console.WriteLine($"wrong: {name}\n  want {want}\n  got  {got}");
    }
    foreach (var (name, iid) in known) Check(md.Canonical(name), iid);

    if (headers is not null)
    {
        // struct __declspec(uuid("...")) then, on the next line, "IVector<HSTRING> : IVector_impl<...>"
        var seen = new HashSet<string>();
        foreach (var file in Directory.GetFiles(headers, "*.h"))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i + 1 < lines.Length; i++)
            {
                if (Regex.Match(lines[i], "__declspec\\(uuid\\(\"([0-9a-f-]{36})\"\\)\\)") is not { Success: true } uuid) continue;
                if (FromCpp(lines[i + 1].Split(" : ")[0].Trim()) is not { } name || !seen.Add(name)) continue;
                if (Metadata.Arguments(name).All(a => !a.Contains('.') || md.Has(a)) && md.Has(name)) Check(name, uuid.Groups[1].Value);
            }
        }
    }
    Console.WriteLine($"{count - bad} of {count} interface IDs are right.");

    // Things it can't do have to be errors. Wrong bindings would compile and then misbehave.
    (string Line, string Message)[] refused =
    [
        ("P = Windows.Foundation.AsyncOperationProgressHandler<Object, Double>", "takes a Double"),
        ("Microsoft.UI.Xaml.CreateDefaultValueCallback", "returns Object"),
        ("D = Windows.Foundation.IReference<Windows.System.Power.Thermal.PowerThermalChannelData> : Value", "holds a GUID"),
        ("Windows.Foundation.IAsyncAction : Status", "Windows.Foundation.IAsyncInfo"),
        ("Windows.Foundation.PropertyValue : CreateInt32Array", "arrays aren't supported"),
        ("Windows.Globalization.Calendar : Yaer", "no member called Yaer"),
    ];
    var bindings = Path.GetTempFileName();
    foreach (var (line, message) in refused)
    {
        File.WriteAllText(bindings, "namespace test\n" + line);
        var said = "nothing";
        try { new Generator(md, "").Run(bindings); } catch (UserError e) { said = e.Message; }
        if (said.Contains(message)) continue;
        bad++;
        Console.WriteLine($"should be refused: {line}\n  want {message}\n  got  {said}");
    }
    File.Delete(bindings);
    if (bad == 0) Console.WriteLine($"{refused.Length} unsupported bindings are refused.");
    return bad == 0 ? 0 : 1;

    // Reads the simple, un-nested generics. Others use generated C names that can't be reversed.
    static string? FromCpp(string cpp)
    {
        if (Regex.Match(cpp, @"^I(\w+)<([^<>]+)>$") is not { Success: true } m || cpp.Contains("__F")) return null;
        var parts = m.Groups[2].Value.Split(',').Select(a => a.Trim().Replace("struct ", "").Replace("enum ", "").TrimEnd('*').Replace("ABI::", "").Replace("::", "."))
            .Select(a => a switch
            {
                "HSTRING" => "String", "IInspectable" => "Object", "boolean" => "Boolean", "BYTE" => "Byte", "INT16" => "Int16", "UINT16" => "UInt16",
                "int" or "INT32" => "Int32", "UINT32" => "UInt32", "__int64" or "INT64" => "Int64", "unsigned __int64" or "UINT64" => "UInt64",
                "FLOAT" => "Single", "double" or "DOUBLE" => "Double", "GUID" => "System.Guid", _ => a.Contains('.') ? a : null
            }).ToList();
        if (parts.Contains(null)) return null;
        var g = m.Groups[1].Value;
        var full = g switch
        {
            "Reference" => "Windows.Foundation.IReference",
            "AsyncOperation" => "Windows.Foundation.IAsyncOperation",
            "TypedEventHandler" => "Windows.Foundation.TypedEventHandler",
            "EventHandler" => "Windows.Foundation.EventHandler",
            "Vector" or "VectorView" or "Iterable" or "Iterator" or "Map" or "MapView" or "KeyValuePair" or "ObservableVector" or "ObservableMap" => "Windows.Foundation.Collections.I" + g,
            _ => null
        };
        return full is null ? null : $"{full}`{parts.Count}<{string.Join(", ", parts)}>";
    }
}
