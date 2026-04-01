using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace IcuCrashRepro;

/// <summary>
/// Diagnostic utility to probe ICU native library loading behavior.
/// Mirrors the loading logic in Uno's UnicodeText.ICU.Init() to identify
/// why NativeLibrary.Load("icuuc77") might fail on some Windows machines.
/// </summary>
internal static class IcuDiagnostics
{
	private const string IcuUcLibrary = "icuuc77";
	private const string IcuDtLibrary = "icudt77";
	private const string VcRuntime = "vcruntime140";

	public static string RunFullDiagnostics()
	{
		var sb = new StringBuilder();

		sb.AppendLine("=== ICU Loading Diagnostics ===");
		sb.AppendLine($"Timestamp: {DateTime.UtcNow:O}");
		sb.AppendLine();

		AppendEnvironmentInfo(sb);
		AppendSearchPathInfo(sb);
		AppendFileExistenceChecks(sb);
		AppendDirectoryListing(sb);
		AppendNativeLoadAttempts(sb);

		sb.AppendLine("=== End Diagnostics ===");
		return sb.ToString();
	}

	private static void AppendEnvironmentInfo(StringBuilder sb)
	{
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
		sb.AppendLine($"EntryAssembly: {entryAsm?.FullName}");
#pragma warning disable IL3000
		sb.AppendLine($"EntryAssembly.Location: {entryAsm?.Location}");
#pragma warning restore IL3000

		// Check for Uno.UI assembly
		try
		{
			var unoUiAsm = Assembly.Load("Uno.UI");
#pragma warning disable IL3000
			sb.AppendLine($"Uno.UI.Location: {unoUiAsm.Location}");
#pragma warning restore IL3000
		}
		catch (Exception ex)
		{
			sb.AppendLine($"Uno.UI assembly load error: {ex.Message}");
		}
		sb.AppendLine();
	}

