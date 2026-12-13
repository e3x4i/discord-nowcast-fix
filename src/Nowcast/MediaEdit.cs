namespace Nowcast
{
    // An edit belongs to one continuous selection in the media engine.
    sealed class MediaEdit
    {
        public readonly object Selection;
        public readonly string Title, Artist, Album, PictureUrl;
        public readonly bool UseLocalPicture;

        public MediaEdit(object selection, string title, string artist, string album, string pictureUrl, bool useLocalPicture)
        {
            Selection = selection;
            Title = title;
            Artist = artist;
            Album = album;
            PictureUrl = pictureUrl;
            UseLocalPicture = useLocalPicture;
        }

        public Track Apply(Track track)
        {
            return track.WithMetadata(Title, Artist, Album);
        }
    }
}
