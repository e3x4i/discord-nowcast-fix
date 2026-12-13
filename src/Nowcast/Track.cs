namespace Nowcast
{
	internal class Track
	{
		public string App;

		public SourceInfo Source;

		public string Artist;

		public string Title;

		public string Album;

		public bool IsPlaying;

		public bool IsCurrent;

		public double Position;

		public double Duration;

		public long UpdatedAt;

		public object Thumbnail;

		private string identityKey;

        public Track WithMetadata(string title, string artist, string album)
        {
            var copy = (Track)MemberwiseClone();
            copy.identityKey = Key;
            copy.Title = title;
            copy.Artist = artist;
            copy.Album = album;
            return copy;
        }

        public string Key
		{
			get
			{
				return identityKey ?? (App + "|" + Artist + "|" + Title);
			}
		}
	}
}
