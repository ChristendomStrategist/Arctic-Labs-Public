using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TriviaTVI.Input;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// "Point to ..." questions: a pin moved over a picture (a map of the U.S.
    /// states, the world, the human organs, the solar system, a calendar) with
    /// the arrow keys. A sighted player sees what is under the pin; this names it.
    ///
    /// The names come from the game's own answer tables, whose rows are named
    /// "LocationPickerAnswer_{map}_{kind}_{name}" and hold each region's colour
    /// in the map's picking mask. The mask's pixels are kept by the map
    /// (ColorsInTexture), so the colour under the pin is read there, at the pin's
    /// own position, which is what the game judges when the answer is confirmed.
    ///
    /// Two things the colour alone does not say (both cost right answers before):
    /// the mask carries each region's colour on into the empty space around it, but
    /// transparent there, and the game takes only the opaque part, the one drawn. And
    /// "where exactly" questions want a spot, not a region: the pin has to be within a
    /// small part of the map's width of it, which the game draws as a dashed circle.
    ///
    /// The pin glides while an arrow is held (a short press moves it several
    /// percent); Z zooms in, which halves its speed. Shift with an arrow moves it
    /// one small step instead, by sliding the map under the pin (SetTarget).
    /// </summary>
    internal static class MapPicker
    {
        private static UObj _input;
        private static string _lastSaid;
        private static int _type = -1, _regionType = -1;
        private static int _dataType;
        private static bool? _zoomed;
        private static string _edge;
        private static List<Row> _regions;
        private static int _maskW, _maskH;
        private static (float x, float y)? _stepTarget;
        private static DateTime _stepAt;
        private static readonly HashSet<int> SwallowedArrows = new HashSet<int>();
        private static readonly HashSet<uint> Unmatched = new HashSet<uint>();
        private static string _lastPart, _outsidePending;
        private static bool _covered;
        private static DateTime _outsideSince;
        private static float _tolerance;
        private static (float x, float y) _lastPos;
        // The last question's map: the maps of earlier questions linger beside it.
        private static UObj _asked = UObj.Null;
        private static Mask _mask;

        private struct Row { public string Name; public uint Color; }

        public static void Reset()
        {
            _input = UObj.Null;
            _lastSaid = null;
            _regions = null;
            _zoomed = null;
            _edge = null;
            _stepTarget = null;
            _others = _othersPending = null;
            _outsidePending = _lastPart = null;
        }

        public static UObj Active()
        {
            foreach (var w in Focus.InstancesOf("LocationPickerInputWidget"))
            {
                if (!Widgets.IsShown(w)) continue;
                try { if (w.Call("HasInput") is bool b && b) return w; } catch { }
            }
            return UObj.Null;
        }

        public static void Tick()
        {
            var input = Active();
            if (input.IsNull)
            {
                if (!_input.IsNull) Log.Screen("map closed");
                Reset();
                return;
            }
            var map = input.Obj("MapReference");
            if (map.IsNull) return;
            if (input != _input)
            {
                Open(input, map);
                return;
            }

            if (Screens.Covers(ref _covered)) return;
            if (_covered)
            {
                _covered = false;
                var here = SpotAt(map, Position(map));
                (_lastSaid, _lastPart) = (here.Place, here.Part);
                Speech.Say("Back on the map. " + On(here) + ".");
                return;
            }

            bool zoomed = map.Bool("bZoomedIn");
            if (zoomed != _zoomed)
            {
                _zoomed = zoomed;
                Speech.Say(zoomed ? "Zoomed in, small steps are finer" : "Zoomed out");
            }

            // Copy and Ask the Class put the classmates' faces on the map as pins.
            string others = Others(map);
            if (others != _others)
            {
                if (others == null) _others = null;
                else if (others != _othersPending) { _othersPending = others; _othersSince = DateTime.Now; }
                else if ((DateTime.Now - _othersSince).TotalMilliseconds > 400) { _others = others; Speech.Add(others); }
            }

            var pos = Position(map);
            _lastPos = pos;
            // A Shift step already said where it lands; the pin is still easing there.
            if ((DateTime.Now - _stepAt).TotalMilliseconds < 500) return;
            if (_stepTarget is var (tx, ty) && Math.Abs(tx - pos.x) + Math.Abs(ty - pos.y) > 0.005f)
                Log.Info($"map: step to {tx:0.000},{ty:0.000} but the pin is at {pos.x:0.000},{pos.y:0.000}");
            _stepTarget = null;

            var parts = new List<string>();
            var spot = SpotAt(map, pos);
            string now = spot.Place;
            if (now == _lastSaid || spot.Inside) _outsidePending = null;
            else
            {
                // Gliding over the gap between two areas is no news; stopping in it is.
                if (now != _outsidePending) { _outsidePending = now; _outsideSince = DateTime.Now; }
                if ((DateTime.Now - _outsideSince).TotalMilliseconds < 250) return;
                _outsidePending = null;
            }
            if (now != _lastSaid) parts.Add(spot.Text);
            else if (spot.Part != _lastPart) parts.Add(spot.Part ?? now);
            _lastSaid = now;
            _lastPart = spot.Part;
            string edge = Edge(pos);
            if (edge != _edge)
            {
                if (edge != null) parts.Add(edge);
                _edge = edge;
            }
            if (parts.Count > 0) Speech.Say(string.Join(", ", parts));
        }

        private static string _others, _othersPending;
        private static DateTime _othersSince;

        /// <summary>"Isak: China. Halima and Ava: India.", or null when no answers are pinned.</summary>
        private static string Others(UObj map)
        {
            var at = new List<(string place, List<string> who)>();
            foreach (var pin in map.ObjArray("PassiveMapPins"))
            {
                if (pin.IsNull || !pin.IsLive || !Widgets.IsShown(pin)) continue;
                var face = PinIcon(pin);
                // The right answer's own marker is the solution box's to say.
                if (!face.IsNull && face == map.Obj("CorrectAnswerIcon")) continue;
                if (!(PinAt(pin) is var (x, y))) continue;
                var pos = (x, y);
                var spot = SpotAt(map, pos);
                string place = spot.Inside ? spot.Text : spot.Name == null ? "nothing" : "a spot near " + spot.Name;
                string who = Faces.NameOf(face) ?? "One answer";
                int i = at.FindIndex(a => a.place == place);
                if (i < 0) at.Add((place, new List<string> { who }));
                else at[i].who.Add(who);
            }
            if (at.Count == 0) return null;
            return TextUtil.Sentences(at.OrderByDescending(a => a.who.Count).Select(a => Faces.Chose(a.who, a.place)));
        }

        private static void Open(UObj input, UObj map)
        {
            Question.Asked = Question.Kind.Map;
            _asked = map;
            _input = input;
            ReadQuestion(map);
            ReadMask(map);
            _regions = LoadRegions();
            Unmatched.Clear();
            _mask = MaskOf(map);
            _tolerance = 0;
            try { if (_dataType == 0) _tolerance = Convert.ToSingle(map.Obj("MapData").Call("GetPointTolerance")); }
            catch (Exception ex) { Log.WarnOnce("maptol", "GetPointTolerance: " + ex.Message); }
            Log.Info($"map regions ({_regionType}): {string.Join(", ", _regions.Select(r => $"{r.Name}#{r.Color & 0xFFFFFF:X6}"))}; mask {_maskW}x{_maskH}");
            _zoomed = map.Bool("bZoomedIn");
            var pos = Position(map);
            _edge = Edge(pos);
            var spot = SpotAt(map, pos);
            _lastSaid = spot.Place;
            _lastPart = spot.Part;
            _lastPos = pos;
            string keys = Question.HoldHints(input);
            _others = Others(map);
            Log.Screen($"map {_type} {MapName()} datatype {_dataType} tolerance {_tolerance:0.###} regions {_regions.Count}; keys: {keys}; under {spot.Text}");
            Speech.Say(TextUtil.Sentences(new[]
            {
                MapName(),
                Wanted(),
                Bindings.Movers(false) + (Bindings.OnPad ? " moves the pin" : " move the pin, Shift and an arrow move it one small step") + ZoomHint(),
                keys,
                On(spot),
                _others,
                Prompts.FirstTime(input, "Zoom"),
            }));
        }

        private static string On(Spot spot) => spot.Inside ? "On " + spot.Text : spot.Text;

        /// <summary>
        /// "Where exactly was ..." is judged by how near the pin is, not by the region it
        /// is in: a sighted player sees a dashed circle round the pin, as wide as counts.
        /// </summary>
        private static string Wanted() => _tolerance <= 0 ? null
            : $"An exact spot is wanted: the pin must be within {Percent(_tolerance)} percent of the map's width";

        private static string Percent(double share) => (share * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        private static string ZoomHint()
        {
            string zoom = Bindings.Name("Zoom");
            return zoom == null ? "" : $", {zoom} zooms in and out";
        }

        /// <summary>F4 while the map is up.</summary>
        public static List<string> Status()
        {
            var input = Active();
            if (input.IsNull) return null;
            var map = input.Obj("MapReference");
            var pos = Position(map);
            var spot = SpotAt(map, pos);
            return new List<string>
            {
                MapName(),
                On(spot),
                spot.Inside ? Within(spot, pos) : WayTo(map, spot, pos),
                $"{Math.Round(pos.x * 100)} percent across, {Math.Round(pos.y * 100)} percent down the map",
                Wanted(),
                Others(map),
                Question.HoldHints(input),
                Prompts.Extra(input),
            };
        }

        /// <summary>Dev: "mappin 0.5 0.1" puts the pin there and logs the mask's pixel, alpha and all.</summary>
        public static void PutPin(string arg)
        {
            var at = arg.Split(' ').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var input = Active();
            if (input.IsNull) { Log.Info("mappin: no map"); return; }
            var map = input.Obj("MapReference");
            bool ok = SetTarget(map, at[0], at[1]);
            Log.Info($"mappin {at[0]} {at[1]}: {ok}, {SpotAt(map, (at[0], at[1])).Text}, game's colour now {ColorAtCenter(map):X8}");
        }

        /// <summary>Dev: the pin on the area or the spot of that name.</summary>
        public static string PinOn(string name)
        {
            var input = Active();
            if (input.IsNull || _mask == null || name == null) return null;
            var map = input.Obj("MapReference");
            foreach (var (row, _, x, y) in AllRows())
            {
                var r = RowName.Match(row);
                if (_dataType != 0 || !r.Success || r.Groups[2].Value != "0" || int.Parse(r.Groups[1].Value) != _type) continue;
                if (!string.Equals(TextUtil.Humanize(r.Groups[3].Value), TextUtil.Humanize(name), StringComparison.OrdinalIgnoreCase)) continue;
                return SetTarget(map, x, y) ? $"pin at {x:0.000},{y:0.000}" : null;
            }
            int label = Array.FindIndex(_mask.Names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            if (label < 0) return "no such area: " + name;
            var b = _mask.Box[label];
            int cx = (b.x0 + b.x1) / 2, cy = (b.y0 + b.y1) / 2, at = -1, best = int.MaxValue;
            for (int i = 0; i < _mask.Near.Length; i++)
            {
                if (_mask.Near[i] != label || !_mask.Opaque(i)) continue;
                int dx = i % _mask.W - cx, dy = i / _mask.W - cy;
                if (dx * dx + dy * dy < best) { best = dx * dx + dy * dy; at = i; }
            }
            float px = (at % _mask.W + 0.5f) / _mask.W, py = (at / _mask.W + 0.5f) / _mask.H;
            return SetTarget(map, px, py) ? $"pin at {px:0.000},{py:0.000}" : null;
        }

        // ---- Shift + arrows: one small step ---------------------------------------------

        /// <summary>
        /// Shift with an arrow while a map has the input: the key is kept from the
        /// game and the pin moves one step (1% of the width, the same distance down; a
        /// fifth of that zoomed in: Bahrain is two pixels wide, and a step is ten).
        /// A key the game already has (pressed before Shift) stays the game's.
        /// </summary>
        public static bool OnKey(KeyEvent ev)
        {
            if (ev.Vk != Keys.Left && ev.Vk != Keys.Right && ev.Vk != Keys.Up && ev.Vk != Keys.Down) return false;
            if (!ev.Down) return SwallowedArrows.Remove(ev.Vk);
            if (ev.Repeat ? !SwallowedArrows.Contains(ev.Vk) : !Keys.ShiftDown) return false;
            var input = Active();
            if (input.IsNull) return false;
            var map = input.Obj("MapReference");
            if (map.IsNull) return false;
            SwallowedArrows.Add(ev.Vk);
            Step(map, ev.Vk);
            return true;
        }

        private static void Step(UObj map, int vk)
        {
            var from = _stepTarget ?? Position(map);
            var (dx, dy) = StepSize(map);
            float x = from.x, y = from.y;
            if (vk == Keys.Left) x -= dx;
            if (vk == Keys.Right) x += dx;
            if (vk == Keys.Up) y -= dy;
            if (vk == Keys.Down) y += dy;
            x = Math.Max(0f, Math.Min(1f, x));
            y = Math.Max(0f, Math.Min(1f, y));
            if (!SetTarget(map, x, y)) return;
            _stepTarget = (x, y);
            _stepAt = DateTime.Now;
            var spot = SpotAt(map, (x, y));
            string edge = Edge((x, y));
            _lastSaid = spot.Place;
            _lastPart = spot.Part;
            _edge = edge;
            Speech.Say(spot.Text + (edge == null ? "" : ", " + edge));
        }

        private static (float dx, float dy) StepSize(UObj map)
        {
            float dx = map.Bool("bZoomedIn") ? 0.002f : 0.01f;
            return (dx, _maskW > 0 && _maskH > 0 ? dx * _maskW / _maskH : dx);
        }

        /// <summary>
        /// Puts the pin on a point. The pin stays in the middle and the map slides
        /// under it: NormalizedMapPosition is the map's offset, the pin's point
        /// mirrored (map 0.6 puts the pin at 0.4), and the map eases toward
        /// TargetNormalizedPosition. Its MoveTo leaves the pin alone while the
        /// player has the map.
        /// </summary>
        private static unsafe bool SetTarget(UObj map, float x, float y)
        {
            bool any = false;
            foreach (var name in new[] { "NormalizedMapPosition", "TargetNormalizedPosition" })
            {
                var p = map.Prop(name);
                if (p == null) { Log.WarnOnce("map" + name, "No " + name); continue; }
                float* at = (float*)((byte*)map.P + p.Offset);
                at[0] = 1 - x;
                at[1] = 1 - y;
                any = true;
            }
            return any;
        }

        // ---- what is under the pin ----------------------------------------------------

        private static readonly string[] MapNames =
        {
            "Map of the continents", "World map", "World map", "The orchestra", "The seasons", "The solar system",
            "A week calendar", "A year calendar", "The color wheel", "Map of the U.S. states", "Map of the U.S.",
            "The human organs", "The skeleton",
        };

        private static string MapName() => _type >= 0 && _type < MapNames.Length ? MapNames[_type] : "Map";

        /// <summary>
        /// Regions the mask has but no answer row names (they can never be the
        /// answer), named so moving across them still says where the pin is.
        /// Found with mapsurvey and by walking the pin across them: the U.S.
        /// states no row has, the month missing from the calendar's 3 by 4 grid,
        /// and more than half of the world's countries.
        ///
        /// Not named: 6E2B33, the narrow state east of New York, which is where
        /// Vermont is. The game's "Vermont" row is the coastal state east of it
        /// (New Hampshire's place), and that is what the game accepts for
        /// Vermont; calling the strip "Vermont" too would lead to a wrong answer,
        /// and "New Hampshire" would be wrong on the map.
        /// </summary>
        private static readonly Dictionary<(int, uint), string> Unlisted = new Dictionary<(int, uint), string>
        {
            [(9, 0x662990)] = "Iowa",
            [(9, 0xC4B198)] = "Indiana",
            [(9, 0xF9FCA1)] = "Connecticut",      // east of New York, west of Rhode Island, south of Massachusetts
            [(7, 0x4FFFFE)] = "April",            // first column, second row, before May and June

            // The world's countries no row has, told apart on a drawing of the mask by their
            // shape and neighbours. The mask stretches coasts far out to sea, and gives the
            // small Caribbean islands a thin band each: those go by their group's name.
            [(1, 0xEC407A)] = "Chile", [(1, 0x4CAF50)] = "Argentina", [(1, 0xFF5722)] = "Greenland", [(1, 0x7CB342)] = "Papua New Guinea",
            [(1, 0x8C9EFF)] = "Falkland Islands", [(1, 0xFFE7C0)] = "Somalia", [(1, 0x2E632E)] = "Svalbard", [(1, 0xC62828)] = "Costa Rica",
            [(1, 0x03A9F4)] = "Kazakhstan", [(1, 0xD6C6A5)] = "Solomon Islands", [(1, 0xCC80F9)] = "The Bahamas", [(1, 0x7C7C1C)] = "Malaysia",
            [(1, 0x7B1FA2)] = "Arctic islands north of Russia", [(1, 0x4DD0E1)] = "Nicaragua", [(1, 0xFBC02D)] = "New Caledonia",
            [(1, 0x82B1FF)] = "Uruguay", [(1, 0x9575CD)] = "Mongolia", [(1, 0x009688)] = "Algeria", [(1, 0xA5A83D)] = "Vietnam",
            [(1, 0xF06292)] = "Libya", [(1, 0x6A1B9A)] = "Yemen", [(1, 0x37B7A1)] = "Guyana", [(1, 0xD32F2F)] = "Guatemala", [(1, 0x8D6E63)] = "Mali",
            [(1, 0x9CCC65)] = "Dominican Republic", [(1, 0xAED581)] = "Venezuela", [(1, 0xFFB74D)] = "Chad", [(1, 0x42A5F5)] = "Finland",
            [(1, 0x1E88E5)] = "Niger", [(1, 0x4DB6AC)] = "Namibia", [(1, 0x81C784)] = "Ukraine", [(1, 0x00ACC1)] = "North Korea",
            [(1, 0x8E432F)] = "Nigeria", [(1, 0x76FF03)] = "Lesser Antilles", [(1, 0xAB47BC)] = "Afghanistan", [(1, 0xFFF176)] = "Myanmar",
            [(1, 0xEA80FC)] = "Turks and Caicos Islands", [(1, 0xB2AB7B)] = "Uzbekistan", [(1, 0x388E3C)] = "French Guiana",
            [(1, 0xFFBC00)] = "Trinidad and Tobago", [(1, 0xF4511E)] = "Zambia", [(1, 0xFFEE58)] = "Turkmenistan", [(1, 0x209B9E)] = "South Sudan",
            [(1, 0x039BE5)] = "Morocco", [(1, 0xAD1457)] = "Cameroon", [(1, 0xD84315)] = "Central African Republic", [(1, 0x3AC5CC)] = "Romania",
            [(1, 0xD16843)] = "Lesser Antilles", [(1, 0x4E342E)] = "Ivory Coast", [(1, 0x38BA95)] = "Lesser Antilles",
            [(1, 0x718C56)] = "Lesser Antilles", [(1, 0x309985)] = "Lesser Antilles", [(1, 0x00E5FF)] = "Lesser Antilles",
            [(1, 0x40C4FF)] = "Vanuatu", [(1, 0x1565C0)] = "Bulgaria", [(1, 0xE64A19)] = "Paraguay", [(1, 0x3949AB)] = "Suriname",
            [(1, 0xE53935)] = "Honduras", [(1, 0x724DC1)] = "Belize", [(1, 0x80D8FF)] = "Republic of the Congo", [(1, 0x007D87)] = "Andaman Islands",
            [(1, 0x845E6D)] = "Kyrgyzstan", [(1, 0x5D4037)] = "Western Sahara", [(1, 0xB9F6CA)] = "Gabon", [(1, 0x512DA8)] = "Laos",
            [(1, 0x448AFF)] = "Azerbaijan", [(1, 0xEF6C00)] = "Kashmir", [(1, 0xDB5858)] = "Lesser Antilles", [(1, 0xD65690)] = "Lesser Antilles",
            [(1, 0x4527A0)] = "Syria", [(1, 0xF4FF81)] = "Burkina Faso", [(1, 0x0091EA)] = "Eritrea", [(1, 0xC6FF00)] = "Lesser Antilles",
            [(1, 0x00E676)] = "Lesser Antilles", [(1, 0x303F9F)] = "Guinea", [(1, 0x1DE9B6)] = "Lesser Antilles", [(1, 0xFFF59D)] = "Faroe Islands",
            [(1, 0x8CB3D3)] = "Latvia", [(1, 0xEF9A9A)] = "Djibouti", [(1, 0xCCFF90)] = "Uganda", [(1, 0xFFD180)] = "Serbia",
            [(1, 0x723C8E)] = "Bangladesh", [(1, 0x7B96AA)] = "Tajikistan", [(1, 0xBF8DE2)] = "Malawi", [(1, 0x9B5F2A)] = "Estonia",
            [(1, 0xDB95B2)] = "Senegal", [(1, 0x880E4F)] = "Nepal", [(1, 0x283593)] = "Lithuania", [(1, 0xB2FF59)] = "Georgia",
            [(1, 0x5C7599)] = "Benin", [(1, 0x2E7D32)] = "Lesotho", [(1, 0x2979FF)] = "Slovakia", [(1, 0xFFFF8D)] = "Cyprus",
            [(1, 0xFF6D00)] = "Israel", [(1, 0xD88E6A)] = "Cayman Islands", [(1, 0x4C5993)] = "Sierra Leone", [(1, 0xFF80AB)] = "Togo",
            [(1, 0xD50000)] = "Moldova", [(1, 0x34594E)] = "Qatar", [(1, 0x1B52CE)] = "Burundi", [(1, 0x9F6AAA)] = "Guinea-Bissau",
            [(1, 0xA37333)] = "Bosnia and Herzegovina", [(1, 0xDD2C00)] = "Albania", [(1, 0xF50057)] = "Lebanon", [(1, 0x00BFA5)] = "Slovenia",
            [(1, 0x0A95A0)] = "Armenia", [(1, 0x18FFFF)] = "Bhutan", [(1, 0x2E2991)] = "Sao Tome and Principe", [(1, 0x3D5AFE)] = "Montenegro",
            [(1, 0x4C787A)] = "Luxembourg", [(1, 0x55C68B)] = "Brunei", [(1, 0x5BA36C)] = "Eswatini", [(1, 0x64DD17)] = "North Macedonia",
            [(1, 0x7C4DFF)] = "Equatorial Guinea", [(1, 0x833387)] = "Kosovo", [(1, 0xA36445)] = "Virgin Islands", [(1, 0xC51162)] = "Rwanda",
            [(1, 0xFFD600)] = "Liechtenstein", [(1, 0x795ABF)] = "The Gambia", [(1, 0xF9A825)] = "Fiji", [(1, 0xFF9100)] = "Puerto Rico",
        };

        /// <summary>The answer row (or the mod's own name) for a mask colour, or null.</summary>
        private static string Named(uint c, List<Row> regions, int regionType)
        {
            Row best = default;
            int bestDist = 13;
            foreach (var r in regions)
            {
                int d = ColorDistance(c, r.Color & 0xFFFFFF);
                // "UK", "England" and "United Kingdom" are rows of one colour: the fullest name.
                if (d < bestDist || d == bestDist && best.Name != null && r.Name.Length > best.Name.Length) { bestDist = d; best = r; }
            }
            // Two regions can have nearly the same colour (Fiji and Thailand): the exact one first.
            if (best.Name != null && bestDist == 0) return best.Name;
            return Unlisted.TryGetValue((regionType, c), out var known) ? known : best.Name;
        }

        // ---- the mask: what is drawn where ------------------------------------------------

        /// <summary>
        /// A picking mask, copied once and kept: every pixel's region. An opaque pixel
        /// is that region, and counts as it. The rest is the space around the drawing:
        /// its own colour is only the mask's way of filling it, so each such pixel is
        /// given the nearest region, as are regions no answer names (the bones and the
        /// organ the mod cannot name either, some specks of land).
        /// </summary>
        private sealed class Mask
        {
            public int W, H;
            public uint[] Px;
            public short[] Near;
            public string[] Names;
            public (int x0, int x1, int y0, int y1)[] Box;

            public bool Opaque(int i) => Px[i] >> 24 >= 240;
            public int At((float x, float y) pos) =>
                Math.Max(0, Math.Min(H - 1, (int)(pos.y * H))) * W + Math.Max(0, Math.Min(W - 1, (int)(pos.x * W)));
        }

        private static readonly Dictionary<int, Mask> Masks = new Dictionary<int, Mask>();

        private struct Spot
        {
            public string Name;      // the region, or the one nearest to it
            public bool Inside;      // on what is drawn, not in the empty space beside it
            public string Part;      // "northeast", where an exact spot is wanted
            public int Label;
            public string Place => Inside ? Name : Name == null ? "Nothing here" : "Outside " + Name;
            public string Text => Part == null ? Place : Place + ", " + Part;
        }

        private static Spot SpotAt(UObj map, (float x, float y) pos)
        {
            var m = _mask;
            if (m == null)
            {
                // No mask to read: the game's own colour under the pin.
                uint now = ColorAtCenter(map);
                string name = _regions == null || (now & 0xFFFFFF) == 0 ? null : Named(now & 0xFFFFFF, _regions, _regionType);
                return new Spot { Name = name, Inside = name != null && now >> 24 >= 240, Label = -1 };
            }
            int i = m.At(pos);
            int label = m.Near[i];
            var spot = new Spot { Label = label, Name = label < 0 ? null : m.Names[label], Inside = m.Opaque(i) };
            if (spot.Inside)
            {
                uint c = m.Px[i] & 0xFFFFFF;
                if (Named(c, _regions, _regionType) == null)
                {
                    if (Unmatched.Add(c)) Log.Info($"map: no region for colour {c:X6} at {pos.x:0.000},{pos.y:0.000}");
                    spot.Name = spot.Name == null ? "Unnamed region" : "Unnamed region near " + spot.Name;
                    return spot;
                }
            }
            if (_dataType == 0 && label >= 0) spot.Part = PartOf(m, label, pos);
            return spot;
        }

        /// <summary>"northeast", "middle": where in a region's outline a point is, when that matters for the spot wanted.</summary>
        private static string PartOf(Mask m, int label, (float x, float y) pos)
        {
            var b = m.Box[label];
            int w = b.x1 - b.x0 + 1, h = b.y1 - b.y0 + 1;
            // Small enough that the pin counts wherever in it the spot is.
            if (Math.Max(w, h) <= _tolerance * m.W) return null;
            float u = (pos.x * m.W - b.x0) / w, v = (pos.y * m.H - b.y0) / h;
            string ns = v < 1 / 3f ? "north" : v > 2 / 3f ? "south" : "", ew = u < 1 / 3f ? "west" : u > 2 / 3f ? "east" : "";
            return ns + ew == "" ? "middle" : ns + ew;
        }

        /// <summary>"60 percent across Virginia, 45 percent down it", where an exact spot is wanted.</summary>
        private static string Within(Spot spot, (float x, float y) pos)
        {
            if (spot.Part == null || _mask == null) return null;
            var b = _mask.Box[spot.Label];
            double u = (pos.x * _mask.W - b.x0) / (b.x1 - b.x0 + 1), v = (pos.y * _mask.H - b.y0) / (b.y1 - b.y0 + 1);
            return $"{Math.Round(u * 100)} percent across {spot.Name}, {Math.Round(v * 100)} percent down it";
        }

        /// <summary>"June is 22 small steps left and 3 up", for a pin in the empty space.</summary>
        private static string WayTo(UObj map, Spot spot, (float x, float y) pos)
        {
            var m = _mask;
            if (m == null || spot.Label < 0) return null;
            int px = m.At(pos) % m.W, py = m.At(pos) / m.W, bx = 0, by = 0;
            long best = long.MaxValue;
            var b = m.Box[spot.Label];
            for (int y = b.y0; y <= b.y1; y++)
                for (int x = b.x0; x <= b.x1; x++)
                {
                    int i = y * m.W + x;
                    if (m.Near[i] != spot.Label || !m.Opaque(i)) continue;
                    long d = (long)(x - px) * (x - px) + (long)(y - py) * (y - py);
                    if (d < best) { best = d; bx = x; by = y; }
                }
            if (best == long.MaxValue) return null;
            var (dx, dy) = StepSize(map);
            int sx = (int)Math.Ceiling(Math.Abs(bx - px) / (dx * m.W) - 0.01), sy = (int)Math.Ceiling(Math.Abs(by - py) / (dy * m.H) - 0.01);
            var way = new List<string>();
            if (sx > 0) way.Add($"{sx} {(bx < px ? "left" : "right")}");
            if (sy > 0) way.Add($"{sy} {(by < py ? "up" : "down")}");
            return way.Count == 0 ? null : $"{spot.Name} is {string.Join(" and ", way)}, in small steps";
        }

        /// <summary>
        /// The mask to name places by. The world's cities are picked on the continents,
        /// and "Europe" says little about where Paris is while a player who sees has the
        /// coastlines: the countries' mask, which lies on the same drawing, names them.
        /// </summary>
        private static Mask MaskOf(UObj map)
        {
            try
            {
                uint[] px = null;
                if (_type == 2 && (Masks.ContainsKey(1) || (px = CopyMask(map, 1)) != null))
                {
                    _regionType = 1;
                    _regions = LoadRegions(1);
                }
                if (Masks.TryGetValue(_regionType, out var known)) return known;
                px = px ?? LiveMask(map);
                if (px == null) return null;
                return Masks[_regionType] = Build(px, _maskW, _maskH);
            }
            catch (Exception ex)
            {
                Log.Error("map mask: " + ex);
                return null;
            }
        }

        private static unsafe uint[] LiveMask(UObj map)
        {
            var p = map.Prop("ColorsInTexture");
            if (p == null || _maskW <= 0 || _maskH <= 0) return null;
            byte* arr = (byte*)map.P + p.Offset;
            return Pixels(*(IntPtr*)arr, *(int*)(arr + 8));
        }

        private static unsafe uint[] Pixels(IntPtr data, int num)
        {
            if (data == IntPtr.Zero || num != _maskW * _maskH) return null;
            var px = new uint[num];   // FColor: B G R A, as the answer tables store it
            fixed (uint* to = px) Buffer.MemoryCopy((void*)data, to, num * 4L, num * 4L);
            return px;
        }

        /// <summary>
        /// Another map's mask: the live map copies it in with its own CopyTextureToArray,
        /// its data and pixels set aside meanwhile and put back after.
        /// </summary>
        private static unsafe uint[] CopyMask(UObj map, int type)
        {
            var data = MapDatas().FirstOrDefault(e => e.type == type).data;
            var dataProp = map.Prop("MapData");
            var colorsProp = map.Prop("ColorsInTexture");
            if (data.IsNull || dataProp == null || colorsProp == null) return null;
            if (!(data.Call("GetPickingMask") is UObj tex) || tex.IsNull) return null;
            int w = Convert.ToInt32(tex.Call("Blueprint_GetSizeX")), h = Convert.ToInt32(tex.Call("Blueprint_GetSizeY"));
            if (w != _maskW || h != _maskH) { Log.Warn($"map: mask {type} is {w}x{h}"); return null; }
            byte* slot = (byte*)map.P + dataProp.Offset, arr = (byte*)map.P + colorsProp.Offset;
            IntPtr savedData = *(IntPtr*)slot, savedPixels = *(IntPtr*)arr;
            long savedCounts = *(long*)(arr + 8);
            try
            {
                *(IntPtr*)slot = data.P;
                *(IntPtr*)arr = IntPtr.Zero;
                *(long*)(arr + 8) = 0;
                map.Call("CopyTextureToArray");
                return Pixels(*(IntPtr*)arr, *(int*)(arr + 8));
            }
            finally
            {
                if (*(IntPtr*)arr != savedPixels && *(IntPtr*)arr != IntPtr.Zero) Globals.Free(*(IntPtr*)arr);
                *(IntPtr*)arr = savedPixels;
                *(long*)(arr + 8) = savedCounts;
                *(IntPtr*)slot = savedData;
            }
        }

        private static Mask Build(uint[] px, int w, int h)
        {
            var started = DateTime.Now;
            int num = px.Length;
            var m = new Mask { W = w, H = h, Px = px, Near = new short[num] };
            var names = new List<string>();
            var box = new List<(int x0, int x1, int y0, int y1)>();
            var labelOf = new Dictionary<string, short>();
            var colorLabel = new Dictionary<uint, short>();
            var near = m.Near;
            var queue = new int[num];
            int head = 0, tail = 0;
            for (int i = 0; i < num; i++)
            {
                near[i] = -1;
                if (!m.Opaque(i)) continue;
                uint c = px[i] & 0xFFFFFF;
                if (!colorLabel.TryGetValue(c, out short label))
                {
                    string name = Named(c, _regions, _regionType);
                    if (name == null) label = -1;
                    else if (!labelOf.TryGetValue(name, out label))
                    {
                        label = (short)names.Count;
                        labelOf[name] = label;
                        names.Add(name);
                        box.Add((w, -1, h, -1));
                    }
                    colorLabel[c] = label;
                }
                if (label < 0) continue;
                near[i] = label;
                queue[tail++] = i;
                int x = i % w, y = i / w;
                var b = box[label];
                box[label] = (Math.Min(b.x0, x), Math.Max(b.x1, x), Math.Min(b.y0, y), Math.Max(b.y1, y));
            }
            m.Names = names.ToArray();
            m.Box = box.ToArray();
            int drawn = tail;
            // Breadth first from every named pixel at once: each other pixel takes
            // the label of the first named region to reach it.
            while (head < tail)
            {
                int i = queue[head++];
                short l = near[i];
                int x = i % w;
                if (x > 0 && near[i - 1] < 0) { near[i - 1] = l; queue[tail++] = i - 1; }
                if (x < w - 1 && near[i + 1] < 0) { near[i + 1] = l; queue[tail++] = i + 1; }
                if (i >= w && near[i - w] < 0) { near[i - w] = l; queue[tail++] = i - w; }
                if (i + w < num && near[i + w] < 0) { near[i + w] = l; queue[tail++] = i + w; }
            }
            Log.Info($"map: mask {_regionType}, {names.Count} regions on {100.0 * drawn / num:0.0} percent of the picture, read in {(DateTime.Now - started).TotalMilliseconds:0} ms");
            return m;
        }

        // ---- after the answer ---------------------------------------------------------------

        /// <summary>
        /// Where an exact spot was: the solution box gives only a name ("Jamestown, VA"), and
        /// a marker on the map shows the place. Null until the marker is up.
        /// </summary>
        public static string AnswerSpot(bool alone)
        {
            if (_dataType != 0 || _mask == null) return null;
            var map = _asked;
            if (map.IsNull || !map.IsLive) return null;
            var right = map.Obj("CorrectAnswerIcon");
            if (right.IsNull) return null;
            foreach (var pin in map.ObjArray("PassiveMapPins"))
            {
                if (pin.IsNull || !pin.IsLive || PinIcon(pin) != right || !(PinAt(pin) is var (x, y))) continue;
                if (_regions == null) _regions = LoadRegions(_regionType);
                var spot = SpotAt(map, (x, y));
                string text = spot.Inside ? "It is in " + spot.Text : "It is " + spot.Text.Substring(0, 1).ToLowerInvariant() + spot.Text.Substring(1);
                text += NextTo(map, spot, (x, y));
                if (!alone) return text;
                double dx = x - _lastPos.x, dy = (y - _lastPos.y) * _mask.H / _mask.W;
                string far = Percent(Math.Sqrt(dx * dx + dy * dy));
                return far == "0" ? text + ", right under your pin" : $"{text}, {far} percent of the map's width from your pin";
            }
            return null;
        }

        /// <summary>
        /// ", close to Montana", for a spot near a border: the map is drawn roughly, and
        /// a place in Montana can come out just south of it.
        /// </summary>
        private static string NextTo(UObj map, Spot spot, (float x, float y) pos)
        {
            const float near = 0.01f;
            var names = new List<string>();
            foreach (var (dx, dy) in new[] { (0f, -1f), (1f, 0f), (0f, 1f), (-1f, 0f), (0.7f, -0.7f), (0.7f, 0.7f), (-0.7f, 0.7f), (-0.7f, -0.7f) })
            {
                var other = SpotAt(map, (pos.x + dx * near, pos.y + dy * near * _mask.W / _mask.H));
                if (other.Inside && other.Name != null && other.Name != spot.Name && !names.Contains(other.Name)) names.Add(other.Name);
            }
            return names.Count == 0 ? "" : ", close to " + Faces.List(names);
        }

        /// <summary>What a place on the last question's map is called, for the players' answers.</summary>
        public static string Called((float x, float y) pos)
        {
            if (_mask == null || _asked.IsNull || !_asked.IsLive) return null;
            if (_regions == null) _regions = LoadRegions(_regionType);
            var spot = SpotAt(_asked, pos);
            return spot.Inside ? spot.Text : spot.Name == null ? "nothing" : "a spot near " + spot.Name;
        }

        private static unsafe UObj PinIcon(UObj pin)
        {
            var cp = pin.Prop("CurrentConfiguration");
            if (cp == null || cp.Struct.IsNull) return UObj.Null;
            var icon = Reflect.FindProp(cp.Struct, "Icon");
            return icon == null ? UObj.Null : Values.ReadObject((IntPtr)((byte*)pin.P + cp.Offset + icon.Offset), icon);
        }

        private static unsafe (float x, float y)? PinAt(UObj pin)
        {
            var pp = pin.Prop("NormalizedPosition");
            if (pp == null) return null;
            float* f = (float*)((byte*)pin.P + pp.Offset);
            return (f[0], f[1]);
        }

        private static int ColorDistance(uint a, uint b) =>
            Math.Abs((int)(a & 0xFF) - (int)(b & 0xFF)) + Math.Abs((int)(a >> 8 & 0xFF) - (int)(b >> 8 & 0xFF)) + Math.Abs((int)(a >> 16 & 0xFF) - (int)(b >> 16 & 0xFF));

        private static uint ColorAtCenter(UObj map)
        {
            try
            {
                if (map.Call("GetColorAtCenter") is byte[] b && b.Length >= 4)
                    return (uint)(b[0] | b[1] << 8 | b[2] << 16 | b[3] << 24);
            }
            catch (Exception ex) { Log.WarnOnce("mapcolor", "GetColorAtCenter failed: " + ex.Message); }
            return 0;
        }

        /// <summary>Dev, on any map question: what the mod says for every exact spot the game can ask for.</summary>
        public static void Spots()
        {
            var input = Active();
            if (input.IsNull) { Log.Info("mapspots: no map"); return; }
            var map = input.Obj("MapReference");
            var (type, dataType, tolerance, regions, regionType, mask) = (_type, _dataType, _tolerance, _regions, _regionType, _mask);
            try
            {
                _dataType = 0;
                foreach (var (name, _, x, y) in AllRows())
                {
                    var r = RowName.Match(name);
                    if (!r.Success || r.Groups[2].Value != "0") continue;
                    int t = int.Parse(r.Groups[1].Value);
                    _regionType = t == 10 ? 9 : 1;
                    _tolerance = Convert.ToSingle(MapDatas().First(e => e.type == t).data.Call("GetPointTolerance"));
                    _regions = LoadRegions(_regionType);
                    if (!Masks.TryGetValue(_regionType, out _mask)) Masks[_regionType] = _mask = Build(CopyMask(map, _regionType), _maskW, _maskH);
                    var spot = SpotAt(map, (x, y));
                    Log.Info($"mapspots: {t} {TextUtil.Humanize(r.Groups[3].Value)} at {x:0.0000},{y:0.0000} within {_tolerance}: {spot.Text}. {(spot.Inside ? Within(spot, (x, y)) : WayTo(map, spot, (x, y)))}");
                }
            }
            finally { (_type, _dataType, _tolerance, _regions, _regionType, _mask) = (type, dataType, tolerance, regions, regionType, mask); }
        }

        /// <summary>Dev: every mask colour no answer row names, with its size and centre.</summary>
        public static unsafe void Scan()
        {
            var input = Active();
            if (input.IsNull) { Log.Info("mapscan: no map"); return; }
            var map = input.Obj("MapReference");
            var p = map.Prop("ColorsInTexture");
            if (p == null || _maskW <= 0) { Log.Info("mapscan: no mask"); return; }
            byte* arr = (byte*)map.P + p.Offset;
            uint* data = *(uint**)arr;
            int num = *(int*)(arr + 8);
            if (data == null || num != _maskW * _maskH) { Log.Info($"mapscan: {num} pixels for {_maskW}x{_maskH}"); return; }
            var stats = new Dictionary<uint, (long sx, long sy, int n)>();
            for (int i = 0; i < num; i++)
            {
                uint c = data[i] & 0xFFFFFF;
                stats.TryGetValue(c, out var s);
                stats[c] = (s.sx + i % _maskW, s.sy + i / _maskW, s.n + 1);
            }
            var named = new HashSet<uint>(_regions.Select(r => r.Color & 0xFFFFFF));
            foreach (var kv in stats.OrderByDescending(k => k.Value.n))
            {
                if (named.Contains(kv.Key) || kv.Value.n < 20) continue;
                var s = kv.Value;
                Unlisted.TryGetValue((_regionType, kv.Key), out var known);
                Log.Info($"mapscan: {kv.Key:X6} {s.n} px around {(double)s.sx / s.n / _maskW:0.000},{(double)s.sy / s.n / _maskH:0.000} {known}");
            }
            Log.Info($"mapscan: {stats.Count} colours, {named.Count} named");
        }

        /// <summary>
        /// Dev, on any map question: every map the game has, checked against its
        /// answer tables. Each map's picking mask is copied in by the map's own
        /// CopyTextureToArray into a fresh array (the map's own array and data are
        /// put back after), and compared with the area rows: rows whose colour the
        /// mask lacks, and mask colours no row names, with their size and centre.
        /// Written to dump\mapsurvey.txt. (On the class default object the copy
        /// crashes: it needs a constructed map.)
        /// </summary>
        public static unsafe void Survey()
        {
            var sb = new System.Text.StringBuilder();
            void Line(string s) { sb.AppendLine(s); Log.Info("mapsurvey: " + s); }

            var maps = Objects.FirstInstanceOf(Objects.FindClass("LocationPickerMaps"));
            var input = Active();
            var cdo = input.IsNull ? UObj.Null : input.Obj("MapReference");
            if (maps.IsNull || cdo.IsNull) { Line($"maps asset {(maps.IsNull ? "not loaded" : "found")}, {(cdo.IsNull ? "no map question on screen" : "map found")}"); return; }
            var dataProp = cdo.Prop("MapData");
            var colorsProp = cdo.Prop("ColorsInTexture");
            if (dataProp == null || colorsProp == null) { Line("missing MapData or ColorsInTexture"); return; }

            var rows = AllRows()
                .Select(r => (m: RowName.Match(r.Item1), color: r.Item2 & 0xFFFFFF, x: r.Item3, y: r.Item4))
                .Where(r => r.m.Success)
                .Select(r => (type: int.Parse(r.m.Groups[1].Value), area: r.m.Groups[2].Value == "1", name: TextUtil.Humanize(r.m.Groups[3].Value), r.color, r.x, r.y))
                .Distinct().ToList();
            Line($"{rows.Count} answer rows");

            var entries = MapDatas();

            byte* slot = (byte*)cdo.P + dataProp.Offset;
            byte* arr = (byte*)cdo.P + colorsProp.Offset;
            IntPtr savedData = *(IntPtr*)slot;
            // The map's own array (data, count, capacity): the copies go to fresh ones.
            IntPtr savedPixels = *(IntPtr*)arr;
            long savedCounts = *(long*)(arr + 8);
            foreach (var (type, data) in entries.OrderBy(e => e.type))
            {
                string title = type < MapNames.Length ? MapNames[type] : "type " + type;
                try
                {
                    if (data.IsNull) { Line($"{type} {title}: no map data"); continue; }
                    var tex = data.Call("GetPickingMask") is UObj t ? t : UObj.Null;
                    if (tex.IsNull) { Line($"{type} {title}: {data.Name} has no picking mask loaded"); continue; }
                    int w = Convert.ToInt32(tex.Call("Blueprint_GetSizeX")), h = Convert.ToInt32(tex.Call("Blueprint_GetSizeY"));
                    Log.Info($"mapsurvey: copying {type} {tex.Name} {w}x{h}");
                    *(IntPtr*)slot = data.P;
                    *(IntPtr*)arr = IntPtr.Zero;
                    *(long*)(arr + 8) = 0;
                    cdo.Call("CopyTextureToArray");
                    uint* px = *(uint**)arr;
                    int num = *(int*)(arr + 8);
                    if (px == null || num != w * h) { Line($"{type} {title}: {tex.Name} {w}x{h} copied {num} pixels"); continue; }
                    // The mask itself, to draw and look at: B G R A, w by h.
                    var raw = new byte[num * 4];
                    System.Runtime.InteropServices.Marshal.Copy((IntPtr)px, raw, 0, raw.Length);
                    System.IO.Directory.CreateDirectory(Commands.DumpDir);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Commands.DumpDir, $"mask{type}_{w}x{h}.raw"), raw);

                    var stats = new Dictionary<uint, (long sx, long sy, int n)>();
                    for (int i = 0; i < num; i++)
                    {
                        uint c = px[i] & 0xFFFFFF;
                        stats.TryGetValue(c, out var s);
                        stats[c] = (s.sx + i % w, s.sy + i / w, s.n + 1);
                    }
                    int regionType = type == 10 ? 9 : type == 2 ? 0 : type;
                    var areas = rows.Where(r => r.type == regionType && r.area).ToList();
                    int points = rows.Count(r => r.type == type && !r.area);
                    foreach (var r in rows.Where(r => r.type == type && !r.area)) sb.AppendLine($"  spot {r.name} at {r.x:0.0000},{r.y:0.0000}");
                    Line($"{type} {title}: {data.Name} mask {tex.Name} {w}x{h}, {stats.Count} colours, {areas.Count} areas (of {regionType}), {points} points");
                    foreach (var r in areas)
                        if (!stats.Keys.Any(c => ColorDistance(c, r.color) < 13)) Line($"  area not in mask: {r.name} #{r.color:X6}");
                    foreach (var kv in stats.OrderByDescending(k => k.Value.n))
                    {
                        if (kv.Value.n < 20 || areas.Any(r => ColorDistance(kv.Key, r.color) < 13)) continue;
                        var s = kv.Value;
                        Unlisted.TryGetValue((regionType, kv.Key), out var known);
                        Line($"  unnamed #{kv.Key:X6} {s.n} px around {(double)s.sx / s.n / w:0.000},{(double)s.sy / s.n / h:0.000} {known}");
                    }
                    foreach (var r in areas.OrderBy(r => r.name))
                    {
                        var hit = stats.Where(k => ColorDistance(k.Key, r.color) < 13).Select(k => k.Value).ToList();
                        if (hit.Count == 0) continue;
                        long n = hit.Sum(x => (long)x.n);
                        sb.AppendLine($"  {r.name} #{r.color:X6} {n} px around {hit.Sum(x => x.sx) / (double)n / w:0.000},{hit.Sum(x => x.sy) / (double)n / h:0.000}");
                    }
                }
                catch (Exception ex) { Line($"{type} {title}: {ex.GetType().Name} {ex.Message}"); }
                finally
                {
                    if (*(IntPtr*)arr != savedPixels && *(IntPtr*)arr != IntPtr.Zero) Globals.Free(*(IntPtr*)arr);
                    *(IntPtr*)arr = savedPixels;
                    *(long*)(arr + 8) = savedCounts;
                    *(IntPtr*)slot = savedData;
                }
            }
            System.IO.Directory.CreateDirectory(Commands.DumpDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Commands.DumpDir, "mapsurvey.txt"), sb.ToString());
            Log.Info("mapsurvey -> mapsurvey.txt");
        }

        private static (float x, float y) Position(UObj map)
        {
            try
            {
                if (map.Call("GetNormalizedHandlePosition") is byte[] b && b.Length >= 8)
                    return (BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4));
            }
            catch { }
            return (0.5f, 0.5f);
        }

        /// <summary>"Left edge" when the pin has gone as far as it can.</summary>
        private static string Edge((float x, float y) pos)
        {
            var edges = new List<string>();
            if (pos.y <= 0.005f) edges.Add("top");
            if (pos.y >= 0.995f) edges.Add("bottom");
            if (pos.x <= 0.005f) edges.Add("left");
            if (pos.x >= 0.995f) edges.Add("right");
            if (edges.Count == 0) return null;
            string s = string.Join(" ", edges) + " edge";
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        // ---- the question, the mask and the answer tables -------------------------------

        /// <remarks>
        /// The states and screens of earlier map questions linger: a calendar asked after a
        /// map of the states was read as that map. The screen this very map belongs to has
        /// the right question; failing that, the latest state is the likeliest.
        /// </remarks>
        private static void ReadQuestion(UObj map)
        {
            _type = -1;
            _dataType = 1;
            Focus.ForgetInstances();
            var asked = Focus.InstancesOf("LocationPickerQuestionUI").Where(u => u.Obj("NavigableMap") == map).ToList();
            if (asked.Count == 0) Log.Warn("No question screen owns this map.");
            foreach (var state in asked.Concat(Focus.InstancesOf("LocationPickerState").AsEnumerable().Reverse()))
            {
                var wrapper = state.Obj("QuestionBlueprintWrapper");
                if (wrapper.IsNull || !wrapper.IsLive) continue;
                try
                {
                    if (!(wrapper.Call("GetAsLocationPicker") is byte[] q) || q.Length < 0xC2) continue;
                    _type = q[0xC0];
                    _dataType = q[0xC1];
                    return;
                }
                catch (Exception ex) { Log.WarnOnce("mapq", "GetAsLocationPicker failed: " + ex.Message); }
            }
        }

        private static void ReadMask(UObj map)
        {
            _maskW = _maskH = 0;
            try
            {
                var data = map.Obj("MapData");
                if (!data.IsNull && data.Call("GetPickingMask") is UObj tex && !tex.IsNull)
                {
                    _maskW = Convert.ToInt32(tex.Call("Blueprint_GetSizeX"));
                    _maskH = Convert.ToInt32(tex.Call("Blueprint_GetSizeY"));
                }
            }
            catch (Exception ex) { Log.WarnOnce("mapmask", "Picking mask size: " + ex.Message); }
        }

        /// <summary>Every map's data, by EMapImageType.</summary>
        private static unsafe List<(int type, UObj data)> MapDatas()
        {
            var entries = new List<(int type, UObj data)>();
            var maps = Objects.FirstInstanceOf(Objects.FindClass("LocationPickerMaps"));
            var typeProp = maps.IsNull ? null : maps.Prop("TypeToMap");
            if (typeProp == null) return entries;
            // TypeToMap: TMap<EMapImageType, LocationPickerMapData*>, 24-byte set elements.
            byte* tm = (byte*)maps.P + typeProp.Offset;
            byte* elems = *(byte**)tm;
            int count = *(int*)(tm + 8);
            for (int i = 0; i < count && elems != null; i++)
                entries.Add((elems[i * 24], new UObj(*(IntPtr*)(elems + i * 24 + 8))));
            return entries;
        }

        private static readonly Regex RowName = new Regex(@"^LocationPickerAnswer_(\d+)_(\d+)_(.+)$");

        /// <summary>
        /// The regions of this map: the area rows of every answer table for it.
        /// A map whose answers are points (cities) is picked on the mask of an
        /// area map (the U.S. cities on the states, the world's cities on the
        /// continents), and names those regions.
        /// </summary>
        private static List<Row> LoadRegions() => LoadRegions(_regionType = _type == 10 ? 9 : _type == 2 ? 0 : _type);

        private static List<Row> LoadRegions(int regionType)
        {
            var rows = new List<Row>();
            var seen = new HashSet<string>();
            foreach (var (name, color, _, _) in AllRows())
            {
                var m = RowName.Match(name);
                if (!m.Success || int.Parse(m.Groups[1].Value) != regionType || m.Groups[2].Value != "1") continue;
                if (!seen.Add(name)) continue;
                rows.Add(new Row { Name = TextUtil.Humanize(m.Groups[3].Value), Color = color });
            }
            return rows;
        }

        private static unsafe List<(string, uint, float, float)> AllRows()
        {
            var all = new List<(string, uint, float, float)>();
            foreach (var o in Objects.All())
            {
                if (o.IsDefault || !o.IsA("DataTable")) continue;
                var rs = o.Obj("RowStruct");
                if (rs.IsNull || rs.Name != "LocationPickerAnswerData") continue;
                // RowMap: a TMap<FName, uint8*>, read as its sparse array (24-byte pairs).
                byte* rowMap = (byte*)o.P + 0x30;
                IntPtr data = *(IntPtr*)rowMap;
                int num = *(int*)(rowMap + 8);
                int free = *(int*)(rowMap + 52);
                if (data == IntPtr.Zero || num <= 0 || num > 5000 || free != 0) { Log.Info($"map table {o.Name}: {num} rows, {free} free, skipped"); continue; }
                for (int i = 0; i < num; i++)
                {
                    byte* e = (byte*)data + i * 24;
                    byte* row = *(byte**)(e + 8);
                    if (row == null) continue;
                    all.Add((Names.Read((IntPtr)e), *(uint*)(row + 0x10), *(float*)(row + 8), *(float*)(row + 12)));   // LocationPickerAnswerData: Color, Point
                }
            }
            return all;
        }
    }
}
