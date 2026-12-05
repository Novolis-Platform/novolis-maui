namespace Novolis.Maui.Map;

internal static class MapViewTileRefreshScheduler
{
    internal static async Task RunAsync(MapView view, CancellationTokenSource schedule)
    {
        try
        {
            while (!schedule.IsCancellationRequested)
            {
                if (!await WaitForQuietWindowAsync(view, schedule))
                    continue;

                if (view.InteractionDepth > 0)
                    continue;

                var refreshRevision = view.ReadRefreshRevision();
                await view.RefreshTilesAsync(schedule.Token);
                if (schedule.IsCancellationRequested)
                    return;

                if (view.ShouldEndSchedule(refreshRevision))
                    return;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            view.CompleteRefreshSchedule(schedule);
        }
    }

    static async Task<bool> WaitForQuietWindowAsync(MapView view, CancellationTokenSource schedule)
    {
        if (view.TakeRefreshImmediateRequest())
            return true;

        var quietRevision = view.ReadRefreshRevision();
        while (true)
        {
            await Task.Delay(MapView.TileRefreshDebounce, schedule.Token);
            if (view.RefreshImmediateRequested)
                return true;

            var revision = view.ReadRefreshRevision();
            if (revision == quietRevision)
                return true;

            quietRevision = revision;
        }
    }
}