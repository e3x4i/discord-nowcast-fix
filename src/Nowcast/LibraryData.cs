using System.Collections.Generic;

namespace Nowcast
{
	internal sealed class LibraryData
	{
		public List<Preset> Presets = new List<Preset>();

		public List<AppRule> Applications = new List<AppRule>();

		public List<ScheduleRule> Schedules = new List<ScheduleRule>();
	}
}