	private static void AppendSearchPathInfo(StringBuilder sb)
	{
		sb.AppendLine("--- Search Paths ---");

		var appDir = AppContext.BaseDirectory;
		sb.AppendLine($"ApplicationDirectory (AppContext.BaseDirectory): {appDir}");
		sb.AppendLine($"  Exists: {Directory.Exists(appDir)}");

		var entryAsm = Assembly.GetEntryAssembly();
#pragma warning disable IL3000
		var asmDir = entryAsm != null ? Path.GetDirectoryName(entryAsm.Location) : "(null)";
#pragma warning restore IL3000
		sb.AppendLine($"AssemblyDirectory: {asmDir}");
		sb.AppendLine($"  Exists: {!string.IsNullOrEmpty(asmDir) && Directory.Exists(asmDir)}");

		var system32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System));
		sb.AppendLine($"System32: {system32}");
		sb.AppendLine();
	}

	private static void AppendFileExistenceChecks(StringBuilder sb)
	{
		sb.AppendLine("--- File Existence Checks ---");
		var appDir = AppContext.BaseDirectory;

		// Check ICU libraries
		foreach (var lib in new[] { IcuUcLibrary, IcuDtLibrary })
		{
			var dllName = lib + ".dll";
			var soName = "lib" + lib + ".so";
			var dylibName = "lib" + lib + ".dylib";

			// Check in app directory
			CheckFile(sb, Path.Combine(appDir, dllName));
			CheckFile(sb, Path.Combine(appDir, soName));
			CheckFile(sb, Path.Combine(appDir, dylibName));

			// Check in runtimes subdirectories
			var runtimesDir = Path.Combine(appDir, "runtimes");
			if (Directory.Exists(runtimesDir))
			{
				foreach (var rid in Directory.GetDirectories(runtimesDir))
				{
					var nativeDir = Path.Combine(rid, "native");
					if (Directory.Exists(nativeDir))
					{
						CheckFile(sb, Path.Combine(nativeDir, dllName));
					}
				}
			}
		}

		// Check CRT on Windows
		if (OperatingSystem.IsWindows())
		{
			var system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
			CheckFile(sb, Path.Combine(system32, "vcruntime140.dll"));
			CheckFile(sb, Path.Combine(system32, "ucrtbase.dll"));
			CheckFile(sb, Path.Combine(appDir, "vcruntime140.dll"));
		}
		sb.AppendLine();
	}

	private static void CheckFile(StringBuilder sb, string path)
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

	private static void AppendDirectoryListing(StringBuilder sb)
	{
		sb.AppendLine("--- App Directory Contents ---");
		var appDir = AppContext.BaseDirectory;
		try
		{
			foreach (var file in Directory.GetFiles(appDir, "*.*"))
			{
				var fi = new FileInfo(file);
				var ext = fi.Extension.ToLowerInvariant();
				// Only list native libs and key files
				if (ext is ".dll" or ".so" or ".dylib" or ".dat" or ".exe")
				{
					sb.AppendLine($"  {fi.Name} ({fi.Length} bytes)");
				}
			}

			// Check runtimes subfolder
			var runtimesDir = Path.Combine(appDir, "runtimes");
			if (Directory.Exists(runtimesDir))
			{
				sb.AppendLine($"  runtimes/ subdirectory exists:");
				foreach (var file in Directory.GetFiles(runtimesDir, "*.*", SearchOption.AllDirectories))
				{
					var fi = new FileInfo(file);
					var relativePath = Path.GetRelativePath(appDir, file);
					sb.AppendLine($"    {relativePath} ({fi.Length} bytes)");
				}
			}
			else
			{
				sb.AppendLine("  runtimes/ subdirectory: NOT FOUND");
			}
		}
		catch (Exception ex)
		{
			sb.AppendLine($"  Error listing directory: {ex.Message}");
		}
		sb.AppendLine();
	}

	private static void AppendNativeLoadAttempts(StringBuilder sb)
	{
		sb.AppendLine("--- NativeLibrary Load Attempts ---");

		var searchFlags = new (string Name, DllImportSearchPath Flag)[]
		{
			("ApplicationDirectory", DllImportSearchPath.ApplicationDirectory),
			("AssemblyDirectory", DllImportSearchPath.AssemblyDirectory),
			("UserDirectories", DllImportSearchPath.UserDirectories),
			("System32", DllImportSearchPath.System32),
			("Combined (App+Asm+User)", DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.UserDirectories),
			("Combined+System32", DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.UserDirectories | DllImportSearchPath.System32),
		};

		var assembly = typeof(IcuDiagnostics).Assembly;

		foreach (var lib in new[] { IcuUcLibrary, IcuDtLibrary })
		{
			sb.AppendLine($"  Library: {lib}");

			// First try without any search path (default OS behavior)
			TryLoadLibrary(sb, lib, assembly, null, "Default (no search path)");

			foreach (var (name, flag) in searchFlags)
			{
				TryLoadLibrary(sb, lib, assembly, flag, name);
			}
			sb.AppendLine();
		}

		// Also try loading CRT
		if (OperatingSystem.IsWindows())
		{
			sb.AppendLine($"  Library: {VcRuntime}");
			TryLoadLibrary(sb, VcRuntime, assembly, null, "Default (no search path)");
			TryLoadLibrary(sb, VcRuntime, assembly, DllImportSearchPath.System32, "System32");
			sb.AppendLine();
		}
	}

	private static void TryLoadLibrary(StringBuilder sb, string libraryName, Assembly assembly, DllImportSearchPath? searchPath, string label)
	{
		try
		{
			IntPtr handle;
			if (searchPath.HasValue)
			{
				handle = NativeLibrary.Load(libraryName, assembly, searchPath.Value);
			}
			else
			{
				handle = NativeLibrary.Load(libraryName);
			}

			sb.AppendLine($"    [{label}] SUCCESS (handle: 0x{handle:X})");
			NativeLibrary.Free(handle);
		}
		catch (Exception ex)
		{
			sb.AppendLine($"    [{label}] FAILED: {ex.GetType().Name}: {ex.Message}");
			if (ex.InnerException != null)
			{
				sb.AppendLine($"      Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
			}
		}
	}

	public static void WriteDiagnosticsToFile(string diagnostics)
	{
		try
		{
			var logDir = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"IcuCrashRepro");
			Directory.CreateDirectory(logDir);

			var logFile = Path.Combine(logDir, $"diagnostics_{DateTime.UtcNow:yyyyMMdd_HHmmss}.log");
			File.WriteAllText(logFile, diagnostics);
			Console.WriteLine($"Diagnostics written to: {logFile}");
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"Failed to write diagnostics file: {ex.Message}");
		}
	}
}
