using System.Linq;
using System.Threading.Tasks;
using Requestrr.WebApi.RequestrrBot.Logging;

namespace Requestrr.WebApi.RequestrrBot.TvShows.SeasonsRequestWorkflows
{
    public class AllSeasonsRequestingWorkflow
    {
        private readonly ITvShowSearcher _searcher;
        private readonly ITvShowRequester _requester;
        private readonly ITvShowUserInterface _userInterface;
        private readonly ITvShowNotificationWorkflow _tvShowNotificationWorkflow;
        private readonly IRequestLogger _requestLogger;

        public AllSeasonsRequestingWorkflow(
            ITvShowSearcher searcher,
            ITvShowRequester requester,
            ITvShowUserInterface userInterface,
            ITvShowNotificationWorkflow tvShowNotificationWorkflow,
            IRequestLogger requestLogger)
        {
            _searcher = searcher;
            _requester = requester;
            _userInterface = userInterface;
            _tvShowNotificationWorkflow = tvShowNotificationWorkflow;
            _requestLogger = requestLogger;
        }

        public async Task HandleSelectionAsync(TvShowRequest request, TvShow tvShow, AllTvSeasons selectedSeason)
        {
            if(tvShow.AllSeasonsFullyRequested())
            {
                await _userInterface.WarnAlreadySeasonAlreadyRequestedAsync(tvShow, new FutureTvSeasons());
            }
            else
            {
                await _userInterface.DisplayTvShowDetailsForSeasonAsync(request, tvShow, selectedSeason);
            }
        }

        public async Task RequestAsync(TvShowRequest request, TvShow tvShow, AllTvSeasons selectedSeason)
        {
            var result = await _requester.RequestTvShowAsync(request, tvShow, selectedSeason);

            if (result.WasDenied)
            {
                await _userInterface.DisplayRequestDeniedForSeasonAsync(tvShow, selectedSeason);
                await _requestLogger.LogTvShowRequestAsync(request.User.UserId, request.User.Username, tvShow.Title, tvShow.TheTvDbId, "All Seasons", request.CategoryName, false, "Request denied");
            }
            else if (result.IsPending && result.RequestId.HasValue)
            {
                //Added before the messages are sent, so a quick decline can remove it again
                await NotifyForNewRequestAsync(request, tvShow);
                await _userInterface.DisplayRequestPendingForSeasonAsync(tvShow, selectedSeason, result.RequestId.Value);
                await _requestLogger.LogTvShowPendingAsync(request.User.UserId, request.User.Username, tvShow.Title, tvShow.TheTvDbId, "All Seasons", request.CategoryName, result.RequestId.Value);
            }
            else
            {
                await _userInterface.DisplayRequestSuccessForSeasonAsync(tvShow, selectedSeason);
                await NotifyForNewRequestAsync(request, tvShow);
                await _requestLogger.LogTvShowRequestAsync(request.User.UserId, request.User.Username, tvShow.Title, tvShow.TheTvDbId, "All Seasons", request.CategoryName, true);
            }
        }

        private async Task NotifyForNewRequestAsync(TvShowRequest request, TvShow tvShow)
        {
            foreach (var season in tvShow.Seasons.OfType<NormalTvSeason>().Where(x => !x.IsAvailable))
            {
                await _tvShowNotificationWorkflow.NotifyForNewRequestAsync(request.User.UserId, tvShow, season);
            }
        }
    }
}
