using Mono.Cecil;
using Mono.Cecil.Cil;

// Makes a copy of UnityEngine.CoreModule.dll usable without Unity's engine, for the tests that handle the game's objects:
// UnityEngine.Object asks the engine for one number before its first use, and there is no engine here to answer. The same goes for the numbers it
// gives its shaders' settings, which the game's parts ask for: every one is 1 here, since nothing is drawn.
// The lettering's library, Unity.TextMeshPro.dll, wants the engine before its first use too.
// Usage: no-engine.exe <copy of either>
internal static class NoEngine
{
    private static void Main(string[] args)
    {
        AssemblyDefinition dll = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        Start(dll, "UnityEngine.Object");
        Start(dll, "TMPro.TMP_Text");
        TypeDefinition shader = dll.MainModule.GetType("UnityEngine.Shader");
        if (shader != null) foreach (MethodDefinition m in shader.Methods)
            if (m.Name == "PropertyToID") { m.Body = new MethodBody(m); m.Body.GetILProcessor().Emit(OpCodes.Ldc_I4_1); m.Body.GetILProcessor().Emit(OpCodes.Ret); }
        dll.Write(args[0]);
    }

    /// <summary>Nothing is done before this type's first use.</summary>
    private static void Start(AssemblyDefinition dll, string type)
    {
        TypeDefinition t = dll.MainModule.GetType(type);
        if (t != null) foreach (MethodDefinition m in t.Methods)
            if (m.Name == ".cctor") { m.Body = new MethodBody(m); m.Body.GetILProcessor().Emit(OpCodes.Ret); }
    }
}
