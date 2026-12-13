namespace Nowcast
{
	public sealed class BadgeGame
	{
		public string Id;

		public string Name;

		public string Executable;

		public string Arguments;

		public bool Adult;

		public override string ToString()
		{
			return Name;
		}
	}
}
