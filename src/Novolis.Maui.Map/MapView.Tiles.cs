using Microsoft.Maui.Graphics.Platform;
using Novolis.IO.Maps;
using GraphicsImage = Microsoft.Maui.Graphics.IImage;

namespace Novolis.Maui.Map;

public sealed partial class MapView
{
    const int MaximumConcurrentTileRequests = 6;
    static readonly TimeSpan TileRefreshDebounce = TimeSpan.FromMilliseconds(90);

    readonly MapTileCache<GraphicsImage> _tiles = new();
    readonly HashSet<MapTileKey> _staleTiles = new();
    readonly SemaphoreSlim _tileRequestGate = new(MaximumConcurrentTileRequests);

    CancellationTokenSource? _tileRefreshCancellation;
    CancellationTokenSource? _refreshScheduleCancellation;
    Task? _refreshScheduleTask;

    long _tileRefreshGeneration;
    long _refreshRevision;
    bool _refreshImmediateRequested;

    /// <summary>Returns exactly the tile keys intersecting the current viewport.</summary>
    public IReadOnlyList<MapTileKey> GetVisibleTileKeys()
    {
        PerformanceCounters.RecordVisibleTileCalculation();
        return HasValidSize()
            ? WebMercatorTiles.VisibleTiles(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height)
            : [];
    }

    /// <summary>Requests an immediate tile refresh after a provider or network failure.</summary>
    public void RetryTiles()
    {
        ErrorMessage = null;
        InvalidateMap();
        QueueTileRefresh(immediate: true);
    }

    /// <summary>Releases decoded tile images currently held by this view.</summary>
    public void ClearTiles()
    {
        Interlocked.Increment(ref _tileRefreshGeneration);
        _tileRefreshCancellation?.Cancel();
        ErrorMessage = null;
        DisposeTiles();
        InvalidateMap();
    }

    void QueueTileRefresh(bool immediate = false)
    {
        if (TileSource is null
            || !TileLoadingEnabled
            || !HasValidSize()
            || Handler is null)
            return;

        Interlocked.Increment(ref _refreshRevision);
        if (immediate)
            _refreshImmediateRequested = true;

        if (_refreshScheduleTask is not null)
            return;

        var schedule = new CancellationTokenSource();
        _refreshScheduleCancellation = schedule;
        var task = ScheduleTileRefreshAsync(schedule);
        if (ReferenceEquals(_refreshScheduleCancellation, schedule))
            _refreshScheduleTask = task;
    }

