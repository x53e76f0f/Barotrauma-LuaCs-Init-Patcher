using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Runtime.InteropServices;

namespace TempPatcher;

internal static class Program
{
    private const string DefaultGameDir = @"C:\Program Files (x86)\Steam\steamapps\common\Barotrauma";
    private const string DllName = "Barotrauma.dll";
    private const string BackupSuffix = ".bak_luacs_autopatch";

    private static int Main(string[] args)
    {
        var command = args.Length > 0 ? args[0].ToLowerInvariant() : "apply";
        var gameDir = args.Length > 1 ? args[1] : DefaultGameDir;
        var dllPath = Path.Combine(gameDir, DllName);
        var backupPath = dllPath + BackupSuffix;

        try
        {
            return command switch
            {
                "apply" => Apply(dllPath, backupPath),
                "status" => Status(dllPath, backupPath),
                "restore" => Restore(dllPath, backupPath),
                _ => PrintUsage()
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 1;
        }
    }

    private static int PrintUsage()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  TempPatcher.exe [apply|status|restore] [GameDirectory]");
        Console.WriteLine("Examples:");
        Console.WriteLine("  TempPatcher.exe apply");
        Console.WriteLine("  TempPatcher.exe status \"C:\\Program Files (x86)\\Steam\\steamapps\\common\\Barotrauma\"");
        return 2;
    }

    private static int Status(string dllPath, string backupPath)
    {
        EnsureDllExists(dllPath);
        var report = Analyze(dllPath);
        Console.WriteLine($"DLL: {dllPath}");
        Console.WriteLine($"Backup exists: {File.Exists(backupPath)}");
        PrintReport(report);
        return 0;
    }

    private static int Restore(string dllPath, string backupPath)
    {
        if (!File.Exists(backupPath))
        {
            Console.WriteLine($"Backup not found: {backupPath}");
            return 1;
        }

        File.Copy(backupPath, dllPath, overwrite: true);
        Console.WriteLine("Restored original DLL from backup.");
        return 0;
    }

    private static int Apply(string dllPath, string backupPath)
    {
        EnsureDllExists(dllPath);

        var before = Analyze(dllPath);
        Console.WriteLine("Current patch status:");
        PrintReport(before);

        if (before.AllPatched)
        {
            Console.WriteLine("Already patched. Nothing to do.");
            return 0;
        }

        if (!File.Exists(backupPath))
        {
            File.Copy(dllPath, backupPath);
            Console.WriteLine($"Backup created: {backupPath}");
        }

        var tempOut = dllPath + ".tmp_luacs_autopatch";
        if (File.Exists(tempOut))
        {
            File.Delete(tempOut);
        }

        var changed = false;
        var resolver = CreateResolver(dllPath);

        using (var module = ModuleDefinition.ReadModule(dllPath, new ReaderParameters
               {
                   ReadWrite = false,
                   AssemblyResolver = resolver,
                   InMemory = true,
                   ReadingMode = ReadingMode.Immediate
               }))
        {
            var gameMain = GetType(module, "Barotrauma.GameMain");
            var mainMenuScreen = GetType(module, "Barotrauma.MainMenuScreen");
            var gameClient = GetType(module, "Barotrauma.Networking.GameClient");
            var luaCsSetup = GetType(module, "Barotrauma.LuaCsSetup");

            var luaCsField = GetField(gameMain, "LuaCs");
            var getIsInitialized = GetMethod(luaCsSetup, "get_IsInitialized", 0);
            var checkInitialize = GetMethod(luaCsSetup, "CheckInitialize", 0);
            var stopMethod = GetMethod(luaCsSetup, "Stop", 0);

            var loadMethod = GetMethod(gameMain, "Load", 0);
            var selectMethod = GetMethod(mainMenuScreen, "Select", 0);
            var quitToMainMenu = GetMethod(gameMain, "QuitToMainMenu", 1, "System.Boolean");
            var gameClientQuit = GetMethod(gameClient, "Quit", 0);

            changed |= EnsureInitGuardAfterMainMenuSelect(loadMethod, luaCsField, getIsInitialized, checkInitialize);
            changed |= EnsureInitGuardBeforeReturn(selectMethod, luaCsField, getIsInitialized, checkInitialize);

            // Reload profile: keep Stop in MainMenuScreen.Select(), but remove trailing Stop after Select in quit flow.
            changed |= NopLuaCsStopCalls(quitToMainMenu, stopMethod);
            changed |= NopLuaCsStopCalls(gameClientQuit, stopMethod);

            if (!changed)
            {
                Console.WriteLine("No changes were required after in-memory patch pass.");
                return 0;
            }

            module.Write(tempOut);
        }

        File.Copy(tempOut, dllPath, overwrite: true);
        File.Delete(tempOut);
        Console.WriteLine("Patch applied successfully.");

        var after = Analyze(dllPath);
        PrintReport(after);
        return after.AllPatched ? 0 : 1;
    }

