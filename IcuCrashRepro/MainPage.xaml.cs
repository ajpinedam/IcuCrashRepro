using Windows.ApplicationModel.DataTransfer;

namespace IcuCrashRepro;

public sealed partial class MainPage : Page
{
	private string _lastDiagnostics = string.Empty;

	public MainPage()
	{
		this.InitializeComponent();

		// Auto-run diagnostics on load
		this.Loaded += (s, e) => RunDiagnostics();
	}

	private void OnRunDiagnostics(object sender, RoutedEventArgs e) => RunDiagnostics();

	private void RunDiagnostics()
	{
		try
		{
			_lastDiagnostics = IcuDiagnostics.RunFullDiagnostics();
			DiagnosticsOutput.Text = _lastDiagnostics;
			SaveButton.IsEnabled = true;
			CopyButton.IsEnabled = true;
		}
		catch (Exception ex)
		{
			_lastDiagnostics = $"Error running diagnostics: {ex}";
			DiagnosticsOutput.Text = _lastDiagnostics;
		}
	}

	private void OnSaveToFile(object sender, RoutedEventArgs e)
	{
		IcuDiagnostics.WriteDiagnosticsToFile(_lastDiagnostics);
		DiagnosticsOutput.Text = _lastDiagnostics + "\n\n[Saved to %LOCALAPPDATA%/IcuCrashRepro/]";
	}

	private void OnCopyToClipboard(object sender, RoutedEventArgs e)
	{
		var dp = new DataPackage();
		dp.SetText(_lastDiagnostics);
		Clipboard.SetContent(dp);
		DiagnosticsOutput.Text = _lastDiagnostics + "\n\n[Copied to clipboard]";
	}
}
