using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewPinchGestureHandler
{
    internal static void Handle(MapView view, PinchGestureUpdatedEventArgs args)
    {
        switch (args.Status)
        {
            case GestureStatus.Started:
                view.BeginPinchGesture(args.ScaleOrigin.X, args.ScaleOrigin.Y);
                break;
            case GestureStatus.Running:
                view.UpdatePinchGesture(args.Scale);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                view.EndPinchGesture();
                break;
        }
    }
}