    private static void EnsureDllExists(string dllPath)
    {
        if (!File.Exists(dllPath))
        {
            throw new FileNotFoundException($"Cannot find {DllName}", dllPath);
        }
    }

    private static PatchReport Analyze(string dllPath)
    {
        var resolver = CreateResolver(dllPath);
        using var module = ModuleDefinition.ReadModule(dllPath, new ReaderParameters
        {
            ReadWrite = false,
            AssemblyResolver = resolver,
            InMemory = true,
            ReadingMode = ReadingMode.Immediate
        });

        var gameMain = GetType(module, "Barotrauma.GameMain");
        var mainMenuScreen = GetType(module, "Barotrauma.MainMenuScreen");
        var gameClient = GetType(module, "Barotrauma.Networking.GameClient");
        var luaCsSetup = GetType(module, "Barotrauma.LuaCsSetup");

        var getIsInitialized = GetMethod(luaCsSetup, "get_IsInitialized", 0);
        var checkInitialize = GetMethod(luaCsSetup, "CheckInitialize", 0);
        var stopMethod = GetMethod(luaCsSetup, "Stop", 0);

        var loadMethod = GetMethod(gameMain, "Load", 0);
        var selectMethod = GetMethod(mainMenuScreen, "Select", 0);
        var quitToMainMenu = GetMethod(gameMain, "QuitToMainMenu", 1, "System.Boolean");
        var gameClientQuit = GetMethod(gameClient, "Quit", 0);

        return new PatchReport
        {
            LoadGuardPatched = ContainsInitGuard(loadMethod, getIsInitialized, checkInitialize),
            SelectGuardPatched = ContainsInitGuard(selectMethod, getIsInitialized, checkInitialize),
            QuitToMainMenuStopRemoved = !ContainsMethodCall(quitToMainMenu, stopMethod),
            GameClientQuitStopRemoved = !ContainsMethodCall(gameClientQuit, stopMethod),
        };
    }

    private static void PrintReport(PatchReport report)
    {
        Console.WriteLine($"  Load guard after MainMenu.Select: {report.LoadGuardPatched}");
        Console.WriteLine($"  MainMenu.Select guard before ret: {report.SelectGuardPatched}");
        Console.WriteLine($"  QuitToMainMenu Stop removed:      {report.QuitToMainMenuStopRemoved}");
        Console.WriteLine($"  GameClient.Quit Stop removed:     {report.GameClientQuitStopRemoved}");
    }

    private static bool EnsureInitGuardAfterMainMenuSelect(
        MethodDefinition method,
        FieldDefinition luaCsField,
        MethodDefinition getIsInitialized,
        MethodDefinition checkInitialize)
    {
        if (ContainsInitGuard(method, getIsInitialized, checkInitialize))
        {
            return false;
        }

        var il = method.Body.GetILProcessor();
        var instructions = method.Body.Instructions;
        var anchor = instructions.FirstOrDefault(i =>
            i.OpCode == OpCodes.Callvirt &&
            i.Operand is MethodReference mr &&
            mr.DeclaringType.FullName == "Barotrauma.MainMenuScreen" &&
            mr.Name == "Select");

        if (anchor is null)
        {
            throw new InvalidOperationException("Anchor not found: call MainMenuScreen.Select in GameMain.Load.");
        }

        var after = anchor.Next ?? throw new InvalidOperationException("Unexpected IL: anchor has no next instruction.");
        var skip = il.Create(OpCodes.Nop);

        il.InsertBefore(after, il.Create(OpCodes.Ldsfld, luaCsField));
        il.InsertBefore(after, il.Create(OpCodes.Callvirt, getIsInitialized));
        il.InsertBefore(after, il.Create(OpCodes.Brtrue_S, skip));
        il.InsertBefore(after, il.Create(OpCodes.Ldsfld, luaCsField));
        il.InsertBefore(after, il.Create(OpCodes.Callvirt, checkInitialize));
        il.InsertBefore(after, skip);
        return true;
    }

