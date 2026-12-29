using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

record Method(string Interface, int Slot, string Name, ImmutableArray<string> Parameters, ImmutableArray<string> ParameterNames, string Return)
{
    public override string ToString() => $"{Name}({string.Join(", ", Parameters)}) -> {Return}";
}

/// <summary>Reads WinRT metadata. Types are named as metadata names them, such as "Windows.Foundation.Collections.IVector`1&lt;Object&gt;".</summary>
sealed class Metadata : ISignatureTypeProvider<string, object?>
{
    readonly Dictionary<string, (MetadataReader Reader, TypeDefinition Type)> types = [];
    readonly List<PEReader> open = [];

    public Metadata(IEnumerable<string> folders)
    {
        foreach (var file in folders.SelectMany(f => Directory.GetFiles(f, "*.winmd")))
        {
            var pe = new PEReader(File.OpenRead(file));
            open.Add(pe);
            // Otherwise .NET swaps in its own names, such as IReadOnlyList for IVectorView.
            var reader = pe.GetMetadataReader(MetadataReaderOptions.None);
            foreach (var h in reader.TypeDefinitions)
            {
                var t = reader.GetTypeDefinition(h);
                types.TryAdd(reader.GetString(t.Namespace) + "." + reader.GetString(t.Name), (reader, t));
            }
        }
    }

    public IEnumerable<string> Names => types.Keys;
    public bool Has(string name) => types.ContainsKey(Open(name));

    (MetadataReader R, TypeDefinition T) Find(string name) =>
        types.TryGetValue(Open(name), out var e) ? e : throw new UserError($"No type called {name}. Try: find {name.Split('.')[^1]}");

    // ── Names ───────────────────────────────────────────────────────────────────────────────

    public static string Open(string name) => name.Split('<')[0];

    public static List<string> Arguments(string name)
    {
        var res = new List<string>();
        var lt = name.IndexOf('<');
        if (lt < 0) return res;
        int depth = 0, start = lt + 1;
        for (var i = start; i < name.Length - 1; i++)
        {
            if (name[i] == '<') depth++;
            else if (name[i] == '>') depth--;
            else if (name[i] == ',' && depth == 0) { res.Add(name[start..i].Trim()); start = i + 1; }
        }
        res.Add(name[start..^1].Trim());
        return res;
    }

    /// <summary>Adds the `1 and `2 that metadata needs and people don't type.</summary>
    public string Canonical(string name)
    {
        var args = Arguments(name).Select(Canonical).ToList();
        if (args.Count == 0) return name;
        var bare = Open(name);
        if (!bare.Contains('`')) bare += "`" + args.Count;
        return $"{bare}<{string.Join(", ", args)}>";
    }

    // ── Kinds ───────────────────────────────────────────────────────────────────────────────

    public string Base(string name)
    {
        var (r, t) = Find(name);
        return t.BaseType.IsNil ? "" : Entity(r, t.BaseType);
    }
    public bool IsInterface(string name) => Find(name).T.Attributes.HasFlag(TypeAttributes.Interface);
    public bool IsDelegate(string name) => Base(name) == "System.MulticastDelegate";
    public bool IsEnum(string name) => Base(name) == "System.Enum";
    public bool IsStruct(string name) => Base(name) == "System.ValueType";
    public bool IsFlags(string name) => Attributes(name, "FlagsAttribute").Any();

    public string EnumBase(string name) => Fields(name).First(f => f.Name == "value__").Type;

    public List<(string Name, long Value)> EnumValues(string name)
    {
        var (r, t) = Find(name);
        var res = new List<(string, long)>();
        foreach (var h in t.GetFields())
        {
            var f = r.GetFieldDefinition(h);
            if (f.GetDefaultValue().IsNil) continue;
            var c = r.GetConstant(f.GetDefaultValue());
            var b = r.GetBlobReader(c.Value);
            res.Add((r.GetString(f.Name), c.TypeCode == ConstantTypeCode.UInt32 ? b.ReadUInt32() : b.ReadInt32()));
        }
        return res;
    }

    public List<(string Name, string Type)> Fields(string name)
    {
        var (r, t) = Find(name);
        return [.. t.GetFields().Select(r.GetFieldDefinition)
            .Where(f => !f.Attributes.HasFlag(FieldAttributes.Static))
            .Select(f => (r.GetString(f.Name), f.DecodeSignature(this, null)))];
    }

    // ── Interfaces ──────────────────────────────────────────────────────────────────────────

    public List<(string Name, bool Default)> Interfaces(string name)
    {
        var (r, t) = Find(name);
        return [.. t.GetInterfaceImplementations().Select(r.GetInterfaceImplementation).Select(i =>
            (Entity(r, i.Interface), i.GetCustomAttributes().Any(a => AttributeName(r, r.GetCustomAttribute(a)) == "DefaultAttribute")))];
    }

    /// <summary>The interface a pointer to this type points at.</summary>
    public string? DefaultInterface(string name) =>
        IsInterface(name) || IsDelegate(name) ? name : Interfaces(name).FirstOrDefault(i => i.Default).Name;

    /// <summary>Interface names given by [Static], [Activatable] or [Composable]. An empty name means plain activation.</summary>
    public IEnumerable<string> Factories(string name, string attribute)
    {
        var (r, _) = Find(name);
        foreach (var a in Attributes(name, attribute))
        {
            var ctor = (MemberReferenceHandle)a.Constructor;
            var first = r.GetMemberReference(ctor).DecodeMethodSignature(this, null).ParameterTypes.FirstOrDefault();
            if (first != "System.Type") { yield return ""; continue; }
            var b = r.GetBlobReader(a.Value);
            b.ReadUInt16();
            yield return b.ReadSerializedString()!.Split(',')[0];
        }
    }

