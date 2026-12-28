// Compile-only stub. See ../README.md.
namespace UnityEngine.UI
{
    public class Graphic : Behaviour { public Color color { get; set; } }
    public class MaskableGraphic : Graphic { }
    public class Text : MaskableGraphic { public string text { get; set; } }
    public class Image : MaskableGraphic { public float fillAmount { get; set; } }
    public class Selectable : Behaviour { public bool interactable { get; set; } }

    public class Slider : Selectable
    {
        public float value { get; set; }
        public float minValue { get; set; }
        public float maxValue { get; set; }
    }
}
