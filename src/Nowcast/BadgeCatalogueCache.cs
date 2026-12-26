using System;
using System.Collections.Generic;

namespace Nowcast
{
	internal sealed class BadgeCatalogueCache
	{
		public int Version = 2;

		public DateTime FetchedAt;

		public List<BadgeGame> Games = new List<BadgeGame>();
	}
}
