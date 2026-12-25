# M6 — Script compilation

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone documents the compilation half of the script pipeline. It starts when a terminal `run <path>` command resolves and reads a virtual file, and ends with either mapped compiler diagnostics or an in-memory managed assembly. Script execution, assembly loading, Script API calls and operation waits are covered by M7.

## 1. Compilation path at a glance

```mermaid
flowchart TD
    User([Player enters run <path>])
    Command["ScriptCommands.RunAsync"]
    Resolve["VirtualPath.TryResolveFile\n(current directory + argument)"]
    Valid{"Valid virtual file path?"}
    Query["IGame.QueryAsync\nGetFileContentQuery(current server, path)"]
    Exists{"File content returned?"}
    Start["ScriptRunner.Start(path, content)"]
    Host["ScriptHost.RunAsync"]
    Pool["Task.Run / thread-pool hand-off"]
    Core["ScriptHost.RunCoreAsync"]
    Compiler["ScriptCompiler.Compile(source, fileName)"]
    Parse["Parse original source\nCSharpSyntaxTree.ParseText"]
    Generate["GenerateSource\nwrap top-level statements in async Run"]
    Compile["Create CSharpCompilation\nusing metadata references + options"]
    Emit["Emit to MemoryStream"]
    Success{"Emit successful?"}
    Result["ScriptCompilation(assembly bytes, no diagnostics)"]
    Errors["Collect error diagnostics\nID + mapped line + column"]
    Failure["ScriptCompilation(null, diagnostics)"]
    End([Compilation result returned to host])

    User --> Command --> Resolve --> Valid
    Valid -->|no| End
    Valid -->|yes| Query --> Exists
    Exists -->|no| End
    Exists -->|yes| Start --> Host --> Pool --> Core --> Compiler
    Compiler --> Parse --> Generate --> Compile --> Emit --> Success
    Success -->|yes| Result --> End
    Success -->|no| Errors --> Failure --> End
```

The terminal command performs path resolution and source retrieval through the game query contract. The actual Roslyn work happens later in `ScriptHost`, after the host has moved the run onto the thread pool. The diagram stops at the compilation result; M7 follows the successful assembly into its load context and execution.

## 2. Source resolution and retrieval

`ScriptCommands.RunAsync` is the entry point for the terminal's `run` command:

1. It requires exactly one path argument.
2. It reads the player's current directory from the published `game.Current` view.
3. `VirtualPath.TryResolveFile` resolves the supplied path relative to that directory and returns a normalized virtual path, or a user-facing path error.
4. It queries `IGame` with `GetFileContentQuery(player.CurrentServer, path)`.
5. If the file is absent, the command returns a terminal error. If present, it passes the virtual path and file content to `ScriptRunner.Start`.

The source is therefore read from the player's current server through Core's game query boundary. The terminal does not read a host operating-system file directly. The path passed onward is formatted from the resolved virtual path and becomes the script's diagnostic file name.

```mermaid
sequenceDiagram
    actor Player
    participant Terminal as ScriptCommands
    participant Game as IGame / GameRuntime
    participant Engine as GameEngine
    participant Files as Server file state
    participant Runner as ScriptRunner

    Player->>Terminal: run <path>
    Terminal->>Terminal: Read Current.Player.CurrentDirectory
    Terminal->>Terminal: VirtualPath.TryResolveFile(...)
    alt Invalid path
        Terminal-->>Player: Terminal path error
    else Valid path
        Terminal->>Game: QueryAsync(GetFileContentQuery(currentServer, path))
        Game->>Engine: Queue query
        Engine->>Files: Resolve file content
        Engine-->>Game: File content or null
        Game-->>Terminal: Query result
        alt File missing
            Terminal-->>Player: File does not exist
        else File found
            Terminal->>Runner: Start(path, content, cancellationToken)
            Runner-->>Player: Started script notification
        end
    end
```

The query is part of the serialized game runtime described in [M5 — Main game loop](game-loop.md). M6 does not duplicate its internal dispatch details.

## 3. Background hand-off before compilation

`ScriptRunner.Start` assigns a unique run identifier, creates a linked cancellation source, tracks the active run, and publishes a “Started” terminal notification before scheduling the background work. It then invokes its background runner without blocking the terminal command.

`ScriptHost.RunAsync` checks for cancellation before starting. It uses `Task.Run` with `CancellationToken.None` to invoke `RunCoreAsync`, then awaits with `ConfigureAwait(false)`. The token is passed into the run itself rather than used to prevent the scheduling delegate from starting. `RunCoreAsync` checks cancellation again before compilation.

This boundary ensures compilation and script execution do not run on the caller's synchronization context (for example, the WPF dispatcher). The same host method later awaits script execution off that context; the actual assembly execution details belong to M7.

## 4. Roslyn compiler inputs

`ScriptCompiler` builds and caches a metadata-reference set lazily:

- It reads `TRUSTED_PLATFORM_ASSEMBLIES` from `AppContext`.
- It adds existing assembly paths from that list.
- It explicitly adds the assembly containing `IScriptApi` from `NullByte.ScriptApi`.
- It creates one Roslyn `MetadataReference` for each distinct path (case-insensitive path comparison).

The compiler uses these options:

| Setting | Implementation |
|---|---|
| Language version | `LanguageVersion.Latest` |
| Output kind | `DynamicallyLinkedLibrary` |
| Optimization | Debug |
| Nullable context | Disabled |
| Concurrent build | Enabled |
| Assembly name | `NullByteScript_<new GUID>` |

The compiler does not compile directly against every NullByte project. Its explicit NullByte contract reference is the Script API assembly; Core is reached later through the host-side adapter during execution.

