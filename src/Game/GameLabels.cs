using System;
using Skyless.Assets.Code.Skyless.UI.Presenters.Generic;
using Skyless.Assets.Code.Skyless.UI.Presenters.Hold;
using TMPro;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Names for the game's picture-only controls: equipment slots, prospect
    /// slots, cargo icons and the locomotive's stat badges in the Hold.
    /// Returns null for anything else, which then falls back to its own text.
    /// </summary>
    internal static class GameLabels
    {
        /// <summary>Returned for a control that should not be listed at all (its text is read on its own).</summary>
        public const string Skip = "\u0000skip";

        /// <summary>
        /// A port's list of places (Stories and Shops tabs, then the places) fades in only
        /// while the mouse is over the area name; it works all the same, so list it.
        /// </summary>
        public static bool ShownOnHover(Transform t)
        {
            if (t.name == "DropdownTab") return false;
            var p = t.parent;
            return p != null && p.name == "LocationList";
        }

        /// <summary>A bare number the HUD shows beside a picture: say what it counts.</summary>
        public static string ForText(GameObject go, string text)
        {
            if (go == null) return null;
            switch (go.name)
            {
                case "Fuel Num": return "Fuel " + text;
                case "Supplies Num": return "Supplies " + text;
                case "HoldText": return "Hold " + Of(text);
                case "CurrencyText": return text + " sovereigns";
                case "SovereignText": return text + " sovereigns";
                case "OccupiedHold":
                    {
                        // "6" and "/12" are two texts; read them as one.
                        var max = go.transform.parent != null ? go.transform.parent.Find("MaxHold") : null;
                        var tm = max != null ? U.Get<TMPro.TMP_Text>(max.gameObject) : null;
                        return "Hold " + text + (tm != null ? " of " + tm.text.Trim().TrimStart('/') : "");
                    }
                case "MaxHold": return "";
                case "Text":
                    if (go.transform.parent != null && go.transform.parent.name == "Currency") return text + " sovereigns";
                    if (go.transform.parent != null && go.transform.parent.name == "SovereignsContainer")
                    {
                        // The trade's effect on the purse: "-40" is 40 to pay.
                        int v;
                        if (int.TryParse(text.Replace(",", ""), out v))
                            return v < 0 ? "Total to pay: " + (-v) + " sovereigns" : v > 0 ? "Total to receive: " + v + " sovereigns" : "Total: nothing";
                    }
                    break;

                case "CrewText": return "Crew " + Of(text);
            }
            return null;
        }

        private static string Of(string text) { return text.Replace("/", " of "); }

        public static string For(GameObject go)
        {
            if (go == null) return null;
            try
            {
                var t = go.transform;
                if (go.name == "AvatarImage" && t.parent != null && t.parent.name == "Avatar") return "Captain's profile";
                if (go.name == "ExitButton") return "Close";
                if (go.name == "BuyingResetContainer" || go.name == "SellingResetContainer") return "Reset amounts";
                if (t.parent != null && t.parent.name == "ZoomControl")
                {
                    if (go.name == "PlusButton") return "Zoom in";
                    if (go.name == "MinusButton") return "Zoom out";
                }
                if (t.parent != null && t.parent.name == "RegionName")
                {
                    if (go.name == "ArrowRight") return "Next region";
                    if (go.name == "ArrowLeft") return "Previous region";
                }
                if (t.parent != null && t.parent.name == "RightHandHeaderArrows")
                {
                    if (go.name == "Left") return "Previous panel";
                    if (go.name == "Right") return "Next panel";
                }
                var qp = U.Get<Skyless.Assets.Code.Skyless.UI.Presenters.Generic.QualityPreviewPresenter>(go);
                if (qp != null)
                {
                    string qn;
                    if (Patches.QualityNames.TryGetValue(qp.Pointer, out qn))
                    {
                        string lv = qp.LevelText != null && qp.LevelText.gameObject.activeInHierarchy ? qp.LevelText.text : "";
                        qn = Speech.Clean(qn);
                        return lv.Length > 0 && !qn.EndsWith(" " + lv) ? qn + ", " + lv : qn;
                    }
                }
                var hthing = U.Get<HoldThingPresenter>(go);
                if (hthing != null)
                {
                    var pp = hthing.Possession;
                    string n = pp != null ? Speech.Clean(pp.Name) : "";
                    if (n.Length > 0)
                    {
                        string q = hthing.QuantityText != null ? hthing.QuantityText.text : "";
                        bool contraband = hthing.ContrabandIcon != null && hthing.ContrabandIcon.gameObject.activeInHierarchy;
                        return n + (q.Length > 0 ? ", " + q : "") + (contraband ? ", contraband" : "");
                    }
                }
                if (go.name == "Face" && Near<Skyless.Assets.Code.Skyless.UI.Presenters.Bazaar.BazaarItemPresenter>(t) != null)
                {
                    // A prospect: what the card says, and whether it is already taken.
                    var claimed = t.Find("Content/Description/DescriptionTextContainer/Text/Claimed");
                    string text = Ui.JoinedTexts(t);
                    if (claimed != null && claimed.gameObject.activeInHierarchy) text = Speech.EndSentence(text) + " Claimed.";
                    return text;
                }
                var idx = U.Get<Skyless.Assets.Code.Skyless.UI.Presenters.HUD.IndexItemPresenter>(go);
                if (idx != null)
                {
                    // A port's place or shop: its name lives on the presenter, the text child is blank.
                    string n = null;
                    try { n = idx.Text; } catch { }
                    if (string.IsNullOrEmpty(n)) try { var a = idx.Area; if (a != null) n = a.Name; } catch { }
                    if (string.IsNullOrEmpty(n)) try { var sh = idx.Shop; if (sh != null) n = sh.Name; } catch { }
                    if (!string.IsNullOrEmpty(n)) return Speech.Clean(n);
                }
                if (go.name == "StoriesBtn" || go.name == "ShopsBtn")
                {
                    return go.name == "StoriesBtn" ? "Stories tab" : "Shops tab";
                }
                // A story result's icon is a picture beside its sentence ("You've gained 4 x Supplies").
                // Standard, Quest, Thing, Objective... results all draw one beside their text.
                if (go.name == "Icon")
                    for (var up = t.parent; up != null && up != t.parent.parent.parent; up = up.parent)
                        if (up.name.Contains("ResultPresenter")) return Skip;
                var slot = Near<EquipmentSlotPresenter>(t);
                if (slot != null) return EquipmentSlot(slot);
                var prospect = Near<ProspectSlotPresenter>(t);
                if (prospect != null) return ProspectSlot(prospect);
                var thing = Near<ThingPossessionPresenter>(t);
                if (thing != null) return Thing(thing);
                var equip = Near<EquipmentPresenter>(t);
                if (equip != null) return Equipment(equip);
                var hold = U.InParent<HoldPresenter>(t);
                if (hold != null) return HoldStat(hold, t);
            }
            catch (Exception e) { Log.Error("game label " + go.name, e); }
            return null;
        }

        /// <summary>The component on the object or up to two parents above it.</summary>
        private static T Near<T>(Transform t) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
        {
            for (int i = 0; i < 3 && t != null; i++, t = t.parent)
            {
                var c = U.Get<T>(t);
                if (c != null) return c;
            }
            return null;
        }

        private static string EquipmentSlot(EquipmentSlotPresenter p)
        {
            var s = p._slot;
            if (s == null) return "Equipment slot";
            string kind = SlotWord(s.Category);
            string item = null;
            try { var e = s.EquippedItem; if (e != null && e.AssociatedQuality != null) item = e.AssociatedQuality.Name; } catch { }
            if (string.IsNullOrEmpty(item))
            {
                try { var ep = p._equipment; if (ep != null && ep.Equipment != null && ep.Equipment.AssociatedQuality != null) item = ep.Equipment.AssociatedQuality.Name; } catch { }
            }
            string state = !string.IsNullOrEmpty(item) ? Speech.Clean(item) : (s.Active ? "empty" : "not available on this locomotive");
            return kind + " slot: " + state;
        }

        private static string SlotWord(Failbetter.Interfaces.Enums.Category c)
        {
            switch (c)
            {
                case Failbetter.Interfaces.Enums.Category.SmallWeapon: return "Small weapon";
                case Failbetter.Interfaces.Enums.Category.LargeWeapon: return "Large weapon";
                case Failbetter.Interfaces.Enums.Category.Weapon: return "Weapon";
                case Failbetter.Interfaces.Enums.Category.Bridge: return "Bridge";
                case Failbetter.Interfaces.Enums.Category.Plating: return "Plating";
                case Failbetter.Interfaces.Enums.Category.Auxiliary: return "Auxiliary";
                case Failbetter.Interfaces.Enums.Category.Engine: return "Engine";
                case Failbetter.Interfaces.Enums.Category.Scout: return "Scout";
                default: return Ui.Humanize(c.ToString());
            }
        }

        private static string ProspectSlot(ProspectSlotPresenter p)
        {
            var pr = p._prospect;
            if (pr == null) return "Prospect slot, empty";
            return "Prospect: " + Speech.Clean(pr.Name);
        }

        private static string Thing(ThingPossessionPresenter p)
        {
            var pp = p.Possession;
            string name = pp != null ? Speech.Clean(pp.Name) : "";
            string count = "";
            try { if (p.Quantity != null && p.Quantity.activeInHierarchy && p.QuantityText != null) count = p.QuantityText.text; } catch { }
            if (string.IsNullOrEmpty(name)) return null;
            return string.IsNullOrEmpty(count) ? name : name + ", " + count;
        }

        private static string Equipment(EquipmentPresenter p)
        {
            var e = p._equipment;
            if (e == null || e.AssociatedQuality == null) return null;
            return Speech.Clean(e.AssociatedQuality.Name);
        }

        /// <summary>Hull, quarters and fuel badges show only numbers.</summary>
        private static string HoldStat(HoldPresenter h, Transform t)
        {
            if (Inside(h.Hull, t)) return "Hull " + h.Hull.text.Replace("/", " of ");
            if (Inside(h.Quarters, t)) return "Crew " + h.Quarters.text.Replace("/", " of ");
            if (Inside(h.FuelEfficiency, t)) return "Fuel efficiency " + h.FuelEfficiency.text;
            return null;
        }

        private static bool Inside(TextMeshProUGUI text, Transform t)
        {
            return text != null && (text.transform == t || text.transform.IsChildOf(t));
        }
    }
}
