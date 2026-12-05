using GraphicsImage = Microsoft.Maui.Graphics.IImage;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics.Platform;
using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

/// <summary>
/// Provider-neutral MAUI map view with raster tiles, geographic overlays,
/// selection, pan, pinch, and inertial movement.
/// </summary>
public sealed class MapView : GraphicsView, IDrawable
{
readonly MapDrawingSession _drawingSession = new();
    bool _tileLoadingEnabled = true;
    GeoCoordinate? _selectedCoordinate;

    /// <summary>Creates a map view with a neutral initial viewport.</summary>
    public MapView()
    {
        Drawable = this;
        BackgroundColor = Colors.LightGray;
        HorizontalOptions = LayoutOptions.Fill;
        VerticalOptions = LayoutOptions.Fill;
        AutomationId = "MapView";
        SemanticProperties.SetDescription(
            this,
            "Interactive map. Pan to move, pinch to zoom, and tap to select a location.");
        SemanticProperties.SetHint(this, "Map");

        RegisterGestures();
        SizeChanged += (_, _) => QueueTileRefresh();
    }

    /// <inheritdoc />
    protected override void OnHandlerChanged()
    {
        if (Handler is null)
        {
            StopRefreshSchedule();
            _tileRefreshCancellation?.Cancel();
            CancelInertia();
            ClearTiles();
            IsLoading = false;
        }
        else
        {
            QueueTileRefresh(immediate: true);
        }

        base.OnHandlerChanged();
    }

