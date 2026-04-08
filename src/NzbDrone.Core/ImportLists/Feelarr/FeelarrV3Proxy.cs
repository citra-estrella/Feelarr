using System;
using System.Collections.Generic;
using System.Net;
using FluentValidation.Results;
using Newtonsoft.Json;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.ImportLists.Feelarr
{
    public interface IFeelarrV3Proxy
    {
        List<FeelarrSeries> GetSeries(FeelarrSettings settings);
        List<FeelarrProfile> GetQualityProfiles(FeelarrSettings settings);
        List<FeelarrProfile> GetLanguageProfiles(FeelarrSettings settings);
        List<FeelarrRootFolder> GetRootFolders(FeelarrSettings settings);
        List<FeelarrTag> GetTags(FeelarrSettings settings);
        ValidationFailure Test(FeelarrSettings settings);
    }

    public class FeelarrV3Proxy : IFeelarrV3Proxy
    {
        private readonly IHttpClient _httpClient;
        private readonly Logger _logger;
        private readonly ILocalizationService _localizationService;

        public FeelarrV3Proxy(IHttpClient httpClient, ILocalizationService localizationService, Logger logger)
        {
            _httpClient = httpClient;
            _localizationService = localizationService;
            _logger = logger;
        }

        public List<FeelarrSeries> GetSeries(FeelarrSettings settings)
        {
            return Execute<FeelarrSeries>("/api/v3/series", settings);
        }

        public List<FeelarrProfile> GetQualityProfiles(FeelarrSettings settings)
        {
            return Execute<FeelarrProfile>("/api/v3/qualityprofile", settings);
        }

        public List<FeelarrProfile> GetLanguageProfiles(FeelarrSettings settings)
        {
            return Execute<FeelarrProfile>("/api/v3/languageprofile", settings);
        }

        public List<FeelarrRootFolder> GetRootFolders(FeelarrSettings settings)
        {
            return Execute<FeelarrRootFolder>("api/v3/rootfolder", settings);
        }

        public List<FeelarrTag> GetTags(FeelarrSettings settings)
        {
            return Execute<FeelarrTag>("/api/v3/tag", settings);
        }

        public ValidationFailure Test(FeelarrSettings settings)
        {
            try
            {
                GetSeries(settings);
            }
            catch (HttpException ex)
            {
                if (ex.Response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error(ex, "API Key is invalid");
                    return new ValidationFailure("ApiKey", _localizationService.GetLocalizedString("ImportListsValidationInvalidApiKey"));
                }

                if (ex.Response.HasHttpRedirect)
                {
                    _logger.Error(ex, "Feelarr returned redirect and is invalid");
                    return new ValidationFailure("BaseUrl", _localizationService.GetLocalizedString("ImportListsFeelarrValidationInvalidUrl"));
                }

                _logger.Error(ex, "Unable to connect to import list.");
                return new ValidationFailure(string.Empty, _localizationService.GetLocalizedString("ImportListsValidationUnableToConnectException", new Dictionary<string, object> { { "exceptionMessage", ex.Message } }));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to connect to import list.");
                return new ValidationFailure(string.Empty, _localizationService.GetLocalizedString("ImportListsValidationUnableToConnectException", new Dictionary<string, object> { { "exceptionMessage", ex.Message } }));
            }

            return null;
        }

        private List<TResource> Execute<TResource>(string resource, FeelarrSettings settings)
        {
            if (settings.BaseUrl.IsNullOrWhiteSpace() || settings.ApiKey.IsNullOrWhiteSpace())
            {
                return new List<TResource>();
            }

            var baseUrl = settings.BaseUrl.TrimEnd('/');

            var request = new HttpRequestBuilder(baseUrl).Resource(resource)
                .Accept(HttpAccept.Json)
                .SetHeader("X-Api-Key", settings.ApiKey)
                .Build();

            var response = _httpClient.Get(request);

            if ((int)response.StatusCode >= 300)
            {
                throw new HttpException(response);
            }

            var results = JsonConvert.DeserializeObject<List<TResource>>(response.Content);

            return results;
        }
    }
}
