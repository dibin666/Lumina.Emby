using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Services;
using StrmAssistant.IntroSkip;
using StrmAssistant.Search;

namespace StrmAssistant.Api
{
    [Route("/StrmAssistant/Status", "GET", Summary = "Get StrmAssistant search index and intro detection status")]
    public sealed class GetStrmAssistantStatusRequest : IReturn<StrmAssistantStatusResponse>
    {
    }

    [Route("/StrmAssistant/Search/Rebuild", "POST", Summary = "Trigger full Chinese search index rebuild")]
    public sealed class RebuildSearchRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/StrmAssistant/Intro/Start", "POST", Summary = "Start multi-threaded intro/outro detection")]
    public sealed class StartIntroDetectionRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/StrmAssistant/Intro/Stop", "POST", Summary = "Stop active intro/outro detection")]
    public sealed class StopIntroDetectionRequest : IReturn<ActionAckResponse>
    {
    }

    public sealed class ActionAckResponse
    {
        public bool Accepted { get; set; }
        public string Message { get; set; }
    }

    public sealed class StrmAssistantStatusResponse
    {
        public SearchIndexStats Search { get; set; }
        public OverallProgressSnapshot Detection { get; set; }
    }

    public sealed class StrmAssistantApiService : IService
    {
        public StrmAssistantStatusResponse Get(GetStrmAssistantStatusRequest request)
        {
            var plugin = Plugin.Instance;
            return new StrmAssistantStatusResponse
            {
                Search = plugin?.SearchIndexService?.GetStats() ?? new SearchIndexStats(),
                Detection = plugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot() ?? new OverallProgressSnapshot()
            };
        }

        public ActionAckResponse Post(RebuildSearchRequest request)
        {
            var svc = Plugin.Instance?.SearchIndexService;
            if (svc == null)
            {
                return new ActionAckResponse { Accepted = false, Message = "SearchIndexService not ready" };
            }

            _ = Task.Run(() => svc.RebuildFullIndexAsync(null, CancellationToken.None));
            return new ActionAckResponse { Accepted = true, Message = "Rebuild started" };
        }

        public ActionAckResponse Post(StartIntroDetectionRequest request)
        {
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null)
            {
                return new ActionAckResponse { Accepted = false, Message = "IntroDetectionEngine not ready" };
            }

            engine.StartBackgroundRun();
            return new ActionAckResponse { Accepted = true, Message = "Detection started" };
        }

        public ActionAckResponse Post(StopIntroDetectionRequest request)
        {
            Plugin.Instance?.IntroDetectionEngine?.CancelActiveRun();
            return new ActionAckResponse { Accepted = true, Message = "Cancellation requested" };
        }
    }
}
