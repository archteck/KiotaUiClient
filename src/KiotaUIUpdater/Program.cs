using ArchTeck.AppKit.Updater;

namespace KiotaUIUpdater;

internal static class Program
{
    // args: <sourceUpdateDir> <targetAppDir> <mainExePath> [parentPid]
    public static int Main(string[] args) => UpdaterRunner.Run(args, "KiotaUIUpdater");
}
