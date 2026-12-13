namespace Nowcast
{
	public sealed class ScheduleRule
	{
		public string PresetId;

		public int StartHour = 23;

		public int EndHour = 8;

		public bool Enabled = true;

		public bool Matches(int hour)
		{
			if (Enabled)
			{
				if (StartHour != EndHour)
				{
					if (StartHour >= EndHour)
					{
						if (hour < StartHour)
						{
							return hour < EndHour;
						}
						return true;
					}
					if (hour >= StartHour)
					{
						return hour < EndHour;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}
}
