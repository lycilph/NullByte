using NullByte.Scripting.LanguageService;
using NullByte.Scripting.Runtime;

namespace NullByte.Editor.Tests.Infrastructure;

/// <summary>Entry point for tests that need the editor service.</summary>
internal static class EditorTestSetup
{
    /// <summary>
    /// One language service for every test that needs one: it is expensive to create, and each request
    /// works on its own immutable solution. It lives for the whole test run.
    /// </summary>
    public static ScriptLanguageService LanguageService { get; } = new();

    /// <param name="scripts">What "run" talks to. A do-nothing substitute when omitted.</param>
    /// <param name="gameRunning">False gives a game thread that is not running.</param>
    public static EditorHarness CreateHarness(IScriptService? scripts = null, bool gameRunning = true)
        => new(scripts, gameRunning);
}
