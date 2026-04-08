using NzbDrone.Common.Http;

namespace NzbDrone.Common.Cloud
{
    public interface IFeelarrCloudRequestBuilder
    {
        IHttpRequestBuilderFactory Services { get; }
        IHttpRequestBuilderFactory SkyHookTvdb { get; }
    }

    public class FeelarrCloudRequestBuilder : IFeelarrCloudRequestBuilder
    {
        public FeelarrCloudRequestBuilder()
        {
            Services = new HttpRequestBuilder("https://services.feelarr.tv/v1/")
                .CreateFactory();

            SkyHookTvdb = new HttpRequestBuilder("https://skyhook.feelarr.tv/v1/tvdb/{route}/{language}/")
                .SetSegment("language", "en")
                .CreateFactory();
        }

        public IHttpRequestBuilderFactory Services { get; }

        public IHttpRequestBuilderFactory SkyHookTvdb { get; }
    }
}
