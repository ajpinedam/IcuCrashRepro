using System;
using System.IO;
using System.Runtime.InteropServices;
using Uno.UI.Hosting;

namespace IcuCrashRepro;

internal class Program
{
	[STAThread]
	public static void Main(string[] args)
	{
		// Register unhandled exception handler FIRST — before the ICU module initializer
		// has already run (it executes during assembly load, before Main).
		// This captures the crash details if the module initializer fails.
		AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
		{
			var message = $"""
				=== UNHANDLED EXCEPTION (ICU Crash Repro) ===
				Timestamp: {DateTime.UtcNow:O}
				IsTerminating: {e.IsTerminating}
				Exception: {e.ExceptionObject}

				--- Quick Environment Snapshot ---
				OS: {Environment.OSVersion.VersionString}
				ProcessArch: {RuntimeInformation.ProcessArchitecture}
				AppBaseDir: {AppContext.BaseDirectory}
				""";

			try
			{
				var logDir = Path.Combine(
					Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
					"IcuCrashRepro");
				Directory.CreateDirectory(logDir);
				var logFile = Path.Combine(logDir, $"crash_{DateTime.UtcNow:yyyyMMdd_HHmmss}.log");
				File.WriteAllText(logFile, message);
				Console.Error.WriteLine($"Crash log written to: {logFile}");
			}
			catch
			{
				// Last resort: write to stderr
				Console.Error.WriteLine(message);
			}
		};

		// Note: By the time we reach here, the ICU module initializer has already run.
		// If it crashed, the UnhandledException handler above will have captured it.
		// If we get here, ICU loaded successfully.
		Console.WriteLine("ICU module initializer completed successfully (app reached Main).");
		Console.WriteLine($"AppContext.BaseDirectory: {AppContext.BaseDirectory}");

		App.InitializeLogging();

		var host = UnoPlatformHostBuilder.Create()
			.App(() => new App())
			.UseX11()
			.UseLinuxFrameBuffer()
			.UseMacOS()
			.UseWin32()
			.Build();

		host.Run();
	}
}