    /// <summary>Camera state.</summary>
    public MapViewport Viewport
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;
            InvalidateMap();
            QueueTileRefresh();
        }
    } = new(new GeoCoordinate(0, 0), 2);

    /// <summary>Encoded tile source used by the view.</summary>
    public IMapRasterSource? TileSource
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
                return;

            field = value;
            Interlocked.Increment(ref _tileRefreshGeneration);
            _tileRefreshCancellation?.Cancel();
            ClearTiles();
            QueueTileRefresh(immediate: true);
            InvalidateMap();
        }
    }

    /// <summary>Markers rendered over the map.</summary>
    public IReadOnlyList<MapMarker>? Markers
    {
        get;
        set
        {
            field = value;
            ReconcileOverlaySelection();
            InvalidateMap();
        }
    }

    /// <summary>Circles rendered over the map.</summary>
    public IReadOnlyList<MapCircleOverlay>? Circles
    {
        get;
        set
        {
            field = value;
            ReconcileOverlaySelection();
            InvalidateMap();
        }
    }

    /// <summary>Polygons rendered over the map.</summary>
    public IReadOnlyList<MapPolygonOverlay>? Polygons
    {
        get;
        set
        {
            field = value;
            ReconcileOverlaySelection();
            InvalidateMap();
        }
    }

    /// <summary>Connected geographic tracks rendered below markers.</summary>
    public IReadOnlyList<MapTrackOverlay>? Tracks
    {
        get;
        set
        {
            field = value;
            ReconcileOverlaySelection();
            InvalidateMap();
        }
    }

    /// <summary>Optional capabilities enabled by the host.</summary>
    public MapInteractionOptions InteractionOptions { get; set; } =
        MapInteractionOptions.Disabled;

    /// <summary>Optional host-provided clipboard writer used by tests or product policy.</summary>
    public Func<string, CancellationToken, Task>? ClipboardWriter { get; set; }

    /// <summary>Deterministic work and resource counters for diagnostics and tests.</summary>
    public MapPerformanceCounters PerformanceCounters { get; } = new();

    /// <summary>
    /// Optional encoded-tile decoder. Hosts and tests can provide a decoder to
    /// control native image creation and release policy.
    /// </summary>
    public Func<MapRasterTile, GraphicsImage?>? TileDecoder { get; set; }

    /// <summary>Currently selected marker, if the selected coordinate came from one.</summary>
    public MapMarker? SelectedMarker { get; private set; }

    /// <summary>Currently selected typed overlay, when selection came from an overlay.</summary>
    public MapOverlayKey? SelectedOverlay { get; private set; }

    /// <summary>Active drawing mode, or null when the map is not drawing.</summary>
    public GeoDrawingKind? ActiveDrawingKind => _drawingSession.Kind;

    /// <summary>Whether a host-started drawing session is active.</summary>
    public bool IsDrawing => ActiveDrawingKind is not null;

    /// <summary>Vertices collected by the active drawing session.</summary>
    public IReadOnlyList<GeoCoordinate> DrawingPoints => _drawingSession.Points;

    internal MapTileCache<GraphicsImage> TileCache => _tiles;

    internal static TimeSpan TileRefreshDebounce { get; } = TimeSpan.FromMilliseconds(90);

    internal int InteractionDepth => _interactionDepth;

    internal bool RefreshImmediateRequested
    {
        get => _refreshImmediateRequested;
        set => _refreshImmediateRequested = value;
    }

    internal bool HasValidMapSize() => HasValidSize();

    /// <summary>Selected geographic coordinate, if any.</summary>
    public GeoCoordinate? SelectedCoordinate
    {
        get => _selectedCoordinate;
        set
        {
            var marker = value is { } coordinate
                ? Markers?.FirstOrDefault(item => item.Position == coordinate)
                : null;
            SetSelection(
                value,
                marker,
                marker is null ? null : MarkerKey(marker));
        }
    }

    /// <summary>Selects a coordinate as a user-facing map interaction.</summary>
    public void SelectCoordinate(GeoCoordinate coordinate)
    {
        var marker = Markers?.FirstOrDefault(item => item.Position == coordinate);
        ApplyInteractionSelection(
            coordinate,
            marker,
            marker is null ? null : MarkerKey(marker));
    }

    /// <summary>Selects a marker and retains its metadata and host tag.</summary>
    public void SelectMarker(MapMarker marker)
    {
        ArgumentNullException.ThrowIfNull(marker);
        ApplyInteractionSelection(marker.Position, marker, MarkerKey(marker));
    }

    /// <summary>Selects a host-owned overlay by type-qualified identity.</summary>
    public bool SelectOverlay(MapOverlayKey key)
    {
        if (!TryResolveOverlay(key, out var coordinate, out var marker))
        {
            ClearSelection();
            return false;
        }

        ApplyInteractionSelection(coordinate, marker, key);
        return true;
    }

    /// <summary>Clears any selected coordinate and overlay.</summary>
    public void ClearSelection() => SetSelection(null, null, null);

    /// <summary>Requests removal of the selected overlay without mutating host collections.</summary>
    public bool RequestEraseSelectedOverlay()
    {
        if (SelectedOverlay is not { } key)
            return false;

        OverlayEraseRequested?.Invoke(key);
        return true;
    }

    /// <summary>Optional attribution override shown in the lower-left corner.</summary>
    public string? Attribution
    {
        get;
        set
        {
            field = value;
            InvalidateMap();
        }
    }

    /// <summary>Whether visible tiles are currently loading.</summary>
    public bool IsLoading { get; private set; }

    /// <summary>
    /// Gets or sets whether this view may fetch tiles. Existing tiles remain
    /// visible while loading is disabled.
    /// </summary>
    public bool TileLoadingEnabled
    {
        get => _tileLoadingEnabled;
        set
        {
            if (_tileLoadingEnabled == value)
                return;

            _tileLoadingEnabled = value;
            if (!value)
            {
                StopRefreshSchedule();
                _tileRefreshCancellation?.Cancel();
                IsLoading = false;
                InvalidateMap();
                return;
            }

            QueueTileRefresh(immediate: true);
        }
    }

    /// <summary>Recoverable provider error displayed over the map.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Whether one or more visible tiles came from a stale cache fallback.</summary>
    public bool HasStaleTiles =>
        HasValidSize()
        && GetVisibleTileKeys().Any(_staleTiles.Contains);

    /// <summary>Raised when the user selects a geographic point.</summary>
    public event Action<GeoCoordinate>? PointSelected;

    /// <summary>Raised when the user selects a marker.</summary>
    public event Action<MapMarker>? MarkerSelected;

    /// <summary>Raised when a drawing session is completed.</summary>
    public event Action<GeoDrawing>? DrawingCompleted;

    /// <summary>Raised when the selected marker or coordinate changes.</summary>
    public event Action? SelectionChanged;

    /// <summary>Raised when the selected overlay changes, including a clear selection.</summary>
    public event Action<MapOverlayKey?>? OverlaySelectionChanged;

    /// <summary>Raised when a selectable overlay is chosen by the user or host.</summary>
    public event Action<MapOverlayKey>? OverlaySelected;

    /// <summary>Requests that the host remove a selected overlay from its source collection.</summary>
    public event Action<MapOverlayKey>? OverlayEraseRequested;

    /// <summary>Sets the camera center and zoom.</summary>
    public void SetViewport(GeoCoordinate center, double zoom) =>
        Viewport = new MapViewport(center, zoom);

    /// <summary>Copies the selected coordinate using the configured host clipboard.</summary>
    public Task<bool> CopySelectedCoordinateAsync(
        CancellationToken cancellationToken = default) =>
        CopySelectionAsync(
            SelectedMarker is { } marker
                ? GeoCoordinateText.Format(marker.Position)
                : SelectedCoordinate is { } coordinate
                    ? GeoCoordinateText.Format(coordinate)
                    : null,
            cancellationToken);

    /// <summary>Copies the selected coordinate and marker identity as JSON.</summary>
    public Task<bool> CopySelectedJsonAsync(
        CancellationToken cancellationToken = default) =>
        CopySelectionAsync(
            SelectedCoordinate is not { } coordinate
                ? null
                : GeoCoordinateText.ToJson(
                    coordinate,
                    SelectedMarker?.Id,
                    SelectedMarker?.Label,
                    SelectedMarker?.Metadata),
            cancellationToken);

    /// <summary>Executes a host-mapped keyboard command.</summary>
    public async Task<bool> ExecuteKeyboardCommandAsync(
        MapKeyboardCommand command,
        CancellationToken cancellationToken = default)
    {
        var plan = MapKeyboardPlan.Interpret(command, InteractionOptions, IsDrawing);
        switch (plan.Action)
        {
            case MapKeyboardAction.CopyCoordinate:
                return await CopySelectedCoordinateAsync(cancellationToken);
            case MapKeyboardAction.CopyJson:
                return await CopySelectedJsonAsync(cancellationToken);
            case MapKeyboardAction.Zoom:
                ZoomAt(Width / 2, Height / 2, Viewport.Zoom + plan.ZoomDelta);
                return true;
            case MapKeyboardAction.Pan:
                PanBy(plan.PanX, plan.PanY);
                return true;
            case MapKeyboardAction.CompleteDrawing:
                return CompleteDrawing() is not null;
            case MapKeyboardAction.CancelDrawing:
                CancelDrawing();
                return true;
            case MapKeyboardAction.EraseSelectedOverlay:
                return RequestEraseSelectedOverlay();
            default:
                return false;
        }
    }

    /// <summary>Starts a host-enabled geographic drawing session.</summary>
    public bool BeginDrawing(GeoDrawingKind kind)
    {
        if (!InteractionOptions.EnableDrawing)
            return false;

        _drawingSession.Begin(kind);
        InvalidateMap();
        return true;
    }

    /// <summary>Adds a vertex to the active drawing session.</summary>
    public bool AddDrawingPoint(GeoCoordinate coordinate)
    {
        if (!_drawingSession.AddPoint(coordinate, out var completed))
            return false;

        InvalidateMap();
        if (completed is not null)
            NotifyDrawingCompleted(completed);
        return true;
    }

    /// <summary>Completes the active drawing and raises <see cref="DrawingCompleted"/>.</summary>
    public GeoDrawing? CompleteDrawing()
    {
        var drawing = _drawingSession.Complete();
        if (drawing is not null)
            NotifyDrawingCompleted(drawing);
        return drawing;
    }

    /// <summary>Cancels the active drawing without raising completion.</summary>
    public void CancelDrawing()
    {
        if (_drawingSession.Cancel())
            InvalidateMap();
    }

    void NotifyDrawingCompleted(GeoDrawing drawing)
    {
        InvalidateMap();
        DrawingCompleted?.Invoke(drawing);
    }

    async Task<bool> CopySelectionAsync(
        string? text,
        CancellationToken cancellationToken)
    {
        if (text is null)
            return false;

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (ClipboardWriter is not null)
            {
                await ClipboardWriter(text, cancellationToken);
                return true;
            }

            await Clipboard.Default.SetTextAsync(text);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    void ApplyInteractionSelection(
        GeoCoordinate coordinate,
        MapMarker? marker,
        MapOverlayKey? overlay)
    {
        var previousOverlay = SelectedOverlay;
        SetSelection(coordinate, marker, overlay);

        if (marker is not null)
            MarkerSelected?.Invoke(marker);
        PointSelected?.Invoke(coordinate);
        if (overlay is { } selected
            && previousOverlay != selected)
        {
            OverlaySelected?.Invoke(selected);
        }
    }

    bool SetSelection(
        GeoCoordinate? coordinate,
        MapMarker? marker,
        MapOverlayKey? overlay)
    {
        var selectionChanged = _selectedCoordinate != coordinate
            || SelectedOverlay != overlay;
        var overlayChanged = SelectedOverlay != overlay;
        _selectedCoordinate = coordinate;
        SelectedMarker = marker;
        SelectedOverlay = overlay;
        InvalidateMap();
        if (overlayChanged)
            OverlaySelectionChanged?.Invoke(overlay);
        if (selectionChanged)
            SelectionChanged?.Invoke();
        return selectionChanged;
    }

    void ReconcileOverlaySelection()
    {
        if (SelectedOverlay is { } key)
        {
            if (TryResolveOverlay(key, out var coordinate, out var resolvedMarker))
                SetSelection(coordinate, resolvedMarker, key);
            else
                ClearSelection();
            return;
        }

        var marker = _selectedCoordinate is { } selected
            ? Markers?.FirstOrDefault(item => item.Position == selected)
            : null;
        SetSelection(
            _selectedCoordinate,
            marker,
            marker is null ? null : MarkerKey(marker));
    }

    bool TryResolveOverlay(
        MapOverlayKey key,
        out GeoCoordinate coordinate,
        out MapMarker? marker) =>
        MapOverlayCatalog.TryResolve(
            key, Markers, Circles, Tracks, Polygons, out coordinate, out marker);

    static MapOverlayKey MarkerKey(MapMarker marker) =>
        new(MapOverlayKind.Marker, marker.Id);

    bool HasValidSize() =>
        double.IsFinite(Width)
        && double.IsFinite(Height)
        && Width > 0
        && Height > 0;

/// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Colors.LightGray;
        canvas.FillRectangle(dirtyRect);
        if (!HasValidSize())
            return;

        MapViewOverlayRenderer.Paint(this, canvas);
    }


    /// <summary>Requests a redraw and records it for diagnostics.</summary>
    public void RequestRender()
    {
        PerformanceCounters.RecordRedrawRequest();
        Invalidate();
    }

    internal void InvalidateMap()
    {
        PerformanceCounters.RecordRedrawRequest();
        Invalidate();
    }

