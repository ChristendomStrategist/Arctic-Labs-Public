using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // What the things on the game board are called, and what's said about a click on one
    internal static class BoardNamesTests
    {
        private static void Eq(object expected, object actual, string what)
        {
            if (!Equals(expected, actual))
            {
                throw new System.Exception($"{what}: expected \"{expected}\", got \"{actual}\"");
            }
        }

        private static void Named(string expected, string clicked, string own = null, string parent = null) =>
            Eq(expected, ObjectNames.Of(clicked, own ?? clicked, parent), clicked + (own == null ? "" : " of " + own));

        internal static void Things()
        {
            Named("Inn door", "STW_InnDoor");
            Named("Globe ring", "LOE2_GlobeRing");
            Named("Small clam, closed", "TR_Clam_Small_Closed");
            Named("Green coral", "Coral_Green_Clickable");
            Named("Left faucet", "KAR_Faucet_L");
            Named("Upper left window", "Window_Upper_Left");
            Named("Barrel", "Barrell_Collider (3)");
            Named("Bongo", "Bongo A");
            Named("Barrel and box", "BarrelNBox");
            Named("Snow", "Snow_Cap_Bottom_Mesh", "Lettuce_Board_Snow_Cap_Collider_Bottom_Mesh");
            Named("Rock debris", "RockDebris_Cap_Top_Mesh");
            Named("Stones", "Cap_Bot_Stones");
            // Only its makers' words: the object it's in says it, or nothing does
            Named("Lamp", "Collider", "Clickable", "Lamp_Group");
            Named(null, "Quad_Clickable", "TL_Clickable", "Clickables");
            Named(null, "TL_ShopPhase_Clickables");
            // A word that says something only when nothing else does
            Named("Cube", "TL_Cube");
            Named("Lamp", "Lamp_Cube");
            // The object that answers says more than the one that's clicked
            Named("Inn door", "DoorCollision", "STW_InnDoor");
            // Those the rule can't make sense of
            Named("Rubik's cube", "Rubix_Cube_Collider");
            Named("Fountain", "FountainTop_Coin_Collider");
            Named("Large cactus", "Cactus_L_Collider");
        }

        internal static void Several()
        {
            Eq("candles", ObjectNames.Plural("Candle"), "candle");
            Eq("left gems", ObjectNames.Plural("Left gem"), "left gem");
            Eq("boxes of bombs", ObjectNames.Plural("Box of bombs"), "box of bombs");
            Eq("crates with red cloth", ObjectNames.Plural("Crate with red cloth"), "crate with red cloth");
            Eq("small clams, closed", ObjectNames.Plural("Small clam, closed"), "clam");
            Eq("aloe leaves", ObjectNames.Plural("Aloe leaf"), "leaf");
            Eq("canopies", ObjectNames.Plural("Canopy"), "canopy");
            Eq("arrows by the ballista", ObjectNames.Plural("Arrow by the ballista"), "arrow");
            Eq("Ragnaros runes", ObjectNames.Plural("Ragnaros rune"), "Ragnaros rune");
            // More than one as it is, or nothing to count
            Eq(null, ObjectNames.Plural("Crystals"), "crystals");
            Eq(null, ObjectNames.Plural("Left water"), "water");
            Eq(null, ObjectNames.Plural("Gold teeth"), "teeth");
        }

        internal static void Results()
        {
            Did(ClickResult.Opens, "STW_InnDoor", false, "STW_InnDoorOpen", "STW_InnDoorOpen");
            Did(ClickResult.Closes, "MOP_Mill_Door", false, "MOP_DoorClose");
            Did(ClickResult.Breaks, "Rock", true, "Break1");
            Did(ClickResult.TurnsOn, "TeleporterLever1", true, "GVG_TeleporterLever1Down", "GVG_Teleporter_BulbGlowQuad3On");
            // What happens to something else isn't said of the thing itself, nor is what falls from it
            Did(ClickResult.None, "STW_Well", false, "STW_WellStoneFall", "STW_BucketSwing1");
            Did(ClickResult.None, "Pump_Screw", true, "NAX_Tank_ScrewShootOff");
            Did(ClickResult.None, "Broom", true, "KAR_ChemSet_BroomTakeOff");
            // How it is while something else happens to it
            Did(ClickResult.None, "Door", true, "Door_Closed_Poke");
            // A shake or a glow only when it made no sound
            Did(ClickResult.Shakes, "Crate", true, "STW2_TR_CrateWiggle");
            Did(ClickResult.None, "Crate", false, "STW2_TR_CrateWiggle");
            Did(ClickResult.None, "Crate", true);

            void Did(ClickResult expected, string thing, bool silent, params string[] clips) => Eq(expected, ClickResults.Of(clips, thing, silent), string.Join(", ", clips));
        }
    }
}
