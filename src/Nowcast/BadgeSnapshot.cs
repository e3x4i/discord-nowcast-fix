namespace Nowcast
{
	internal sealed class BadgeSnapshot
	{
		public readonly string State;

		public readonly string Message;

		public readonly string[] Active;

		public readonly int[] ProcessIds;

		public readonly int Completed;

		public readonly int Total;

		public readonly int Failed;

		public readonly double Elapsed;

		public readonly double Remaining;

		public BadgeSnapshot(string state, string message, string[] active, int[] ids, int completed, int total, int failed, double elapsed, double remaining)
		{
			State = state;
			Message = message;
			Active = active;
			ProcessIds = ids;
			Completed = completed;
			Total = total;
			Failed = failed;
			Elapsed = elapsed;
			Remaining = remaining;
		}
	}
}
