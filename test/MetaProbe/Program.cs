// 元工具：**离线**读一个程序集里的类型与字段清单（含 private），不打活进程、不加载程序集、不解析依赖。
//
// 为什么要有它（与 FieldProbe 的分工）：钉私有字段名有两条路，各证一半。
//   FieldProbe 走活进程的托管堆——证的是"这一刻它装着什么"，但要挂起目标、位数还得对上，
//     而且 DevExpress 那种"只在用户点开后才存在的对象"根本枚举不到。
//   MetaProbe 走程序集元数据（PEReader 直读 TypeDef＋FieldDef）——零打扰，而且能把
//     .NET Framework 那份与 modern .NET 那份**并排读**，两档字段名差异（newRecord/_newRecord 那一类）一眼出来。
//   ⚠ 元数据只证明"字段在、叫什么"，不证明"这一刻它装着什么"：靶上 `_listViewItems` 字段在而值为空
//     就是这条路看不出来的那一半。所以钉完名字仍要靠 `fields` 命中回显与靶实测收尾。
//
// 用法: MetaProbe <程序集.dll> [<另一档的同一程序集.dll>] [--type <类型名子串>] [--all]
//   例: MetaProbe DevExpress.XtraGrid.v22.1.dll --type GridControl
//   例: MetaProbe Framework版\DevExpress.XtraGrid.dll NetCore版\DevExpress.XtraGrid.dll --type BaseView
//
// 输出（单份模式）：每个类型一段，字段一行 `名字 : 类型  [标记]`。
//   标记里 static / literal(const) / <Foo>k__BackingField（编译器后备字段，属性背后那个真身）分开列，
//   因为值层要挑的恰恰是"实例、非常量、不是后备"那几档。
// 输出（两份模式）：按类型全名对齐，只列**差异**（只在 A 的、只在 B 的），两档同名的字段不重复报——
//   并排读要的就是"哪一档少了哪一位"。
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

string[] rest = [];
string? needle = null;
bool all = false;
foreach (string a in args)
{
    if (a == "--all") { all = true; continue; }
    if (a.StartsWith("--type", StringComparison.Ordinal))
    {
        int eq = a.IndexOf('=');
        if (eq < 0) { Console.Error.WriteLine("--type 要写成 --type=<子串>"); return 2; }
        needle = a[(eq + 1)..];
        continue;
    }
    if (a.StartsWith('-')) { Console.Error.WriteLine($"不认识的开关: {a}"); return 2; }
    rest = [.. rest, a];
}
if (rest.Length is 0 or > 2)
{
    Console.Error.WriteLine("用法: MetaProbe <程序集.dll> [<另一档的同一程序集.dll>] [--type=<类型名子串>] [--all]");
    return 2;
}
if (needle is null && !all)
{
    Console.Error.WriteLine("没有 --type 就是全量列，那会打出几千行——要么给 --type=<子串>，要么明确写 --all。");
    return 2;
}

Dictionary<string, SortedDictionary<string, string>>? a1 = Load(rest[0], needle);
if (a1 is null) return 1;
if (rest.Length == 1)
{
    foreach ((string type, SortedDictionary<string, string> fields) in a1)
    {
        Console.WriteLine($"[{type}]");
        foreach ((string f, string dec) in fields) Console.WriteLine($"  {f}  {dec}");
        Console.WriteLine();
    }
    return 0;
}

