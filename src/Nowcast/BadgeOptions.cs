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
		public bool BetaEnabled;
		public string Method = "process";
		public bool CooldownEnabled = true;
		public int CooldownBatches = 25;
		public int CooldownSeconds = 30;
		public bool Jitter;
		public int RotationMinutes = 30;

		public List<string> Selected = new List<string>();

		internal void Validate()
		{
			if ((Method != "process" && Method != "rpc" && Method != "hybrid") || CooldownBatches < 1 || CooldownBatches > 1000 || CooldownSeconds < 1 || CooldownSeconds > 3600 || RotationMinutes < 1 || RotationMinutes > 1440)
				throw new InvalidDataException("Проверь режим и интервалы перерывов.");
			if (!BetaEnabled && Method != "process") throw new InvalidDataException("Для RPC и консолей включи экспериментальный режим.");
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
