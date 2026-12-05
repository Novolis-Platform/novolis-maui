using System.Reflection;

namespace Novolis.Maui.Agent;

internal static class AgentInputPrimaryClick
{
    internal static void Invoke(VisualElement target)
    {
        if (TryToggleCheckBox(target) || TryToggleSwitch(target) || TryClickButton(target))
            return;

        target.Focus();
    }

    private static bool TryToggleCheckBox(VisualElement target)
    {
        if (target is not CheckBox check)
            return false;
        check.IsChecked = !check.IsChecked;
        return true;
    }

    private static bool TryToggleSwitch(VisualElement target)
    {
        if (target is not Switch toggle)
            return false;
        toggle.IsToggled = !toggle.IsToggled;
        return true;
    }

    private static bool TryClickButton(VisualElement target)
    {
        if (target is not Button button)
            return false;

        if (button.Command is { } command && command.CanExecute(button.CommandParameter))
        {
            command.Execute(button.CommandParameter);
            return true;
        }

        var clicked = typeof(Button).GetMethod(
            "SendClicked",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (clicked is null)
            return false;

        clicked.Invoke(button, null);
        return true;
    }
}