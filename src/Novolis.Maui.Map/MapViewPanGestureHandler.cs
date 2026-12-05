using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewPanGestureHandler
{
    internal static void Handle(MapView view, PanUpdatedEventArgs args)
    {
        if (view.IsDrawing)
            return;

        switch (args.StatusType)
        {
            case GestureStatus.Started:
                HandleStarted(view);
                break;
            case GestureStatus.Running:
                HandleRunning(view, args);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                HandleCompleted(view);
                break;
        }
    }

    static void HandleStarted(MapView view) => view.BeginPanGesture();

    static void HandleRunning(MapView view, PanUpdatedEventArgs args) =>
        view.UpdatePanGesture(args.TotalX, args.TotalY);

    static void HandleCompleted(MapView view) => view.EndPanGesture();
}