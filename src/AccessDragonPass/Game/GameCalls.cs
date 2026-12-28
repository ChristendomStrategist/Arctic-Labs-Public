using AccessDragonPass.Ui;

namespace AccessDragonPass.Game
{
    /// <summary>
    /// Game functions the mod asks the game thread to call. Never call these
    /// from inside <see cref="GameThread.RunParked"/>: the game is parked there.
    /// </summary>
    internal static class GameCalls
    {
        /// <summary>Press and release a button, as a click would. Returns false if the game did not respond.</summary>
        public static bool PressButton(uint button) => Press(button, IwUi.Fn_ButtonSetPressed);

        /// <summary>Open a text field's editor, as a click would.</summary>
        public static bool PressTextField(uint field) => Press(field, IwUi.Fn_TextFieldSetPressed);

        private static bool Press(uint element, uint setPressedRva)
        {
            uint fn = GameImage.Rva(setPressedRva);
            if (GameThread.Call(fn, element, 1) == null) return false;
            if (GameThread.Call(fn, element, 0) == null) return false;
            Log.Debug($"pressed {element:X8} via {setPressedRva:X}");
            return true;
        }

        /// <summary>
        /// Tap a PickListView row, as the row's own key handler does: toggle
        /// its selected state, then tell the list (and through it the screen)
        /// which index was tapped.
        /// </summary>
        public static bool TapListItem(uint item)
        {
            uint notify = 0, index = 0;
            GameThread.RunParked(() =>
            {
                notify = Mem.U32(Mem.U32(item) + 4 * IwUi.VtSlot_ListItmNotify);
                index = Mem.U32(item + IwUi.ListItm_Index);
            });
            if (notify == 0) return false;
            if (GameThread.Call(GameImage.Rva(IwUi.Fn_ListItmToggleSelect), item) == null) return false;
            return GameThread.Call(notify, item, index, 0, 0) != null;
        }

        /// <summary>Tap a person's portrait (CPersonModel), as clicking it would.</summary>
        public static bool TapPerson(uint model)
        {
            uint owner = 0, index = 0;
            GameThread.RunParked(() =>
            {
                owner = Mem.U32(model + IwUi.Person_Owner);
                index = Mem.U32(model + IwUi.Person_Index);
            });
            if (owner == 0) return false;
            return GameThread.Call(GameImage.Rva(IwUi.Fn_PersonSelect), owner, index) != null;
        }

        /// <summary>Select a ListFilter segment, as tapping it would: refilters the list and centres the strip.</summary>
        public static bool TapFilterSegment(uint segment)
        {
            uint strip = 0;
            GameThread.RunParked(() => strip = Mem.U32(segment + IwUi.FilterSegment_Strip));
            if (strip == 0) return false;
            return GameThread.Call(GameImage.Rva(IwUi.Fn_SegmentsTapped), strip, segment) != null;
        }

        /// <summary>Set a slider's value, as dragging it would.</summary>
        public static bool SetSliderValue(uint slider, short value) =>
            GameThread.Call(GameImage.Rva(IwUi.Fn_SliderSetValue), slider, (uint)(ushort)value) != null;

        /// <summary>Check or uncheck a checkbox, firing its OnCheckboxChecked handlers as a click would.</summary>
        public static bool SetChecked(uint checkbox, bool value)
        {
            // CCheckBox's own tap handler marks the box as tapped by the player before
            // toggling it; handlers such as the clan ring's ignore changes without the mark.
            GameThread.RunParked(() =>
            {
                if (GameImage.ClassOf(checkbox) == "CCheckBox") Mem.W8(checkbox + IwUi.CCheckBox_UserTapped, 1);
            });
            bool ok = GameThread.Call(GameImage.Rva(IwUi.Fn_CheckboxSetChecked), checkbox, value ? 1u : 0u) != null;
            Log.Debug($"set checked {checkbox:X8} = {value}: {ok}");
            return ok;
        }
    }
}