## 5. Parsing and generated entry point

The compiler first parses the original source into a C# syntax tree using the latest language version and the supplied virtual file name. It uses the syntax tree's compilation-unit structure to separate:

- Leading `using` directives.
- Top-level statements (the script body).
- The first non-global member declaration and everything following it (for example, type declarations).

It then generates a new C# source file. The generated structure is conceptually:

```csharp
// Original using directives are retained.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullByte.ScriptApi;

public sealed class NullByteScript
{
    public static async Task Run(IScriptApi nb)
    {
        // Original top-level statements are inserted here.
    }
}

// Original type/member declarations are appended here.
```

The generated entry point makes top-level script statements executable as an asynchronous method and provides the script-facing API as the `nb` parameter. Common framework namespaces and `NullByte.ScriptApi` are imported automatically; the script can also declare its own leading using directives.

The generator emits `#line` directives using the original virtual file name and source line positions. This maps compiler diagnostics from the generated wrapper back to the player's script file and line numbers. It escapes backslashes and quotation marks in the file name. It also suppresses warning CS1998 around the generated async method, then restores that warning after the wrapper.

A notable implementation detail: the original syntax tree is used to identify source regions and line positions; the Roslyn compilation itself receives a syntax tree parsed from the generated source. The generated wrapper is therefore the actual compilation input.

## 6. Emit and diagnostic mapping

`CSharpCompilation.Create` receives the generated syntax tree, the cached metadata references and the compiler options. The compiler emits the assembly into a `MemoryStream`.

- If emit succeeds, `ScriptCompilation` contains the stream's byte array and an empty diagnostics collection.
- If emit fails, the assembly is `null` and `CollectErrors` keeps diagnostics whose severity is `Error`.
- Each retained diagnostic becomes a public `ScriptDiagnostic` with the Roslyn diagnostic ID, localized message, mapped one-based line and mapped one-based column.
- Non-error diagnostics (including warnings) are not returned by the current implementation.

The source path and `#line` mapping are important here: diagnostics should identify the user's virtual script rather than an implementation-generated wrapper location.

```mermaid
flowchart TD
    Generated["Generated C# source"] --> Roslyn["CSharpCompilation"]
    Refs["Cached metadata references"] --> Roslyn
    Options["Parse + compilation options"] --> Roslyn
    Roslyn --> Emit["Emit(Stream)"]
    Emit --> Good{"EmitResult.Success?"}
    Good -->|yes| Bytes["MemoryStream.ToArray()"]
    Bytes --> Assembly["ScriptCompilation(assembly, [])"]
    Good -->|no| Diags["EmitResult.Diagnostics"]
    Diags --> Filter["Keep Severity == Error"]
    Filter --> Map["GetMappedLineSpan()\nline + 1, column + 1"]
    Map --> Failure["ScriptCompilation(null, diagnostics)"]
```

## 7. Host-level compilation outcome

Back in `ScriptHost.RunCoreAsync`, a null assembly means compilation failed. The host returns `ScriptRunResult` with status `CompilationFailed`, the mapped diagnostics, and the error text “Script compilation failed.” It does not construct the Script API adapter or invoke the assembly loader on this path.

For successful compilation, the host proceeds to create the script actor and API adapter, then calls `ScriptAssemblyLoader.RunAsync`. That is the execution boundary and is intentionally documented in M7.

```mermaid
flowchart TD
    Compilation["ScriptCompiler.Compile"]
    HasAssembly{"Assembly is null?"}
    Failed["ScriptRunResult\nCompilationFailed + diagnostics"]
    Adapter["Create Actor.Script(scriptId)\nScriptApiAdapter"]
    Loader["ScriptAssemblyLoader.RunAsync"]
    Compilation --> HasAssembly
    HasAssembly -->|yes| Failed
    HasAssembly -->|no| Adapter --> Loader
```

## Source references

- [ScriptCommands.cs](../../NullByte.Presentation/Terminal/Commands/ScriptCommands.cs)
- [ScriptRunner.cs](../../NullByte.Presentation/Terminal/ScriptRunner.cs)
- [ScriptHost.cs](../../NullByte.Scripting/ScriptHost.cs)
- [ScriptCompiler.cs](../../NullByte.Scripting/Compilation/ScriptCompiler.cs)
- [NullByte.Scripting.csproj](../../NullByte.Scripting/NullByte.Scripting.csproj)
- [ScriptHostTests.cs](../../NullByte.Scripting.Tests/ScriptHostTests.cs)
- [M5 — Main game loop](game-loop.md)

## Tests and verification points

The current scripting tests provide these relevant checks:

- A compilation error returns `CompilationFailed`, no script output, and a diagnostic mapped to the original source line.
- A script can use `nb.GetPlayerAsync` and print returned profile data after successful compilation and execution.
- A run initiated under a synchronization context executes script code on a different thread with no synchronization context.
- Runtime exceptions and Script API failures are distinguished from compilation failures.

The first test directly validates the compilation-failure result and source line mapping. The other tests exercise the broader host pipeline and are cross-references for M7 rather than compilation-only tests.

## Review notes

- The compiler filters diagnostics to errors only. If warnings are intended to be visible to players in the future, that would require an implementation change; this document describes current behavior.
- The generated wrapper supports top-level statements plus member declarations beginning at the first non-global member. Review any edge cases involving unusual ordering of using directives and declarations against the current generator before treating this as a language specification.
- `ScriptHost.RunAsync` schedules the complete run on the thread pool; M6 describes this only as the compilation isolation boundary. M7 will explain the execution and lifecycle behavior after compilation.