    public List<Method> Methods(string name)
    {
        var (r, t) = Find(name);
        var args = Arguments(name);
        string Fill(string s)
        {
            for (var i = args.Count - 1; i >= 0; i--) s = s.Replace("!" + i, args[i]);
            return s;
        }
        var slot = IsInterface(name) ? 6 : 3;
        var res = new List<Method>();
        foreach (var h in t.GetMethods())
        {
            var m = r.GetMethodDefinition(h);
            var own = r.GetString(m.Name);
            if (own == ".ctor") continue;
            var s = m.DecodeSignature(this, null);
            var names = m.GetParameters().Select(r.GetParameter).Where(p => p.SequenceNumber > 0)
                .OrderBy(p => p.SequenceNumber).Select(p => r.GetString(p.Name)).ToImmutableArray();
            var overload = m.GetCustomAttributes().Select(r.GetCustomAttribute).Where(a => AttributeName(r, a) == "OverloadAttribute")
                .Select(a => { var b = r.GetBlobReader(a.Value); b.ReadUInt16(); return b.ReadSerializedString(); }).FirstOrDefault();
            res.Add(new(name, slot++, overload ?? own, [.. s.ParameterTypes.Select(Fill)], names, Fill(s.ReturnType)));
        }
        return res;
    }

    // ── Interface IDs ───────────────────────────────────────────────────────────────────────

    public Guid Iid(string name)
    {
        if (name.Contains('<')) return GenericIid(name);
        var (r, _) = Find(name);
        var a = Attributes(name, "GuidAttribute").Cast<CustomAttribute?>().FirstOrDefault() ?? throw new UserError($"{name} has no interface ID.");
        var b = r.GetBlobReader(a.Value);
        b.ReadUInt16();
        return new Guid(b.ReadUInt32(), b.ReadUInt16(), b.ReadUInt16(), b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte());
    }

    /// <summary>A generic interface's ID is a hash of its signature: a version 5 UUID in WinRT's own namespace.</summary>
    Guid GenericIid(string name)
    {
        byte[] ns = [0x11, 0xf4, 0x7a, 0xd5, 0x7b, 0x73, 0x42, 0xc0, 0xab, 0xae, 0x87, 0x8b, 0x1e, 0x16, 0xad, 0xee];
        var h = SHA1.HashData([.. ns, .. Encoding.UTF8.GetBytes(Signature(name))])[..16];
        h[6] = (byte)((h[6] & 0x0f) | 0x50);
        h[8] = (byte)((h[8] & 0x3f) | 0x80);
        return new Guid(h, bigEndian: true);
    }

    string Signature(string n) => n switch
    {
        "Object" => "cinterface(IInspectable)",
        "String" => "string",
        "Boolean" => "b1",
        "Char" => "c2",
        "Byte" => "u1",
        "Int16" => "i2",
        "UInt16" => "u2",
        "Int32" => "i4",
        "UInt32" => "u4",
        "Int64" => "i8",
        "UInt64" => "u8",
        "Single" => "f4",
        "Double" => "f8",
        "System.Guid" => "g16",
        _ when n.Contains('<') => $"pinterface({{{Iid(Open(n))}}};{string.Join(";", Arguments(n).Select(Signature))})",
        _ when IsInterface(n) => $"{{{Iid(n)}}}",
        _ when IsDelegate(n) => $"delegate({{{Iid(n)}}})",
        _ when IsEnum(n) => $"enum({n};{Signature(EnumBase(n))})",
        _ when IsStruct(n) => $"struct({n};{string.Join(";", Fields(n).Select(f => Signature(f.Type)))})",
        _ => $"rc({n};{Signature(DefaultInterface(n) ?? throw new UserError($"{n} has no default interface."))})"
    };

    // ── Attributes and signature decoding ───────────────────────────────────────────────────

    IEnumerable<CustomAttribute> Attributes(string name, string attribute)
    {
        var (r, t) = Find(name);
        return t.GetCustomAttributes().Select(r.GetCustomAttribute).Where(a => AttributeName(r, a) == attribute);
    }

    static string AttributeName(MetadataReader r, CustomAttribute a)
    {
        var parent = a.Constructor.Kind == HandleKind.MemberReference
            ? r.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent
            : r.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType();
        return parent.Kind == HandleKind.TypeReference
            ? r.GetString(r.GetTypeReference((TypeReferenceHandle)parent).Name)
            : r.GetString(r.GetTypeDefinition((TypeDefinitionHandle)parent).Name);
    }

    string Entity(MetadataReader r, EntityHandle h) => h.Kind switch
    {
        HandleKind.TypeReference => GetTypeFromReference(r, (TypeReferenceHandle)h, 0),
        HandleKind.TypeDefinition => GetTypeFromDefinition(r, (TypeDefinitionHandle)h, 0),
        _ => r.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(this, null)
    };

    public string GetArrayType(string e, ArrayShape s) => e + "[]";
    public string GetByReferenceType(string e) => e + "&";
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericInstantiation(string g, ImmutableArray<string> a) => $"{g}<{string.Join(", ", a)}>";
    public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object? c, int i) => "!" + i;
    public string GetModifiedType(string m, string u, bool q) => u;
    public string GetPinnedType(string e) => e;
    public string GetPointerType(string e) => e + "*";
    public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
    public string GetSZArrayType(string e) => e + "[]";
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k)
    {
        var t = r.GetTypeDefinition(h);
        return r.GetString(t.Namespace) + "." + r.GetString(t.Name);
    }
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
    {
        var t = r.GetTypeReference(h);
        return r.GetString(t.Namespace) + "." + r.GetString(t.Name);
    }
    public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) =>
        r.GetTypeSpecification(h).DecodeSignature(this, c);
}

sealed class UserError(string message) : Exception(message);