    async Task ScheduleTileRefreshAsync(CancellationTokenSource schedule)
    {
        try
        {
            while (!schedule.IsCancellationRequested)
            {
                var immediate = _refreshImmediateRequested;
                _refreshImmediateRequested = false;
                if (!immediate)
                {
                    var quietRevision = Volatile.Read(ref _refreshRevision);
                    while (true)
                    {
                        await Task.Delay(TileRefreshDebounce, schedule.Token);
                        if (_refreshImmediateRequested)
                            break;

                        var revision = Volatile.Read(ref _refreshRevision);
                        if (revision == quietRevision)
                            break;

                        quietRevision = revision;
                    }
                }

                if (_interactionDepth > 0)
                    continue;

                var refreshRevision = Volatile.Read(ref _refreshRevision);
                await RefreshTilesAsync(schedule.Token);
                if (schedule.IsCancellationRequested)
                    return;

                if (refreshRevision == Volatile.Read(ref _refreshRevision)
                    && !_refreshImmediateRequested)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_refreshScheduleCancellation, schedule))
            {
                _refreshScheduleCancellation = null;
                _refreshScheduleTask = null;
                _refreshImmediateRequested = false;
            }
            schedule.Dispose();
        }
    }

    void StopRefreshSchedule()
    {
        var schedule = _refreshScheduleCancellation;
        _refreshScheduleCancellation = null;
        _refreshScheduleTask = null;
        _refreshImmediateRequested = false;
        schedule?.Cancel();
    }

    /// <summary>Loads the exact tile set visible in the current viewport.</summary>
    public async Task RefreshTilesAsync(CancellationToken cancellationToken = default)
    {
        var source = TileSource;
        if (source is null || !TileLoadingEnabled || !HasValidSize())
            return;

        var generation = Interlocked.Increment(ref _tileRefreshGeneration);
        using var cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var previous = Interlocked.Exchange(
            ref _tileRefreshCancellation,
            cancellation);
        previous?.Cancel();
        var token = cancellation.Token;
        IsLoading = true;
        ErrorMessage = null;
        InvalidateMap();

        try
        {
            var keys = GetVisibleTileKeys();
            var candidates = keys
                .Where(key => !_tiles.ContainsKey(key) || _staleTiles.Contains(key))
                .OrderBy(key => TileDistanceFromViewportCenter(key))
                .ToArray();
            var failed = 0;
            var acceptResults = true;
            var pending = candidates
                .Select(key => LoadDecodedTileAsync(source, key, token))
                .ToList();
            while (pending.Count > 0)
            {
                var completed = await Task.WhenAny(pending);
                pending.Remove(completed);
                var result = await completed;

                if (token.IsCancellationRequested
                    || !IsCurrentTileRefresh(source, generation))
                {
                    acceptResults = false;
                    DisposeDecodedImage(result.Image);
                    continue;
                }

                if (result.Image is null)
                {
                    if (result.Failed)
                        failed++;
                    continue;
                }

                ReplaceTile(result.Key, result.Image, result.IsStale);
                TrimTiles(keys);
                InvalidateMap();
            }

            if (!acceptResults)
                return;

            TrimTiles(keys);
            if (failed > 0)
            {
                var available = keys.Count(key => _tiles.ContainsKey(key));
                ErrorMessage = available > 0
                    ? $"{failed} map tile{(failed == 1 ? string.Empty : "s")} unavailable. Retry."
                    : "Map tiles are unavailable. Check the connection and retry.";
            }
            InvalidateMap();
        }
        catch (OperationCanceledException) when (
            cancellation.IsCancellationRequested
            || !IsCurrentTileRefresh(source, generation))
        {
            PerformanceCounters.RecordRefreshCancellation();
        }
        catch (Exception exception) when (IsCurrentTileRefresh(source, generation))
        {
            ErrorMessage = $"Map tiles are unavailable: {exception.Message}";
        }
        finally
        {
            if (ReferenceEquals(_tileRefreshCancellation, cancellation))
            {
                _tileRefreshCancellation = null;
                IsLoading = false;
                InvalidateMap();
            }
        }
    }

    async Task<DecodedTile> LoadDecodedTileAsync(
        IMapRasterSource source,
        MapTileKey key,
        CancellationToken cancellationToken)
    {
        await _tileRequestGate.WaitAsync(cancellationToken);
        PerformanceCounters.RecordTileRequestStarted(key);
        try
        {
            var tile = await source.GetTileAsync(key, cancellationToken);
            if (tile is null)
                return new DecodedTile(key, null, false, true);

            var image = TileDecoder?.Invoke(tile) ?? Decode(tile);
            if (image is not null)
                PerformanceCounters.RecordDecodedTileCreated();
            return new DecodedTile(
                key,
                image,
                tile.IsStale,
                image is null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new DecodedTile(key, null, false, false);
        }
        catch
        {
            return new DecodedTile(key, null, false, true);
        }
        finally
        {
            PerformanceCounters.RecordTileRequestCompleted(key);
            _tileRequestGate.Release();
        }
    }

    double TileDistanceFromViewportCenter(MapTileKey key)
    {
        var rectangle = WebMercatorTiles.TilePixelRect(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            key);
        var deltaX = rectangle.X + rectangle.Width / 2 - Width / 2;
        var deltaY = rectangle.Y + rectangle.Height / 2 - Height / 2;
        return deltaX * deltaX + deltaY * deltaY;
    }

    readonly record struct DecodedTile(
        MapTileKey Key,
        GraphicsImage? Image,
        bool IsStale,
        bool Failed);

    bool IsCurrentTileRefresh(IMapRasterSource source, long generation) =>
        ReferenceEquals(source, TileSource)
        && Volatile.Read(ref _tileRefreshGeneration) == generation;

    void DisposeDecodedImage(GraphicsImage? image, bool stored = false)
    {
        if (image is IDisposable disposable)
        {
            disposable.Dispose();
            PerformanceCounters.RecordDecodedTileDisposed();
            if (stored)
                PerformanceCounters.RecordDecodedTileRemoved();
        }
    }

    static GraphicsImage? Decode(MapRasterTile tile)
    {
        try
        {
            using var stream = new MemoryStream(tile.PngBytes, writable: false);
            return PlatformImage.FromStream(stream);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    void ReplaceTile(MapTileKey key, GraphicsImage image, bool isStale)
    {
        if (_tiles.Remove(key, out var previous))
            DisposeDecodedImage(previous, stored: true);

        _tiles.Store(key, image);
        PerformanceCounters.RecordDecodedTileStored();
        if (isStale)
            _staleTiles.Add(key);
        else
            _staleTiles.Remove(key);
    }

    void TrimTiles(IReadOnlyCollection<MapTileKey> visibleKeys)
    {
        foreach (var (key, tile) in _tiles.Trim(visibleKeys))
        {
            DisposeDecodedImage(tile, stored: true);
            _staleTiles.Remove(key);
            PerformanceCounters.RecordCacheEviction();
        }
    }

    void DisposeTiles()
    {
        foreach (var tile in _tiles.Values)
            DisposeDecodedImage(tile, stored: true);

        _tiles.Clear();
        _staleTiles.Clear();
    }
}