// 第二份读不下来就直接退出：拿第一份跟它自己比，出来的"两档一致"是假结论。
Dictionary<string, SortedDictionary<string, string>>? a2 = Load(rest[1], needle);
if (a2 is null) return 1;
Console.WriteLine($"并排：A={rest[0]}");
Console.WriteLine($"      B={rest[1]}\n");
foreach (string type in a1.Keys.Concat(a2.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
{
    a1.TryGetValue(type, out SortedDictionary<string, string>? fa);
    a2.TryGetValue(type, out SortedDictionary<string, string>? fb);
    IEnumerable<string> ka = fa is null ? [] : fa.Keys, kb = fb is null ? [] : fb.Keys;
    string[] onlyA = ka.Except(kb, StringComparer.Ordinal).ToArray();
    string[] onlyB = kb.Except(ka, StringComparer.Ordinal).ToArray();
    if (onlyA.Length == 0 && onlyB.Length == 0)
    {
        Console.WriteLine($"[{type}]  两档字段名一致（{(fa ?? fb)!.Count} 个）");
        Console.WriteLine();
        continue;
    }
    Console.WriteLine($"[{type}]  差异");
    foreach (string f in onlyA) Console.WriteLine($"  只在 A: {f}  {fa![f]}");
    foreach (string f in onlyB) Console.WriteLine($"  只在 B: {f}  {fb![f]}");
    Console.WriteLine();
}
return 0;

// 读一份程序集：类型全名（嵌套用 Outer+Nested，与 ClrMD 的写法对齐）→ 字段名 → 一行可打印的形状。
static Dictionary<string, SortedDictionary<string, string>>? Load(string path, string? needle)
{
    if (!File.Exists(path)) { Console.Error.WriteLine($"找不到程序集: {path}"); return null; }
    Dictionary<string, SortedDictionary<string, string>> outTypes = [];
    using FileStream fs = File.OpenRead(path);
    using PEReader pe = new(fs);
    if (!pe.HasMetadata) { Console.Error.WriteLine($"{path} 里没有 CLR 元数据（native 映像？）"); return null; }
    MetadataReader r = pe.GetMetadataReader();

    Console.WriteLine($"# {Path.GetFileName(path)}  引用: " +
        string.Join(", ", r.AssemblyReferences.Select(h =>
        {
            AssemblyReference ar = r.GetAssemblyReference(h);
            return r.GetString(ar.Name) + " " + ar.Version;
        }).OrderBy(x => x, StringComparer.Ordinal)));
    Console.WriteLine();

    foreach (TypeDefinitionHandle th in r.TypeDefinitions)
    {
        TypeDefinition td = r.GetTypeDefinition(th);
        string name = Naming.Display(r, td);
        if (needle is not null && !name.Contains(needle, StringComparison.OrdinalIgnoreCase)) continue;
        SortedDictionary<string, string> fields = [];
        foreach (FieldDefinitionHandle fh in td.GetFields())
        {
            FieldDefinition fd = r.GetFieldDefinition(fh);
            string sig;
            try { sig = fd.DecodeSignature(new NameProvider(), null); }
            catch { sig = "(签名读不出)"; }
            fields[r.GetString(fd.Name)] = $": {sig}  {Tags(fd.Attributes)}";
        }
        if (fields.Count > 0) outTypes[name] = fields;
    }
    if (outTypes.Count == 0) Console.Error.WriteLine("没有匹配的类型（字段为零的类型不列）");
    return outTypes;
}

// 只把字段形状写成文本：值层要的是"名字＋是不是实例字段＋类型叫什么"，不做完整签名还原。
// 函数不叫 FieldAttributes——那会把这个作用域里的同名类型挡住，参数类型就没法写了。
static string Tags(FieldAttributes f)
{
    string vis = f.HasFlag(FieldAttributes.Public) ? "public"
        : f.HasFlag(FieldAttributes.Private) ? "private"
        : f.HasFlag(FieldAttributes.Family) ? "protected"
        : f.HasFlag(FieldAttributes.Assembly) ? "internal" : "其它";
    List<string> tags = [vis];
    if (f.HasFlag(FieldAttributes.Static)) tags.Add("static");
    if (f.HasFlag(FieldAttributes.Literal)) tags.Add("literal");
    if (f.HasFlag(FieldAttributes.InitOnly)) tags.Add("readonly");
    return "[" + string.Join(" ", tags) + "]";
}

/// <summary>类型全名：顶层用 命名空间.名字，嵌套用 Outer+Nested——与 ClrMD 打出来的写法对齐，
/// 这样同一份输出既能给元数据档看，也能跟活进程那档（FieldProbe）逐字比。
/// ⚠ 它得是类型里的静态方法、不能是顶级语句的本地函数：NameProvider 也要用它，而本地函数够不着（CS8801）；
/// 同理，所有类型声明都排在本地函数之后（CS8803）。</summary>
static class Naming
{
    public static string Display(MetadataReader r, TypeDefinition td)
    {
        string name = r.GetString(td.Name);
        if ((td.Attributes & TypeAttributes.VisibilityMask) is not (TypeAttributes.NestedPublic or TypeAttributes.NestedPrivate
            or TypeAttributes.NestedFamily or TypeAttributes.NestedAssembly or TypeAttributes.NestedFamANDAssem or TypeAttributes.NestedFamORAssem))
        {
            string ns = r.GetString(td.Namespace);
            return ns.Length == 0 ? name : ns + "." + name;
        }
        return Display(r, r.GetTypeDefinition(td.GetDeclaringType())) + "+" + name;
    }
}

/// <summary>把字段签名直接解成类型名字符串（不构造 Type、不解析依赖，所以缺引用的程序集照样读）。</summary>
sealed class NameProvider : ISignatureTypeProvider<string, object?>
{
    public string GetArrayType(string elementType, ArrayShape shape) => elementType + new string('[', shape.Rank) + new string(']', shape.Rank);
    public string GetByReferenceType(string elementType) => "ref " + elementType;
    public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
        genericType + "<" + string.Join(", ", typeArguments) + ">";
    public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;
    public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;
    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
    public string GetPinnedType(string elementType) => elementType;
    public string GetPointerType(string elementType) => elementType + "*";
    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
    public string GetSZArrayType(string elementType) => elementType + "[]";
    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) =>
        Naming.Display(reader, reader.GetTypeDefinition(handle));
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        TypeReference tr = reader.GetTypeReference(handle);
        string ns = reader.GetString(tr.Namespace), name = reader.GetString(tr.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }
    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
    public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;
    public bool IsSystemTypeType(string type) => type.EndsWith("System.Type", StringComparison.Ordinal);
}