    private static bool EnsureInitGuardBeforeReturn(
        MethodDefinition method,
        FieldDefinition luaCsField,
        MethodDefinition getIsInitialized,
        MethodDefinition checkInitialize)
    {
        if (ContainsInitGuard(method, getIsInitialized, checkInitialize))
        {
            return false;
        }

        var ret = method.Body.Instructions.LastOrDefault(i => i.OpCode == OpCodes.Ret);
        if (ret is null)
        {
            throw new InvalidOperationException("No ret found in MainMenuScreen.Select.");
        }

        var il = method.Body.GetILProcessor();
        il.InsertBefore(ret, il.Create(OpCodes.Ldsfld, luaCsField));
        il.InsertBefore(ret, il.Create(OpCodes.Callvirt, getIsInitialized));
        il.InsertBefore(ret, il.Create(OpCodes.Brtrue_S, ret));
        il.InsertBefore(ret, il.Create(OpCodes.Ldsfld, luaCsField));
        il.InsertBefore(ret, il.Create(OpCodes.Callvirt, checkInitialize));
        return true;
    }

    private static bool NopLuaCsStopCalls(MethodDefinition method, MethodDefinition stopMethod)
    {
        var changed = false;
        foreach (var ins in method.Body.Instructions)
        {
            if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) &&
                ins.Operand is MethodReference mr &&
                mr.Name == stopMethod.Name &&
                mr.DeclaringType.FullName == stopMethod.DeclaringType.FullName)
            {
                // Stop() is an instance call. Replacing callvirt with nop would leave
                // the instance reference on the stack and produce invalid IL.
                ins.OpCode = mr.HasThis ? OpCodes.Pop : OpCodes.Nop;
                ins.Operand = null;
                changed = true;
            }
        }
        return changed;
    }

    private static bool ContainsInitGuard(MethodDefinition method, MethodDefinition getIsInitialized, MethodDefinition checkInitialize)
    {
        var hasGetter = method.Body.Instructions.Any(i =>
            (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) &&
            i.Operand is MethodReference mr &&
            mr.Name == getIsInitialized.Name &&
            mr.DeclaringType.FullName == getIsInitialized.DeclaringType.FullName);

        var hasCheck = method.Body.Instructions.Any(i =>
            (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) &&
            i.Operand is MethodReference mr &&
            mr.Name == checkInitialize.Name &&
            mr.DeclaringType.FullName == checkInitialize.DeclaringType.FullName);

        return hasGetter && hasCheck;
    }

    private static bool ContainsMethodCall(MethodDefinition method, MethodDefinition target)
    {
        return method.Body.Instructions.Any(i =>
            (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) &&
            i.Operand is MethodReference mr &&
            mr.Name == target.Name &&
            mr.DeclaringType.FullName == target.DeclaringType.FullName);
    }

    private static TypeDefinition GetType(ModuleDefinition module, string fullName)
    {
        return module.Types.FirstOrDefault(t => t.FullName == fullName)
               ?? throw new InvalidOperationException($"Type not found: {fullName}");
    }

    private static FieldDefinition GetField(TypeDefinition type, string fieldName)
    {
        return type.Fields.FirstOrDefault(f => f.Name == fieldName)
               ?? throw new InvalidOperationException($"Field not found: {type.FullName}.{fieldName}");
    }

    private static MethodDefinition GetMethod(TypeDefinition type, string methodName, int paramCount, string? firstParamTypeFullName = null)
    {
        return type.Methods.FirstOrDefault(m =>
            m.Name == methodName &&
            m.Parameters.Count == paramCount &&
            (firstParamTypeFullName is null ||
             (m.Parameters.Count > 0 && m.Parameters[0].ParameterType.FullName == firstParamTypeFullName)))
               ?? throw new InvalidOperationException($"Method not found: {type.FullName}.{methodName}({paramCount} params)");
    }

    private sealed class PatchReport
    {
        public bool LoadGuardPatched { get; init; }
        public bool SelectGuardPatched { get; init; }
        public bool QuitToMainMenuStopRemoved { get; init; }
        public bool GameClientQuitStopRemoved { get; init; }
        public bool AllPatched =>
            LoadGuardPatched &&
            SelectGuardPatched &&
            QuitToMainMenuStopRemoved &&
            GameClientQuitStopRemoved;
    }

    private static DefaultAssemblyResolver CreateResolver(string dllPath)
    {
        var resolver = new DefaultAssemblyResolver();
        var dirs = new[]
        {
            Path.GetDirectoryName(dllPath),
            DefaultGameDir,
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
            Path.GetDirectoryName(typeof(object).Assembly.Location),
            RuntimeEnvironment.GetRuntimeDirectory()
        };

        foreach (var dir in dirs.Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d)).Distinct())
        {
            resolver.AddSearchDirectory(dir!);
        }

        return resolver;
    }
}
