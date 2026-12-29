using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using G4.Xpath.Sap.Com;

namespace G4.Xpath.Sap.UnitTests;

// Runs the SAP GUI simulator for one test. The simulator is a separate 32-bit program, so the tests make the same
// kind of calls as with SAP GUI. A running SAP GUI is never used, because it can belong to real work.
[SupportedOSPlatform("windows")]
internal sealed class SapSimulator : IDisposable
{
    // Names the variable with the path of Sap.DriverServer.Simulator.exe.
    private const string PathVariable = "G4_SAP_SIMULATOR_PATH";

    // Limits the time until the logon screen is ready.
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);

    // The program to close after the test.
    private readonly Process _process;

    private SapSimulator(Process process)
    {
        _process = process;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Ask first, so the simulator removes its entry from the running object table.
        _process.Refresh();
        if (!_process.HasExited && !(_process.CloseMainWindow() && _process.WaitForExit(milliseconds: 5000)))
        {
            _process.Kill();
            _process.WaitForExit(milliseconds: 5000);
        }

        _process.Dispose();
    }

    /// <summary>
    /// Starts the simulator and waits for its logon screen. Skips the test on a computer without it.
    /// </summary>
    /// <returns>The running simulator, which the test disposes.</returns>
    public static SapSimulator Start()
    {
        // The pipeline has no simulator, so a missing path is not a failure.
        var path = Environment.GetEnvironmentVariable(PathVariable);
        if (!File.Exists(path))
        {
            Assert.Inconclusive($"Set {PathVariable} to the SAP GUI simulator to run this test.");
        }

        // Only one program can share the name that SAP GUI uses.
        using (var scope = new ComScope())
        {
            if (scope.Add(RunningObjects.GetObject("SAPGUI")) != null)
            {
                Assert.Inconclusive("Close SAP GUI and other simulators to run this test.");
            }
        }

        // The 32-bit program must find its own .NET runtime.
        var startInfo = new ProcessStartInfo(path!, arguments: "--quiet")
        {
            UseShellExecute = false
        };
        startInfo.Environment.Remove("DOTNET_ROOT");

        // Start the program and measure how long its logon screen takes.
        var simulator = new SapSimulator(Process.Start(startInfo)!);
        var clock = Stopwatch.StartNew();

        // Close the program when it never becomes ready, because the test does not receive it then.
        while (!TestReady())
        {
            // The simulator ends when another program took the shared name first.
            if (simulator._process.HasExited)
            {
                break;
            }

            if (clock.Elapsed > StartTimeout)
            {
                simulator.Dispose();
                Assert.Fail("The SAP GUI simulator did not show its logon screen in time.");
            }

            Thread.Sleep(millisecondsTimeout: 200);
        }

        // Never test the simulator of another program, which can own the logon screen that was found.
        if (simulator._process.HasExited)
        {
            simulator.Dispose();
            Assert.Inconclusive("Another simulator started at the same time. Run this test again.");
        }

        // The caller closes the program.
        return simulator;
    }

    // Tests for the parts of the logon screen that the tests need.
    private static bool TestReady()
    {
        try
        {
            using var gui = SapGui.Attach();
            var parts = gui.FindElements("//GuiPasswordField | //GuiStatusbar");

            return parts.Count == 2;
        }
        catch (Exception e) when (e is SapGuiException or COMException)
        {
            // The program is still starting.
            return false;
        }
    }
}
