using System.Reflection;

namespace Novolis.Maui.Agent;

internal static class AgentInputCompletion
{
    internal static void SendCompleted(VisualElement target)
    {
        switch (target)
        {
            case Entry entry:
                typeof(Entry).GetMethod(
                        "SendCompleted",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.Invoke(entry, null);
                return;
            case SearchBar search:
                search.SearchCommand?.Execute(search.SearchCommandParameter);
                return;
        }
    }
}