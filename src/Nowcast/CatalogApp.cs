namespace Nowcast
{
	internal sealed class CatalogApp
	{
		public readonly string Id;

		public readonly string Name;

		public readonly string Category;

		public readonly string[] Processes;

		public CatalogApp(string id, string name, string category, string processes)
		{
			Id = id;
			Name = name;
			Category = category;
			Processes = processes.Split('|');
		}

		public override string ToString()
		{
			return Name;
		}
	}
}