const int MaximumConcurrentTileRequests = 6;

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

    Task ScheduleTileRefreshAsync(CancellationTokenSource schedule) =>
        MapViewTileRefreshScheduler.RunAsync(this, schedule);

    void StopRefreshSchedule()
    {
        var schedule = _refreshScheduleCancellation;
        _refreshScheduleCancellation = null;
        _refreshScheduleTask = null;
        _refreshImmediateRequested = false;
        schedule?.Cancel();
    }

    /// <summary>Loads the exact tile set visible in the current viewport.</summary>
    public Task RefreshTilesAsync(CancellationToken cancellationToken = default) =>
        MapViewTileRefreshLoader.RefreshVisibleAsync(this, cancellationToken);

    internal async Task<MapDecodedTile> LoadDecodedTileAsync(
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
                return new MapDecodedTile(key, null, false, true);

            var image = TileDecoder?.Invoke(tile) ?? Decode(tile);
            if (image is not null)
                PerformanceCounters.RecordDecodedTileCreated();
            return new MapDecodedTile(
                key,
                image,
                tile.IsStale,
                image is null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new MapDecodedTile(key, null, false, false);
        }
        catch
        {
                return new MapDecodedTile(key, null, false, true);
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

    internal bool IsTileRefreshCurrent(IMapRasterSource source, long generation) =>
        ReferenceEquals(source, TileSource)
        && Volatile.Read(ref _tileRefreshGeneration) == generation;

    internal long ReadRefreshRevision() => Volatile.Read(ref _refreshRevision);

    internal bool TakeRefreshImmediateRequest()
    {
        if (!_refreshImmediateRequested)
            return false;
        _refreshImmediateRequested = false;
        return true;
    }

    internal bool ShouldEndSchedule(long refreshRevision) =>
        refreshRevision == Volatile.Read(ref _refreshRevision)
        && !_refreshImmediateRequested;

    internal void CompleteRefreshSchedule(CancellationTokenSource schedule)
    {
        if (ReferenceEquals(_refreshScheduleCancellation, schedule))
        {
            _refreshScheduleCancellation = null;
            _refreshScheduleTask = null;
            _refreshImmediateRequested = false;
        }

        schedule.Dispose();
    }

    internal long StartTileRefreshCycle(CancellationToken outer, out CancellationToken token)
    {
        var generation = Interlocked.Increment(ref _tileRefreshGeneration);
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(outer);
        var previous = Interlocked.Exchange(ref _tileRefreshCancellation, cancellation);
        previous?.Cancel();
        token = cancellation.Token;
        return generation;
    }

    internal void MarkTileRefreshLoading()
    {
        IsLoading = true;
        ErrorMessage = null;
        InvalidateMap();
    }

    internal IReadOnlyList<MapTileKey> SelectTilesNeedingRefresh(IReadOnlyList<MapTileKey> keys) =>
        keys
            .Where(key => !_tiles.ContainsKey(key) || _staleTiles.Contains(key))
            .OrderBy(TileDistanceFromViewportCenter)
            .ToArray();

    internal bool TryStoreDecodedTile(
        IMapRasterSource source,
        long generation,
        MapDecodedTile result,
        CancellationToken token) =>
        !token.IsCancellationRequested && IsTileRefreshCurrent(source, generation);

    internal void StoreDecodedTile(MapDecodedTile result) =>
        ReplaceTile(result.Key, result.Image!, result.IsStale);

    internal void TrimTilesAfterRefresh(IReadOnlyCollection<MapTileKey> visibleKeys) =>
        TrimTiles(visibleKeys);

    internal void SetTileRefreshLoadException(string message)
    {
        ErrorMessage = $"Map tiles are unavailable: {message}";
    }

    internal void SetTileRefreshErrorMessage(IReadOnlyList<MapTileKey> keys, int failed)
    {
        if (failed <= 0)
        {
            InvalidateMap();
            return;
        }

        var available = keys.Count(key => _tiles.ContainsKey(key));
        ErrorMessage = available > 0
            ? $"{failed} map tile{(failed == 1 ? string.Empty : "s")} unavailable. Retry."
            : "Map tiles are unavailable. Check the connection and retry.";
        InvalidateMap();
    }

    internal void CompleteTileRefreshCycle(long generation)
    {
        if (Volatile.Read(ref _tileRefreshGeneration) != generation)
            return;

        if (_tileRefreshCancellation is { } active)
        {
            _tileRefreshCancellation = null;
            active.Dispose();
        }

        IsLoading = false;
        InvalidateMap();
    }

    internal bool ShouldRecordRefreshCancellation(long generation)
    {
        var source = TileSource;
        return _tileRefreshCancellation?.IsCancellationRequested == true
            || source is null
            || !IsTileRefreshCurrent(source, generation);
    }

    internal void DisposeDecodedImage(GraphicsImage? image, bool stored = false)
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

CancellationTokenSource? _inertiaCancellation;
    int _interactionDepth;
    MapViewport _panStartViewport;
    MapViewport _pinchStartViewport;
    GeoCoordinate _pinchAnchor;
    double _pinchScreenX;
    double _pinchScreenY;
    double _panLastX;
    double _panLastY;
    DateTimeOffset _panLastAt;
    double _panVelocityX;
    double _panVelocityY;
    bool _panActive;
    bool _pinchActive;

    void RegisterGestures()
    {
        var pan = new PanGestureRecognizer();
        pan.PanUpdated += OnPanUpdated;
        GestureRecognizers.Add(pan);

        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += OnPinchUpdated;
        GestureRecognizers.Add(pinch);

        var tap = new TapGestureRecognizer();
        tap.Tapped += OnTapped;
        GestureRecognizers.Add(tap);

        var doubleTap = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        doubleTap.Tapped += OnDoubleTapped;
        GestureRecognizers.Add(doubleTap);
    }

    /// <summary>
    /// Routes a platform-hosted screen tap through the same selection and drawing
    /// path as the MAUI gesture recognizer.
    /// </summary>
    public bool HandleScreenTap(double screenX, double screenY)
    {
        if (!HasValidSize())
            return false;

        if (IsDrawing)
        {
            return AddDrawingPoint(
                WebMercatorTiles.PixelToGeo(
                    Viewport.Center,
                    Viewport.Zoom,
                    Width,
                    Height,
                    screenX,
                    screenY));
        }

        if (HitTestOverlay(screenX, screenY) is { } overlay)
            return SelectOverlay(overlay);

        SelectCoordinate(
            WebMercatorTiles.PixelToGeo(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                screenX,
                screenY));
        return true;
    }

    /// <summary>Zooms around a screen point while retaining its geographic anchor.</summary>
    public void ZoomAt(double screenX, double screenY, double zoom)
    {
        if (!HasValidSize())
            return;

        var clampedZoom = global::System.Math.Clamp(
            zoom,
            MapViewport.MinimumZoom,
            MapViewport.MaximumZoom);
        var anchor = WebMercatorTiles.PixelToGeo(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            screenX,
            screenY);
        var center = WebMercatorTiles.CenterForAnchor(
            clampedZoom,
            Width,
            Height,
            anchor,
            screenX,
            screenY);
        Viewport = new MapViewport(center, clampedZoom);
    }

    /// <summary>Translates the viewport by a screen-pixel delta.</summary>
    public void PanBy(double deltaX, double deltaY)
    {
        if (!HasValidSize())
            return;

        var center = WebMercatorTiles.PixelToGeo(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            Width / 2 - deltaX,
            Height / 2 - deltaY);
        Viewport = new MapViewport(center, Viewport.Zoom);
    }

    /// <summary>Defers network refreshes while a continuous camera gesture is active.</summary>
    public void BeginCameraInteraction()
    {
        Interlocked.Increment(ref _interactionDepth);
        CancelInertia();
    }

    /// <summary>Ends a continuous camera gesture and refreshes the final viewport.</summary>
    public void EndCameraInteraction()
    {
        var depth = Interlocked.Decrement(ref _interactionDepth);
        if (depth > 0)
            return;

        Interlocked.Exchange(ref _interactionDepth, 0);
        QueueTileRefresh(immediate: true);
    }

    void OnPanUpdated(object? sender, PanUpdatedEventArgs args) =>
        MapViewPanGestureHandler.Handle(this, args);

    void OnPinchUpdated(object? sender, PinchGestureUpdatedEventArgs args) =>
        MapViewPinchGestureHandler.Handle(this, args);

    internal void BeginPanGesture()
    {
        BeginCameraInteraction();
        _panStartViewport = Viewport;
        _panLastX = 0;
        _panLastY = 0;
        _panLastAt = DateTimeOffset.UtcNow;
        _panVelocityX = 0;
        _panVelocityY = 0;
        _panActive = true;
    }

    internal void UpdatePanGesture(double totalX, double totalY)
    {
        if (!_panActive || !HasValidSize())
            return;

        var now = DateTimeOffset.UtcNow;
        var elapsed = (now - _panLastAt).TotalSeconds;
        var deltaX = totalX - _panLastX;
        var deltaY = totalY - _panLastY;
        if (elapsed > 0.001)
        {
            _panVelocityX = deltaX / elapsed;
            _panVelocityY = deltaY / elapsed;
        }

        var center = WebMercatorTiles.PixelToGeo(
            _panStartViewport.Center,
            _panStartViewport.Zoom,
            Width,
            Height,
            Width / 2 - totalX,
            Height / 2 - totalY);
        Viewport = new MapViewport(center, _panStartViewport.Zoom);
        _panLastX = totalX;
        _panLastY = totalY;
        _panLastAt = now;
    }

    internal void EndPanGesture()
    {
        if (_panActive)
        {
            _panActive = false;
            EndCameraInteraction();
        }

        if (global::System.Math.Sqrt(_panVelocityX * _panVelocityX + _panVelocityY * _panVelocityY) < 140)
            return;

        _ = RunInertiaAsync(_panVelocityX, _panVelocityY);
    }

    internal void BeginPinchGesture(double originX, double originY)
    {
        if (!HasValidSize())
            return;

        BeginCameraInteraction();
        _pinchActive = true;
        _pinchStartViewport = Viewport;
        _pinchScreenX = originX * Width;
        _pinchScreenY = originY * Height;
        _pinchAnchor = WebMercatorTiles.PixelToGeo(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            _pinchScreenX,
            _pinchScreenY);
    }

    internal void UpdatePinchGesture(double scale)
    {
        if (!HasValidSize())
            return;

        var clampedScale = global::System.Math.Max(0.01, scale);
        var zoom = global::System.Math.Clamp(
            _pinchStartViewport.Zoom + global::System.Math.Log(clampedScale, 2),
            MapViewport.MinimumZoom,
            MapViewport.MaximumZoom);
        var center = WebMercatorTiles.CenterForAnchor(
            zoom,
            Width,
            Height,
            _pinchAnchor,
            _pinchScreenX,
            _pinchScreenY);
        Viewport = new MapViewport(center, zoom);
    }

    internal void EndPinchGesture()
    {
        if (!_pinchActive)
            return;

        _pinchActive = false;
        EndCameraInteraction();
    }

    void OnTapped(object? sender, TappedEventArgs args)
    {
        var position = args.GetPosition(this);
        if (position is null)
            return;

        HandleScreenTap(position.Value.X, position.Value.Y);
    }

    void OnDoubleTapped(object? sender, TappedEventArgs args)
    {
        var position = args.GetPosition(this);
        if (position is null || !HasValidSize() || IsDrawing)
            return;

        var point = position.Value;
        ZoomAt(point.X, point.Y, Viewport.Zoom + 1);
    }

    MapOverlayKey? HitTestOverlay(double x, double y)
    {
        var marker = HitTestMarker(x, y);
        if (marker is not null)
            return MarkerKey(marker);

        var track = HitTestTrack(x, y);
        if (track is not null)
            return new MapOverlayKey(MapOverlayKind.Track, track.Id);

        var polygon = HitTestPolygon(x, y);
        if (polygon is not null)
            return new MapOverlayKey(MapOverlayKind.Polygon, polygon.Id);

        var circle = HitTestCircle(x, y);
        return circle is null
            ? null
            : new MapOverlayKey(MapOverlayKind.Circle, circle.Id);
    }

    MapMarker? HitTestMarker(double x, double y)
    {
        if (Markers is not { Count: > 0 })
            return null;

        for (var index = Markers.Count - 1; index >= 0; index--)
        {
            var marker = Markers[index];
            var screen = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                marker.Position);
            var radius = double.IsFinite(marker.RadiusPixels)
                ? global::System.Math.Max(2, marker.RadiusPixels)
                : 6;
            var hitRadius = radius + 8;
            var deltaX = screen.X - x;
            var deltaY = screen.Y - y;
            if (deltaX * deltaX + deltaY * deltaY <= hitRadius * hitRadius)
                return marker;
        }

        return null;
    }

    MapTrackOverlay? HitTestTrack(double x, double y)
    {
        if (Tracks is not { Count: > 0 })
            return null;

        for (var itemIndex = Tracks.Count - 1; itemIndex >= 0; itemIndex--)
        {
            var track = Tracks[itemIndex];
            if (track.Points.Count < 2)
                continue;

            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                track.Points);
            for (var index = 1; index < pixels.Count; index++)
            {
                if (DistanceToSegmentSquared(
                        x,
                        y,
                        pixels[index - 1].X,
                        pixels[index - 1].Y,
                        pixels[index].X,
                        pixels[index].Y) <= 100)
                {
                    return track;
                }
            }
        }

        return null;
    }

    MapPolygonOverlay? HitTestPolygon(double x, double y)
    {
        if (Polygons is not { Count: > 0 })
            return null;

        for (var itemIndex = Polygons.Count - 1; itemIndex >= 0; itemIndex--)
        {
            var polygon = Polygons[itemIndex];
            if (polygon.Points.Count < 3)
                continue;

            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                polygon.Points);
            if (ContainsPoint(pixels, x, y))
                return polygon;
        }

        return null;
    }

    MapCircleOverlay? HitTestCircle(double x, double y)
    {
        if (Circles is not { Count: > 0 })
            return null;

        for (var index = Circles.Count - 1; index >= 0; index--)
        {
            var circle = Circles[index];
            var center = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                circle.Circle.Center);
            var radius = CircleRadiusPixels(circle.Circle);
            var deltaX = center.X - x;
            var deltaY = center.Y - y;
            if (deltaX * deltaX + deltaY * deltaY <= (radius + 8) * (radius + 8))
                return circle;
        }

        return null;
    }

    double CircleRadiusPixels(GeoCircle circle)
    {
        var worldPixels = WebMercatorTiles.TileSizePixels
            * global::System.Math.Pow(2, Viewport.Zoom);
        var latitudeRadians = circle.Center.Latitude
            * global::System.Math.PI
            / 180d;
        var metersPerPixel = 2
            * global::System.Math.PI
            * GeoDistance.MeanEarthRadiusMeters
            * global::System.Math.Max(0.01, global::System.Math.Cos(latitudeRadians))
            / worldPixels;
        return circle.RadiusMeters / metersPerPixel;
    }

    static bool ContainsPoint(
        IReadOnlyList<(double X, double Y)> polygon,
        double x,
        double y)
    {
        var inside = false;
        for (var index = 0; index < polygon.Count; index++)
        {
            var previous = (index + polygon.Count - 1) % polygon.Count;
            var currentPoint = polygon[index];
            var previousPoint = polygon[previous];
            if ((currentPoint.Y > y) == (previousPoint.Y > y))
                continue;

            var crossingX = (previousPoint.X - currentPoint.X)
                * (y - currentPoint.Y)
                / (previousPoint.Y - currentPoint.Y)
                + currentPoint.X;
            if (x < crossingX)
                inside = !inside;
        }

        return inside;
    }

    static double DistanceToSegmentSquared(
        double x,
        double y,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var deltaX = endX - startX;
        var deltaY = endY - startY;
        var lengthSquared = deltaX * deltaX + deltaY * deltaY;
        if (lengthSquared <= double.Epsilon)
        {
            var pointDeltaX = x - startX;
            var pointDeltaY = y - startY;
            return pointDeltaX * pointDeltaX + pointDeltaY * pointDeltaY;
        }

        var fraction = global::System.Math.Clamp(
            ((x - startX) * deltaX + (y - startY) * deltaY) / lengthSquared,
            0,
            1);
        var closestX = startX + fraction * deltaX;
        var closestY = startY + fraction * deltaY;
        var closestDeltaX = x - closestX;
        var closestDeltaY = y - closestY;
        return closestDeltaX * closestDeltaX + closestDeltaY * closestDeltaY;
    }

    async Task RunInertiaAsync(double velocityX, double velocityY)
    {
        CancelInertia();
        BeginCameraInteraction();
        using var cancellation = new CancellationTokenSource();
        _inertiaCancellation = cancellation;
        try
        {
            while (global::System.Math.Sqrt(
                       velocityX * velocityX + velocityY * velocityY) >= 24)
            {
                await Task.Delay(16, cancellation.Token);
                if (!HasValidSize())
                    break;

                var deltaX = velocityX * 0.016;
                var deltaY = velocityY * 0.016;
                var center = WebMercatorTiles.PixelToGeo(
                    Viewport.Center,
                    Viewport.Zoom,
                    Width,
                    Height,
                    Width / 2 - deltaX,
                    Height / 2 - deltaY);
                Viewport = new MapViewport(center, Viewport.Zoom);
                velocityX *= 0.9;
                velocityY *= 0.9;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_inertiaCancellation, cancellation))
                _inertiaCancellation = null;
            EndCameraInteraction();
        }
    }

    void CancelInertia()
    {
        _inertiaCancellation?.Cancel();
        _inertiaCancellation = null;
    }

}
