using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Sliders. The game wraps IwUI's CIwUISlider in a RingSliderController
    /// with a caption, min and max labels and minus/plus buttons. The mod
    /// treats the whole thing as one control and sets the value directly with
    /// CIwUISlider::SetValue, which clamps it and fires OnSliderChanged the
    /// same way dragging does.
    /// </summary>
    internal static class SliderWidget
    {
        public static UiNode Body(UiNode n) =>
            n.Class == "CIwUISlider" ? n : n.Find(x => x.Class == "CIwUISlider");

        /// <summary>A name for the slider: its caption, else the element it sits in.</summary>
        private static string Label(UiNode container)
        {
            string caption = container.Find(x => x.NameIs("SliderCaption"))?.Text;
            if (!string.IsNullOrEmpty(caption)) return caption;
            for (var p = container; p != null; p = p.Parent)
            {
                string name = p.Name;
                if (!string.IsNullOrEmpty(name) && name[0] != '#' && !name.StartsWith("SliderBody"))
                {
                    string h = Labels.Humanize(name).Replace(" Slider", "").Replace("Slider", "").Trim();
                    if (h.Length > 0) return h;
                }
            }
            return Loc.Get("role_slider");
        }

        public static Item ToItem(UiNode container)
        {
            var body = Body(container);
            if (body == null) return null;
            uint addr = body.Addr;
            return new Item
            {
                Node = body,
                Kind = ItemKind.Slider,
                Label = Label(container),
                Value = Describe(body),
                Key = ItemBuilder.Key(body),
                Adjust = step => Step(addr, step),
                Activate = () => Speech.Say(Describe(ModThread.Screen?.Find(n => n.Addr == addr) ?? body)),
            };
        }

        public static string Describe(UiNode body) =>
            Loc.Get("slider_value", body.SliderValue, body.SliderMin, body.SliderMax);

        /// <summary>Move by <paramref name="step"/>; int.MinValue / int.MaxValue go to the ends.</summary>
        public static void Step(uint bodyAddr, int step)
        {
            var body = ModThread.Screen?.Find(n => n.Addr == bodyAddr);
            if (body == null) return;
            long target = step == int.MinValue ? body.SliderMin
                        : step == int.MaxValue ? body.SliderMax
                        : (long)body.SliderValue + step;
            if (target < body.SliderMin) target = body.SliderMin;
            if (target > body.SliderMax) target = body.SliderMax;
            if (target == body.SliderValue)
            {
                Speech.Say(TextUtil.Join(Loc.Get(step < 0 ? "slider_at_min" : "slider_at_max"), Describe(body)));
                return;
            }
            GameCalls.SetSliderValue(bodyAddr, (short)target);
            var now = ModThread.SnapshotNow()?.Find(n => n.Addr == bodyAddr);
            Speech.Say(now != null ? now.SliderValue.ToString() : target.ToString());
        }
    }
}
