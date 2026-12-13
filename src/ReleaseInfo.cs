internal static class ReleaseInfo
{
	internal const int Revision = 20;

	internal const string TrayArgument = "--tray";

	internal static string StartupCommand(string exe)
	{
		return '"' + exe + '"' + " " + "--tray";
	}
}
