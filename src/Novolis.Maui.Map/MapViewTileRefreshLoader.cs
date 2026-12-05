using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewTileRefreshLoader
{
    internal static async Task RefreshVisibleAsync(MapView view, CancellationToken cancellationToken)
    {
        var source = view.TileSource;
        if (source is null || !view.TileLoadingEnabled || !view.HasValidMapSize())
            return;

        var generation = view.StartTileRefreshCycle(cancellationToken, out var token);
        view.MarkTileRefreshLoading();
        try
        {
            var keys = view.GetVisibleTileKeys();
            var candidates = view.SelectTilesNeedingRefresh(keys);
            var outcome = await LoadCandidatesAsync(view, source, generation, keys, candidates, token);
            if (!outcome.AcceptResults)
                return;

            view.TrimTilesAfterRefresh(keys);
            view.SetTileRefreshErrorMessage(keys, outcome.FailedCount);
        }
        catch (OperationCanceledException) when (view.ShouldRecordRefreshCancellation(generation))
        {
            view.PerformanceCounters.RecordRefreshCancellation();
        }
        catch (Exception exception) when (view.IsTileRefreshCurrent(source, generation))
        {
            view.SetTileRefreshLoadException(exception.Message);
        }
        finally
        {
            view.CompleteTileRefreshCycle(generation);
        }
    }

    static async Task<LoadOutcome> LoadCandidatesAsync(
        MapView view,
        IMapRasterSource source,
        long generation,
        IReadOnlyList<MapTileKey> visibleKeys,
        IReadOnlyList<MapTileKey> candidates,
        CancellationToken token)
    {
        var failed = 0;
        var acceptResults = true;
        var pending = candidates
            .Select(key => view.LoadDecodedTileAsync(source, key, token))
            .ToList();
        while (pending.Count > 0)
        {
            var completed = await Task.WhenAny(pending);
            pending.Remove(completed);
            var result = await completed;
            if (!view.TryStoreDecodedTile(source, generation, result, token))
            {
                acceptResults = false;
                view.DisposeDecodedImage(result.Image);
                continue;
            }

            if (result.Image is null)
            {
                if (result.Failed)
                    failed++;
                continue;
            }

            view.StoreDecodedTile(result);
            view.TrimTilesAfterRefresh(visibleKeys);
            view.InvalidateMap();
        }

        return new LoadOutcome(acceptResults, failed);
    }

    readonly record struct LoadOutcome(bool AcceptResults, int FailedCount);
}