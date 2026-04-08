using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Processes;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.HealthCheck;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Tags;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.CustomScript
{
    public class CustomScript : NotificationBase<CustomScriptSettings>
    {
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IConfigService _configService;
        private readonly IDiskProvider _diskProvider;
        private readonly IProcessProvider _processProvider;
        private readonly ITagRepository _tagRepository;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public CustomScript(IConfigFileProvider configFileProvider,
            IConfigService configService,
            IDiskProvider diskProvider,
            IProcessProvider processProvider,
            ITagRepository tagRepository,
            ILocalizationService localizationService,
            Logger logger)
        {
            _configFileProvider = configFileProvider;
            _configService = configService;
            _diskProvider = diskProvider;
            _processProvider = processProvider;
            _tagRepository = tagRepository;
            _localizationService = localizationService;
            _logger = logger;
        }

        public override string Name => _localizationService.GetLocalizedString("NotificationsCustomScriptSettingsName");

        public override string Link => "https://wiki.servarr.com/feelarr/settings#connections";

        public override ProviderMessage Message => new ProviderMessage(_localizationService.GetLocalizedString("NotificationsCustomScriptSettingsProviderMessage", new Dictionary<string, object> { { "eventTypeTest", "Test" } }), ProviderMessageType.Warning);

        public override void OnGrab(GrabMessage message)
        {
            var series = message.Series;
            var remoteEpisode = message.Episode;
            var releaseGroup = remoteEpisode.ParsedEpisodeInfo.ReleaseGroup;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "Grab");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_Release_EpisodeCount", remoteEpisode.Episodes.Count.ToString());
            environmentVariables.Add("Feelarr_Release_SeasonNumber", remoteEpisode.Episodes.First().SeasonNumber.ToString());
            environmentVariables.Add("Feelarr_Release_EpisodeNumbers", string.Join(",", remoteEpisode.Episodes.Select(e => e.EpisodeNumber)));
            environmentVariables.Add("Feelarr_Release_AbsoluteEpisodeNumbers", string.Join(",", remoteEpisode.Episodes.Select(e => e.AbsoluteEpisodeNumber)));
            environmentVariables.Add("Feelarr_Release_EpisodeAirDates", string.Join(",", remoteEpisode.Episodes.Select(e => e.AirDate)));
            environmentVariables.Add("Feelarr_Release_EpisodeAirDatesUtc", string.Join(",", remoteEpisode.Episodes.Select(e => e.AirDateUtc)));
            environmentVariables.Add("Feelarr_Release_EpisodeTitles", string.Join("|", remoteEpisode.Episodes.Select(e => e.Title)));
            environmentVariables.Add("Feelarr_Release_EpisodeOverviews", string.Join("|", remoteEpisode.Episodes.Select(e => e.Overview)));
            environmentVariables.Add("Feelarr_Release_Title", remoteEpisode.Release.Title);
            environmentVariables.Add("Feelarr_Release_Indexer", remoteEpisode.Release.Indexer ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_Size", remoteEpisode.Release.Size.ToString());
            environmentVariables.Add("Feelarr_Release_Quality", remoteEpisode.ParsedEpisodeInfo.Quality.Quality.Name);
            environmentVariables.Add("Feelarr_Release_QualityVersion", remoteEpisode.ParsedEpisodeInfo.Quality.Revision.Version.ToString());
            environmentVariables.Add("Feelarr_Release_ReleaseGroup", releaseGroup ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_IndexerFlags", remoteEpisode.Release.IndexerFlags.ToString());
            environmentVariables.Add("Feelarr_Download_Client", message.DownloadClientName ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Client_Type", message.DownloadClientType ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Id", message.DownloadId ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_CustomFormat", string.Join("|", remoteEpisode.CustomFormats));
            environmentVariables.Add("Feelarr_Release_CustomFormatScore", remoteEpisode.CustomFormatScore.ToString());
            environmentVariables.Add("Feelarr_Release_ReleaseType", remoteEpisode.ParsedEpisodeInfo.ReleaseType.ToString());

            ExecuteScript(environmentVariables);
        }

        public override void OnDownload(DownloadMessage message)
        {
            var series = message.Series;
            var episodeFile = message.EpisodeFile;
            var sourcePath = message.SourcePath;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "Download");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_IsUpgrade", message.OldFiles.Any().ToString());
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_EpisodeFile_Id", episodeFile.Id.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeCount", episodeFile.Episodes.Value.Count.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_RelativePath", episodeFile.RelativePath);
            environmentVariables.Add("Feelarr_EpisodeFile_Path", Path.Combine(series.Path, episodeFile.RelativePath));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeIds", string.Join(",", episodeFile.Episodes.Value.Select(e => e.Id)));
            environmentVariables.Add("Feelarr_EpisodeFile_SeasonNumber", episodeFile.SeasonNumber.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeNumbers", string.Join(",", episodeFile.Episodes.Value.Select(e => e.EpisodeNumber)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDates", string.Join(",", episodeFile.Episodes.Value.Select(e => e.AirDate)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDatesUtc", string.Join(",", episodeFile.Episodes.Value.Select(e => e.AirDateUtc)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeTitles", string.Join("|", episodeFile.Episodes.Value.Select(e => e.Title)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeOverviews", string.Join("|", episodeFile.Episodes.Value.Select(e => e.Overview)));
            environmentVariables.Add("Feelarr_EpisodeFile_Quality", episodeFile.Quality.Quality.Name);
            environmentVariables.Add("Feelarr_EpisodeFile_QualityVersion", episodeFile.Quality.Revision.Version.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_ReleaseGroup", episodeFile.ReleaseGroup ?? string.Empty);
            environmentVariables.Add("Feelarr_EpisodeFile_SceneName", episodeFile.SceneName ?? string.Empty);
            environmentVariables.Add("Feelarr_EpisodeFile_SourcePath", sourcePath);
            environmentVariables.Add("Feelarr_EpisodeFile_SourceFolder", Path.GetDirectoryName(sourcePath));
            environmentVariables.Add("Feelarr_Download_Client", message.DownloadClientInfo?.Name ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Client_Type", message.DownloadClientInfo?.Type ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Id", message.DownloadId ?? string.Empty);
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_AudioChannels", MediaInfoFormatter.FormatAudioChannels(episodeFile.MediaInfo).ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_AudioCodec", MediaInfoFormatter.FormatAudioCodec(episodeFile.MediaInfo, null));
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_AudioLanguages", episodeFile.MediaInfo.AudioLanguages.Distinct().ConcatToString(" / "));
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_Languages", episodeFile.MediaInfo.AudioLanguages.ConcatToString(" / "));
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_Height", episodeFile.MediaInfo.Height.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_Width", episodeFile.MediaInfo.Width.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_Subtitles", episodeFile.MediaInfo.Subtitles.ConcatToString(" / "));
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_VideoCodec", MediaInfoFormatter.FormatVideoCodec(episodeFile.MediaInfo, null));
            environmentVariables.Add("Feelarr_EpisodeFile_MediaInfo_VideoDynamicRangeType", MediaInfoFormatter.FormatVideoDynamicRangeType(episodeFile.MediaInfo));
            environmentVariables.Add("Feelarr_EpisodeFile_CustomFormat", string.Join("|", message.EpisodeInfo.CustomFormats));
            environmentVariables.Add("Feelarr_EpisodeFile_CustomFormatScore", message.EpisodeInfo.CustomFormatScore.ToString());
            environmentVariables.Add("Feelarr_Release_Indexer", message.Release?.Indexer);
            environmentVariables.Add("Feelarr_Release_Size", message.Release?.Size.ToString());
            environmentVariables.Add("Feelarr_Release_Title", message.Release?.Title);
            environmentVariables.Add("Feelarr_Release_ReleaseType", message.Release?.ReleaseType.ToString() ?? string.Empty);

            if (message.OldFiles.Any())
            {
                environmentVariables.Add("Feelarr_DeletedRelativePaths", string.Join("|", message.OldFiles.Select(e => e.EpisodeFile.RelativePath)));
                environmentVariables.Add("Feelarr_DeletedPaths", string.Join("|", message.OldFiles.Select(e => Path.Combine(series.Path, e.EpisodeFile.RelativePath))));
                environmentVariables.Add("Feelarr_DeletedDateAdded", string.Join("|", message.OldFiles.Select(e => e.EpisodeFile.DateAdded)));
                environmentVariables.Add("Feelarr_DeletedRecycleBinPaths", string.Join("|", message.OldFiles.Select(e => e.RecycleBinPath ?? string.Empty)));
            }

            ExecuteScript(environmentVariables);
        }

        public override void OnImportComplete(ImportCompleteMessage message)
        {
            var series = message.Series;
            var episodes = message.Episodes;
            var episodeFiles = message.EpisodeFiles;
            var sourcePath = message.SourcePath;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "Download");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_EpisodeFile_Ids", string.Join("|", episodeFiles.Select(f => f.Id)));
            environmentVariables.Add("Feelarr_EpisodeFile_Count", message.EpisodeFiles.Count.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_RelativePaths", string.Join("|", episodeFiles.Select(f => f.RelativePath)));
            environmentVariables.Add("Feelarr_EpisodeFile_Paths", string.Join("|", episodeFiles.Select(f => Path.Combine(series.Path, f.RelativePath))));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeIds", string.Join(",", episodes.Select(e => e.Id)));
            environmentVariables.Add("Feelarr_EpisodeFile_SeasonNumber", episodes.First().SeasonNumber.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeNumbers", string.Join(",", episodes.Select(e => e.EpisodeNumber)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDates", string.Join(",", episodes.Select(e => e.AirDate)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDatesUtc", string.Join(",", episodes.Select(e => e.AirDateUtc)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeTitles", string.Join("|", episodes.Select(e => e.Title)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeOverviews", string.Join("|", episodes.Select(e => e.Overview)));
            environmentVariables.Add("Feelarr_EpisodeFile_Qualities", string.Join("|", episodeFiles.Select(f => f.Quality.Quality.Name)));
            environmentVariables.Add("Feelarr_EpisodeFile_QualityVersions", string.Join("|", episodeFiles.Select(f => f.Quality.Revision.Version)));
            environmentVariables.Add("Feelarr_EpisodeFile_ReleaseGroups", string.Join("|", episodeFiles.Select(f => f.ReleaseGroup)));
            environmentVariables.Add("Feelarr_EpisodeFile_SceneNames", string.Join("|", episodeFiles.Select(f => f.SceneName)));
            environmentVariables.Add("Feelarr_Download_Client", message.DownloadClientInfo?.Name ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Client_Type", message.DownloadClientInfo?.Type ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Id", message.DownloadId ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_Group", message.ReleaseGroup ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_Quality", message.ReleaseQuality.Quality.Name);
            environmentVariables.Add("Feelarr_Release_QualityVersion", message.ReleaseQuality.Revision.Version.ToString());
            environmentVariables.Add("Feelarr_Release_Indexer", message.Release?.Indexer ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_Size", message.Release?.Size.ToString() ?? string.Empty);
            environmentVariables.Add("Feelarr_Release_Title", message.Release?.Title ?? string.Empty);

            // Prefer the release type from the release, otherwise use the first imported file (useful for untracked manual imports)
            environmentVariables.Add("Feelarr_Release_ReleaseType", message.Release == null ? message.EpisodeFiles.First().ReleaseType.ToString() : message.Release.ReleaseType.ToString());
            environmentVariables.Add("Feelarr_SourcePath", sourcePath);
            environmentVariables.Add("Feelarr_SourceFolder", Path.GetDirectoryName(sourcePath));
            environmentVariables.Add("Feelarr_DestinationPath", message.DestinationPath);
            environmentVariables.Add("Feelarr_DestinationFolder", Path.GetDirectoryName(message.DestinationPath));

            ExecuteScript(environmentVariables);
        }

        public override void OnRename(Series series, List<RenamedEpisodeFile> renamedFiles)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "Rename");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_EpisodeFile_Ids", string.Join(",", renamedFiles.Select(e => e.EpisodeFile.Id)));
            environmentVariables.Add("Feelarr_EpisodeFile_RelativePaths", string.Join("|", renamedFiles.Select(e => e.EpisodeFile.RelativePath)));
            environmentVariables.Add("Feelarr_EpisodeFile_Paths", string.Join("|", renamedFiles.Select(e => Path.Combine(series.Path, e.EpisodeFile.RelativePath))));
            environmentVariables.Add("Feelarr_EpisodeFile_PreviousRelativePaths", string.Join("|", renamedFiles.Select(e => e.PreviousRelativePath)));
            environmentVariables.Add("Feelarr_EpisodeFile_PreviousPaths", string.Join("|", renamedFiles.Select(e => e.PreviousPath)));

            ExecuteScript(environmentVariables);
        }

        public override void OnEpisodeFileDelete(EpisodeDeleteMessage deleteMessage)
        {
            var series = deleteMessage.Series;
            var episodeFile = deleteMessage.EpisodeFile;

            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "EpisodeFileDelete");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_EpisodeFile_DeleteReason", deleteMessage.Reason.ToString());
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_EpisodeFile_Id", episodeFile.Id.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeCount", episodeFile.Episodes.Value.Count.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_RelativePath", episodeFile.RelativePath);
            environmentVariables.Add("Feelarr_EpisodeFile_Path", Path.Combine(series.Path, episodeFile.RelativePath));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeIds", string.Join(",", episodeFile.Episodes.Value.Select(e => e.Id)));
            environmentVariables.Add("Feelarr_EpisodeFile_SeasonNumber", episodeFile.SeasonNumber.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeNumbers", string.Join(",", episodeFile.Episodes.Value.Select(e => e.EpisodeNumber)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDates", string.Join(",", episodeFile.Episodes.Value.Select(e => e.AirDate)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeAirDatesUtc", string.Join(",", episodeFile.Episodes.Value.Select(e => e.AirDateUtc)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeTitles", string.Join("|", episodeFile.Episodes.Value.Select(e => e.Title)));
            environmentVariables.Add("Feelarr_EpisodeFile_EpisodeOverviews", string.Join("|", episodeFile.Episodes.Value.Select(e => e.Overview)));
            environmentVariables.Add("Feelarr_EpisodeFile_Quality", episodeFile.Quality.Quality.Name);
            environmentVariables.Add("Feelarr_EpisodeFile_QualityVersion", episodeFile.Quality.Revision.Version.ToString());
            environmentVariables.Add("Feelarr_EpisodeFile_ReleaseGroup", episodeFile.ReleaseGroup ?? string.Empty);
            environmentVariables.Add("Feelarr_EpisodeFile_SceneName", episodeFile.SceneName ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnSeriesAdd(SeriesAddMessage message)
        {
            var series = message.Series;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "SeriesAdd");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));

            ExecuteScript(environmentVariables);
        }

        public override void OnSeriesDelete(SeriesDeleteMessage deleteMessage)
        {
            var series = deleteMessage.Series;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "SeriesDelete");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series.OriginalLanguage).ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series.Genres));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_Series_DeletedFiles", deleteMessage.DeletedFiles.ToString());

            ExecuteScript(environmentVariables);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "HealthIssue");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Health_Issue_Level", Enum.GetName(typeof(HealthCheckResult), healthCheck.Type));
            environmentVariables.Add("Feelarr_Health_Issue_Message", healthCheck.Message);
            environmentVariables.Add("Feelarr_Health_Issue_Type", healthCheck.Source.Name);
            environmentVariables.Add("Feelarr_Health_Issue_Wiki", healthCheck.WikiUrl.ToString() ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "HealthRestored");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Health_Restored_Level", Enum.GetName(typeof(HealthCheckResult), previousCheck.Type));
            environmentVariables.Add("Feelarr_Health_Restored_Message", previousCheck.Message);
            environmentVariables.Add("Feelarr_Health_Restored_Type", previousCheck.Source.Name);
            environmentVariables.Add("Feelarr_Health_Restored_Wiki", previousCheck.WikiUrl.ToString() ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "ApplicationUpdate");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Update_Message", updateMessage.Message);
            environmentVariables.Add("Feelarr_Update_NewVersion", updateMessage.NewVersion.ToString());
            environmentVariables.Add("Feelarr_Update_PreviousVersion", updateMessage.PreviousVersion.ToString());

            ExecuteScript(environmentVariables);
        }

        public override void OnManualInteractionRequired(ManualInteractionRequiredMessage message)
        {
            var series = message.Series;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Feelarr_EventType", "ManualInteractionRequired");
            environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Feelarr_Series_Id", series?.Id.ToString());
            environmentVariables.Add("Feelarr_Series_Title", series?.Title);
            environmentVariables.Add("Feelarr_Series_TitleSlug", series?.TitleSlug);
            environmentVariables.Add("Feelarr_Series_Path", series?.Path);
            environmentVariables.Add("Feelarr_Series_TvdbId", series?.TvdbId.ToString());
            environmentVariables.Add("Feelarr_Series_TvMazeId", series?.TvMazeId.ToString());
            environmentVariables.Add("Feelarr_Series_TmdbId", series?.TmdbId.ToString());
            environmentVariables.Add("Feelarr_Series_ImdbId", series?.ImdbId ?? string.Empty);
            environmentVariables.Add("Feelarr_Series_Type", series?.SeriesType.ToString());
            environmentVariables.Add("Feelarr_Series_Year", series?.Year.ToString());
            environmentVariables.Add("Feelarr_Series_OriginalLanguage", IsoLanguages.Get(series?.OriginalLanguage)?.ThreeLetterCode);
            environmentVariables.Add("Feelarr_Series_Genres", string.Join("|", series?.Genres ?? new List<string>()));
            environmentVariables.Add("Feelarr_Series_Tags", string.Join("|", GetTagLabels(series)));
            environmentVariables.Add("Feelarr_Download_Client", message.DownloadClientInfo?.Name ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Client_Type", message.DownloadClientInfo?.Type ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Id", message.DownloadId ?? string.Empty);
            environmentVariables.Add("Feelarr_Download_Size", message.TrackedDownload.DownloadItem.TotalSize.ToString());
            environmentVariables.Add("Feelarr_Download_Title", message.TrackedDownload.DownloadItem.Title);

            ExecuteScript(environmentVariables);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            if (!_diskProvider.FileExists(Settings.Path))
            {
                failures.Add(new NzbDroneValidationFailure("Path", _localizationService.GetLocalizedString("NotificationsCustomScriptValidationFileDoesNotExist")));
            }

            if (failures.Empty())
            {
                try
                {
                    var environmentVariables = new StringDictionary();
                    environmentVariables.Add("Feelarr_EventType", "Test");
                    environmentVariables.Add("Feelarr_InstanceName", _configFileProvider.InstanceName);
                    environmentVariables.Add("Feelarr_ApplicationUrl", _configService.ApplicationUrl);

                    var processOutput = ExecuteScript(environmentVariables);

                    if (processOutput.ExitCode != 0)
                    {
                        failures.Add(new NzbDroneValidationFailure(string.Empty, $"Script exited with code: {processOutput.ExitCode}"));
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error(ex);
                    failures.Add(new NzbDroneValidationFailure(string.Empty, ex.Message));
                }
            }

            return new ValidationResult(failures);
        }

        private ProcessOutput ExecuteScript(StringDictionary environmentVariables)
        {
            _logger.Debug("Executing external script: {0}", Settings.Path);

            var processOutput = _processProvider.StartAndCapture(Settings.Path, Settings.Arguments, environmentVariables);

            _logger.Debug("Executed external script: {0} - Status: {1}", Settings.Path, processOutput.ExitCode);
            _logger.Debug("Script Output: \r\n{0}", string.Join("\r\n", processOutput.Lines));

            return processOutput;
        }

        private bool ValidatePathParent(string possibleParent, string path)
        {
            return possibleParent.IsParentPath(path);
        }

        private List<string> GetTagLabels(Series series)
        {
            if (series == null)
            {
                return null;
            }

            return _tagRepository.GetTags(series.Tags)
                .Select(s => s.Label)
                .Where(l => l.IsNotNullOrWhiteSpace())
                .OrderBy(l => l)
                .ToList();
        }
    }
}
