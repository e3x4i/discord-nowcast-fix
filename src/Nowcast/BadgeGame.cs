namespace Nowcast
{
	public sealed class BadgeGame
	{
		public string Id;

		public string Name;

		public string Executable;

		public string Arguments;

		public bool Adult;
		public string Method = "process";
		public string IconHash;
		public bool IsRpc { get { return Method == "rpc"; } }
		public string IconUrl { get { return System.Text.RegularExpressions.Regex.IsMatch(IconHash ?? "", "^[a-f0-9]{32}$") ? "https://cdn.discordapp.com/app-icons/" + Id + "/" + IconHash + ".png?size=64" : null; } }
		public string Category { get { return UiLanguage.T(IsRpc ? "RPC / консоли" : "Нативный процесс"); } }
		public string DisplayName { get { return Name; } }
		public string Subtitle { get { return Category + " · " + (Executable ?? Id); } }

		public override string ToString()
		{
			return Name;
		}
	}
}
