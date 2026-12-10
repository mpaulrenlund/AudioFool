using System.Runtime.CompilerServices;
using AudioFool.Core.Playback;

namespace AudioFool.Core.Tests;

internal static class TestSetup
{
    /// <summary>
    /// Lines the code under test logs (a save that failed, a background fault) go to
    /// a temporary file, never the user's playback.log. From Claude's shell a write
    /// there would also leave a private copy that hides the real log (docs/traps.md).
    /// </summary>
    [ModuleInitializer]
    internal static void RedirectPlaybackLog() =>
        PlaybackDiagnostics.LogPath = Path.Combine(Path.GetTempPath(), "audiofool-tests-playback.log");
}
