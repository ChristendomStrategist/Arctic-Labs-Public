using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// State of specific widget classes (checkbox ticks, slider values). These
    /// fields are read into the snapshot by UiReader, so this stays pure.
    /// </summary>
    internal static class Widgets
    {
        public static bool? IsChecked(UiNode n) => n.Checked;
        public static string FieldText(UiNode n) => n.Caption;
        public static string SliderValue(UiNode n) => Loc.Get("slider_value", n.SliderValue, n.SliderMin, n.SliderMax);
    }
}
