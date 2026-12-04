using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;
using GraphicsImage = Microsoft.Maui.Graphics.IImage;

namespace Novolis.Maui.Map;

/// <summary>
/// Provider-neutral MAUI map view with raster tiles, geographic overlays,
/// selection, pan, pinch, and inertial movement.
/// </summary>
public sealed partial class MapView : GraphicsView, IDrawable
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
}
