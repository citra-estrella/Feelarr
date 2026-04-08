using System.Collections.Generic;

namespace NzbDrone.Core.ImportLists.Feelarr
{
    public class FeelarrSeries
    {
        public string Title { get; set; }
        public string SortTitle { get; set; }
        public int TvdbId { get; set; }
        public string Overview { get; set; }
        public List<MediaCover.MediaCover> Images { get; set; }
        public bool Monitored { get; set; }
        public int Year { get; set; }
        public string TitleSlug { get; set; }
        public int QualityProfileId { get; set; }
        public int LanguageProfileId { get; set; }
        public string RootFolderPath { get; set; }
        public List<FeelarrSeason> Seasons { get; set; }
        public HashSet<int> Tags { get; set; }
    }

    public class FeelarrProfile
    {
        public string Name { get; set; }
        public int Id { get; set; }
    }

    public class FeelarrTag
    {
        public string Label { get; set; }
        public int Id { get; set; }
    }

    public class FeelarrRootFolder
    {
        public string Path { get; set; }
        public int Id { get; set; }
    }

    public class FeelarrSeason
    {
        public int SeasonNumber { get; set; }
        public bool Monitored { get; set; }
    }
}
