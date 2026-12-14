using System.Reflection;
using System.Runtime.InteropServices;

// Usage: InteropDump <interopDir> <outFile> <TypeName>...   (or "--list" to list type names)
var dir = args[0];
var outFile = args[1];
var names = args.Skip(2).ToArray();
var paths = Directory.GetFiles(dir, "*.dll")
    .Concat(Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")).ToList();
using var mlc = new MetadataLoadContext(new PathAssemblyResolver(paths), "System.Private.CoreLib");
var asm = mlc.LoadFromAssemblyPath(Path.Combine(dir, "Assembly-CSharp.dll"));
Type[] types;
try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

string N(Type t) { try { return t.Name; } catch { return "?"; } }
using var w = new StreamWriter(outFile);
if (names.Length == 1 && names[0] == "--list")
{
    foreach (var t in types.OrderBy(t => t.FullName)) w.WriteLine(t.FullName);
    return;
}
foreach (var n in names)
{
    foreach (var t in types.Where(t => t.Name == n))
    {
        w.WriteLine($"=== {t.FullName} : {SafeBase(t)}");
        const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var fi in Safe(() => t.GetFields(f)))
            if (!fi.Name.StartsWith("NativeFieldInfoPtr_") && !fi.Name.StartsWith("NativeMethodInfoPtr_"))
                w.WriteLine($"  F {(fi.IsStatic ? "static " : "")}{TN(() => fi.FieldType)} {fi.Name}");
        foreach (var pi in Safe(() => t.GetProperties(f)))
            w.WriteLine($"  P {TN(() => pi.PropertyType)} {pi.Name}");
        foreach (var mi in Safe(() => t.GetMethods(f)))
            if (!mi.IsSpecialName)
                w.WriteLine($"  M {(mi.IsStatic ? "static " : "")}{TN(() => mi.ReturnType)} {mi.Name}({string.Join(", ", Safe(() => mi.GetParameters()).Select(p => TN(() => p.ParameterType) + " " + p.Name))})");
        w.WriteLine();
    }
}
static string SafeBase(Type t) { try { return t.BaseType?.Name ?? ""; } catch { return "?"; } }
static string TN(Func<Type> f) { try { return f().Name; } catch { return "?"; } }
static T[] Safe<T>(Func<T[]> f) { try { return f(); } catch { return Array.Empty<T>(); } }
