using LineTrace;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Usage: LineTrace.Rewriter <assembly.dll> <LineTrace.Runtime.dll> <source file to trace> [<folder of referenced assemblies>...]
// Rewrites the assembly and its .pdb in place, so that the program reports each line of the source file as it runs.
var (assemblyPath, runtimePath, tracedFile) = (args[0], args[1], Path.GetFullPath(args[2]));
var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");

var resolver = new DefaultAssemblyResolver();
foreach (var folder in args.Skip(3).Where(Directory.Exists)) resolver.AddSearchDirectory(folder);

using var assembly = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(assemblyPath)), new ReaderParameters
{
    ReadSymbols = true,
    SymbolStream = new MemoryStream(File.ReadAllBytes(pdbPath)),
    SymbolReaderProvider = new PortablePdbReaderProvider(),
    AssemblyResolver = resolver,
    ReadingMode = ReadingMode.Immediate,
});
var module = assembly.MainModule;

// An assembly must only be rewritten once.
if (module.GetMemberReferences().Any(m => m.DeclaringType.FullName == "LineTrace.Trace")) return;

using var runtime = AssemblyDefinition.ReadAssembly(runtimePath);
var rewriter = new MethodRewriter(module, runtime.MainModule, tracedFile);
foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).ToList()) rewriter.Rewrite(method);

assembly.Write(assemblyPath, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new PortablePdbWriterProvider() });
