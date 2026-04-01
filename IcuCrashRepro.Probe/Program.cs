using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace IcuCrashRepro.Probe;

/// <summary>
/// Standalone console probe that attempts the exact same ICU loading sequence
/// as Uno Platform's UnicodeText.ICU.Init() on Windows.
///
/// This can be sent to affected customers to gather diagnostics without
/// requiring the full Uno UI framework.
///
/// Usage: dotnet run --project IcuCrashRepro.Probe
///    or: publish as self-contained and send the exe to affected users
/// </summary>
internal class Program
{
	private const string IcuUcLib = "icuuc77";
	private const string IcuDtLib = "icudt77";

	private const DllImportSearchPath UnoSearchPaths =
		  DllImportSearchPath.ApplicationDirectory
		| DllImportSearchPath.AssemblyDirectory
		| DllImportSearchPath.UserDirectories;

	static int Main(string[] args)
	{
		var sb = new StringBuilder();
		sb.AppendLine("=== ICU Native Library Probe ===");
		sb.AppendLine($"Timestamp: {DateTime.UtcNow:O}");
		sb.AppendLine();

		// Environment
		sb.AppendLine("--- Environment ---");
		sb.AppendLine($"OS: {Environment.OSVersion.VersionString}");
		sb.AppendLine($"Is64BitOS: {Environment.Is64BitOperatingSystem}");
		sb.AppendLine($"Is64BitProcess: {Environment.Is64BitProcess}");
		sb.AppendLine($"ProcessArchitecture: {RuntimeInformation.ProcessArchitecture}");
		sb.AppendLine($"OSArchitecture: {RuntimeInformation.OSArchitecture}");
		sb.AppendLine($"FrameworkDescription: {RuntimeInformation.FrameworkDescription}");
		sb.AppendLine($"RuntimeIdentifier: {RuntimeInformation.RuntimeIdentifier}");
		sb.AppendLine($"AppContext.BaseDirectory: {AppContext.BaseDirectory}");
		var entryAsm = Assembly.GetEntryAssembly();
#pragma warning disable IL3000
		sb.AppendLine($"EntryAssembly.Location: {entryAsm?.Location}");
		var asmDir = entryAsm != null ? Path.GetDirectoryName(entryAsm.Location) : "(null)";
#pragma warning restore IL3000
		sb.AppendLine($"AssemblyDirectory: {asmDir}");
		sb.AppendLine();

		// File checks
		sb.AppendLine("--- File Existence ---");
		var appDir = AppContext.BaseDirectory;
		CheckFile(sb, Path.Combine(appDir, "icuuc77.dll"));
		CheckFile(sb, Path.Combine(appDir, "icudt77.dll"));
		if (OperatingSystem.IsWindows())
		{
			var sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
			CheckFile(sb, Path.Combine(sys32, "vcruntime140.dll"));
			CheckFile(sb, Path.Combine(sys32, "ucrtbase.dll"));
			CheckFile(sb, Path.Combine(appDir, "vcruntime140.dll"));
		}

		// runtimes subfolder
		var runtimesDir = Path.Combine(appDir, "runtimes");
		if (Directory.Exists(runtimesDir))
		{
			sb.AppendLine($"  runtimes/ exists:");
			foreach (var f in Directory.GetFiles(runtimesDir, "*.dll", SearchOption.AllDirectories))
			{
				var rel = Path.GetRelativePath(appDir, f);
				sb.AppendLine($"    {rel} ({new FileInfo(f).Length} bytes)");
			}
		}
		else
		{
			sb.AppendLine("  runtimes/ NOT FOUND");
		}
		sb.AppendLine();

		// App dir listing (DLLs and EXEs only)
		sb.AppendLine("--- App Directory DLLs ---");
		try
		{
			foreach (var f in Directory.GetFiles(appDir, "*.dll"))
			{
				sb.AppendLine($"  {Path.GetFileName(f)} ({new FileInfo(f).Length} bytes)");
			}
		}
		catch (Exception ex)
		{
			sb.AppendLine($"  Error listing: {ex.Message}");
		}
		sb.AppendLine();

		// Load attempts - exact Uno sequence
		sb.AppendLine("--- Load Attempts (Uno Sequence) ---");
		var assembly = typeof(Program).Assembly;
		bool success = true;

		// Step 1: Try loading exactly as Uno does
		sb.AppendLine("Step 1: NativeLibrary.Load(\"icuuc77\", assembly, App|Asm|User)");
		try
		{
			var handle = NativeLibrary.Load(IcuUcLib, assembly, UnoSearchPaths);
			sb.AppendLine($"  SUCCESS! Handle: 0x{handle:X}");

			// Try to find u_getVersion_77
			if (NativeLibrary.TryGetExport(handle, "u_getVersion_77", out var export))
			{
				sb.AppendLine($"  u_getVersion_77 symbol found at 0x{export:X}");
			}
			else
			{
				sb.AppendLine("  WARNING: u_getVersion_77 symbol NOT found");
			}

			NativeLibrary.Free(handle);
		}
		catch (Exception ex)
		{
			sb.AppendLine($"  FAILED: {ex.GetType().Name}: {ex.Message}");
			if (ex.InnerException != null)
			{
				sb.AppendLine($"    Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
			}
			success = false;
		}

		// Step 2: Try individual search paths to isolate the issue
		sb.AppendLine();
		sb.AppendLine("Step 2: Individual search path attempts");
		var flags = new (string Name, DllImportSearchPath? Flag)[]
		{
			("Default (no flag)", null),
			("ApplicationDirectory only", DllImportSearchPath.ApplicationDirectory),
			("AssemblyDirectory only", DllImportSearchPath.AssemblyDirectory),
			("UserDirectories only", DllImportSearchPath.UserDirectories),
			("System32 only", DllImportSearchPath.System32),
			("App+Asm+User+System32", UnoSearchPaths | DllImportSearchPath.System32),
		};

		foreach (var (name, flag) in flags)
		{
			try
			{
				IntPtr handle;
				if (flag.HasValue)
				{
					handle = NativeLibrary.Load(IcuUcLib, assembly, flag.Value);
				}
				else
				{
					handle = NativeLibrary.Load(IcuUcLib);
				}
				sb.AppendLine($"  [{name}] SUCCESS (0x{handle:X})");
				NativeLibrary.Free(handle);
			}
			catch (Exception ex)
			{
				sb.AppendLine($"  [{name}] FAILED: {ex.Message}");
			}
		}

		// Step 3: Try icudt77 as well
		sb.AppendLine();
		sb.AppendLine("Step 3: icudt77 load attempt");
		try
		{
			var handle = NativeLibrary.Load(IcuDtLib, assembly, UnoSearchPaths);
			sb.AppendLine($"  SUCCESS! Handle: 0x{handle:X}");
			NativeLibrary.Free(handle);
		}
		catch (Exception ex)
		{
			sb.AppendLine($"  FAILED: {ex.Message}");
		}

		sb.AppendLine();
		sb.AppendLine($"=== RESULT: {(success ? "ICU LOADED OK" : "ICU LOAD FAILED")} ===");

		// Output
		var output = sb.ToString();
		Console.WriteLine(output);

		// Write to file
		try
		{
			var logDir = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"IcuCrashRepro");
			Directory.CreateDirectory(logDir);
			var logFile = Path.Combine(logDir, $"probe_{DateTime.UtcNow:yyyyMMdd_HHmmss}.log");
			File.WriteAllText(logFile, output);
			Console.WriteLine($"\nLog saved to: {logFile}");
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"Could not save log: {ex.Message}");
		}

		return success ? 0 : 1;
	}

	static void CheckFile(StringBuilder sb, string path)
	{
		var exists = File.Exists(path);
		sb.AppendLine($"  [{(exists ? "FOUND" : "MISS ")}] {path}");
		if (exists)
		{
			try
			{
				var fi = new FileInfo(path);
				sb.AppendLine($"         Size: {fi.Length} bytes, Modified: {fi.LastWriteTimeUtc:O}");
			}
			catch { }
		}
	}
}
