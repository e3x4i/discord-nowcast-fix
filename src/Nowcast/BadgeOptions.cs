using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nowcast
{
	internal sealed class BadgeOptions
	{
		public bool Hours;

		public bool SkipHistory = true;

		public bool ExcludeAdult = true;

		public int Parallel = 4;

		public int HoldSeconds = 15;

		public int Limit = 100;

		public int DurationMinutes = 60;

		public List<string> Selected = new List<string>();

		internal void Validate()
		{
			if (Parallel < 1 || Parallel > 20 || HoldSeconds < 3 || HoldSeconds > 3600 || Limit < 1 || Limit > 50000 || DurationMinutes < 0 || DurationMinutes > 10080)
			{
				throw new InvalidDataException("Проверь параметры: 1–20 процессов, 3–3600 секунд, до 50 000 игр, таймер до 7 дней (0 — без таймера).");
			}
			if (Selected == null || Selected.Count > 20 || Selected.Any((string x) => string.IsNullOrWhiteSpace(x)))
			{
				throw new InvalidDataException("Выбери до 20 игр.");
			}
			if (Hours && Selected.Count == 0)
			{
				throw new InvalidDataException("Для режима часов выбери хотя бы одну игру.");
			}
		}
	}
}
