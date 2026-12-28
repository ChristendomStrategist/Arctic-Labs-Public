using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TriviaTVI.UE;

namespace TriviaTVI.Ui
{
    /// <summary>
    /// Presses UMG widgets the way a mouse would, by broadcasting their multicast
    /// delegates: an FMulticastScriptDelegate is a TArray of
    /// FScriptDelegate { FWeakObjectPtr Object; FName FunctionName; } (16 bytes),
    /// and Broadcast() is "ProcessEvent each bound function with the params".
    /// </summary>
    internal static unsafe class Actions
    {
        /// <summary>Number of functions bound to a multicast delegate property.</summary>
        public static int BoundCount(UObj w, string delegateProp)
        {
            var p = w.Prop(delegateProp);
            if (p == null) return 0;
            return new TArray((IntPtr)((byte*)w.P + p.Offset)).Num;
        }

        /// <summary>Calls every function bound to the delegate with the given raw params (may be null).</summary>
        public static int Broadcast(UObj w, string delegateProp, byte[] parms = null)
        {
            var p = w.Prop(delegateProp);
            if (p == null) return 0;
            var arr = new TArray((IntPtr)((byte*)w.P + p.Offset));
            // Copy the bindings first: a handler may rebind the delegate.
            var targets = new List<(UObj obj, string fn)>();
            for (int i = 0; i < arr.Num; i++)
            {
                IntPtr d = arr.ElemAddr(i, 16);
                var obj = Objects.ResolveWeak(d);
                string fn = Names.Read((IntPtr)((byte*)d + 8));
                if (!obj.IsNull) targets.Add((obj, fn));
            }
            int called = 0;
            foreach (var (obj, fnName) in targets)
            {
                if (!obj.IsLive) continue;
                var fn = Reflect.FindFunction(obj.Class, fnName);
                if (fn.IsNull) { Log.Warn($"{delegateProp}: {obj.ClassName}.{fnName} not found"); continue; }
                if (Settings.Verbose)
                    Log.Debug($"{delegateProp} -> {obj.ClassName}.{fnName}({string.Join(", ", Reflect.Params(fn).Select(q => q.Type + " " + q.Name + (q.PropertyClass.IsNull ? "" : ":" + q.PropertyClass.Name)))})");
                int size = Math.Max(fn.ParmsSize, 1);
                IntPtr buf = Marshal.AllocHGlobal(size + 16);
                try
                {
                    for (int b = 0; b < size + 16; b++) ((byte*)buf)[b] = 0;
                    if (parms != null) Marshal.Copy(parms, 0, buf, Math.Min(parms.Length, size));
                    Invoke.ProcessEvent(obj.P, fn.P, buf);
                    called++;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            return called;
        }

        /// <summary>A full click: pressed, released, clicked (whichever are bound).</summary>
        public static bool Click(UObj button)
        {
            if (button.IsNull || !button.IsLive) return false;
            Log.Debug($"click {button.Name} in {OwnerName(button)}");
            int n = 0;
            n += Broadcast(button, "OnPressed");
            n += Broadcast(button, "OnReleased");
            if (button.IsLive) n += Broadcast(button, "OnClicked");
            // GSS's RefButton (mail rows, shop lists) reports clicks through its own
            // delegate, passing the row widget it belongs to (WidgetParent).
            var refProp = button.IsLive ? button.Prop("OnClickedReferenced") : null;
            if (refProp != null && refProp.Signature.IsNull == false)
            {
                // OpenMail(RefButton* Button, UserWidget* Mail): fill each object
                // parameter with whichever of the two fits its class.
                var parent = button.Obj("WidgetParent");
                var parms = new byte[Math.Max((int)refProp.Signature.ParmsSize, 16)];
                foreach (var q in Reflect.Params(refProp.Signature))
                {
                    if (q.Type != "ObjectProperty")
                    {
                        // FloatButton passes its own Value (the fuel order's "200" adds 200 litres).
                        var own = ButtonValue(button, q);
                        if (own != null && q.Offset + q.ElementSize <= parms.Length)
                            Marshal.Copy((IntPtr)((byte*)button.P + own.Offset), parms, q.Offset, q.ElementSize);
                        continue;
                    }
                    if (q.Offset + 8 > parms.Length) continue;
                    UObj v = !q.PropertyClass.IsNull && button.IsA(q.PropertyClass) ? button
                        : !parent.IsNull && (q.PropertyClass.IsNull || parent.IsA(q.PropertyClass)) ? parent : UObj.Null;
                    BitConverter.GetBytes(v.P.ToInt64()).CopyTo(parms, q.Offset);
                }
                n += Broadcast(button, "OnClickedReferenced", parms);
            }
            return n > 0;
        }

        /// <summary>
        /// The button's own property that a delegate parameter stands for: one of
        /// the same name, else "Value", else the only one of that type the
        /// button's class adds.
        /// </summary>
        private static PropInfo ButtonValue(UObj button, PropInfo param)
        {
            var p = Reflect.FindProp(button.Class, param.Name);
            if (p != null && p.Type == param.Type) return p;
            p = Reflect.FindProp(button.Class, "Value");
            if (p != null && p.Type == param.Type) return p;
            var same = Reflect.OwnProps(button.Class).Where(x => x.Type == param.Type).ToList();
            return same.Count == 1 ? same[0] : null;
        }

        public static void Hover(UObj w, bool on)
        {
            if (w.IsNull || !w.IsLive) return;
            Broadcast(w, on ? "OnHovered" : "OnUnhovered");
        }

        public static void SetChecked(UObj checkBox, bool on)
        {
            // ECheckBoxState: Unchecked 0, Checked 1, Undetermined 2.
            checkBox.Call("SetIsChecked", on);
            Broadcast(checkBox, "OnCheckStateChanged", new byte[] { (byte)(on ? 1 : 0) });
        }

        public static void SetSlider(UObj slider, float value)
        {
            slider.Call("SetValue", value);
            Broadcast(slider, "OnValueChanged", BitConverter.GetBytes(value));
            Broadcast(slider, "OnMouseCaptureEnd");
        }

        public static void SetSpinBox(UObj spin, float value)
        {
            spin.Call("SetValue", value);
            // OnValueChanged(float); OnValueCommitted(float, ETextCommit::OnEnter = 1)
            Broadcast(spin, "OnValueChanged", BitConverter.GetBytes(value));
            var committed = new byte[8];
            BitConverter.GetBytes(value).CopyTo(committed, 0);
            committed[4] = 1;
            Broadcast(spin, "OnValueCommitted", committed);
        }

        /// <summary>ComboBoxString.SetSelectedOption broadcasts OnSelectionChanged itself.</summary>
        public static void SetComboOption(UObj combo, string option)
        {
            combo.Call("SetSelectedOption", option);
        }

        public static string OwnerName(UObj w)
        {
            for (var o = w.Outer; !o.IsNull; o = o.Outer)
                if (o.IsA(Widgets.UserWidgetClass)) return o.ClassName;
            return "?";
        }
    }
}
