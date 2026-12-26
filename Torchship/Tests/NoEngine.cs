using Mono.Cecil;
using Mono.Cecil.Cil;

// Makes a copy of UnityEngine.CoreModule.dll usable without Unity's engine, for the tests that handle the game's objects:
// UnityEngine.Object asks the engine for one number before its first use, and there is no engine here to answer. The same goes for the numbers it
// gives its shaders' settings, which the game's parts ask for: every one is 1 here, since nothing is drawn.
// Usage: no-engine.exe <copy of UnityEngine.CoreModule.dll>
internal static class NoEngine
{
    private static void Main(string[] args)
    {
        AssemblyDefinition dll = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        foreach (MethodDefinition m in dll.MainModule.GetType("UnityEngine.Object").Methods)
            if (m.Name == ".cctor") { m.Body = new MethodBody(m); m.Body.GetILProcessor().Emit(OpCodes.Ret); }
        foreach (MethodDefinition m in dll.MainModule.GetType("UnityEngine.Shader").Methods)
            if (m.Name == "PropertyToID") { m.Body = new MethodBody(m); m.Body.GetILProcessor().Emit(OpCodes.Ldc_I4_1); m.Body.GetILProcessor().Emit(OpCodes.Ret); }
        dll.Write(args[0]);
    }
}
