namespace Nowcast
{
	public sealed class AppRule
	{
		public string Process = "Code";

		public string Name = "VS Code";

		public bool Enabled = true;

		public override string ToString()
		{
			return (Enabled ? "● " : "○ ") + Name + "  ·  " + Process;
		}
	}
}
