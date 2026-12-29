using System;
using System.Collections.Generic;
using System.IO;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // The text functions everything spoken goes through, and the sound cues' file reader
    internal static class SpokenTests
    {
        private static void Eq(object expected, object actual, string what = "")
        {
            if (!Equals(expected, actual))
            {
                throw new Exception($"{what}: expected \"{expected}\", got \"{actual}\"");
            }
        }

        internal static void Curate()
        {
            SpokenText.SentenceEnds = () => ".!?;";
            Eq("", SpokenText.Curate(null));
            Eq("", SpokenText.Curate("  "));
            Eq("Battlecry: Deal 3 damage.", SpokenText.Curate("<b>Battlecry:</b> Deal 3 damage"));
            Eq("Passive. Your minions have +1 Attack.", SpokenText.Curate("<b>Passive</b>\nYour minions have +1 Attack."));
            Eq("Taunt. Divine Shield.", SpokenText.Curate("<b>Taunt</b> <b>Divine Shield</b>"));
            Eq("Taunt. Divine Shield.", SpokenText.Curate("<b>Taunt</b>\n<b>Divine Shield</b>"));
            // The game's own punctuation is kept, without a full stop after it
            Eq("Passive: +1 Fire Damage.", SpokenText.Curate("<b>Passive:</b>\n+1 Fire Damage"));
            Eq("Activate (2): Draw a card.", SpokenText.Curate("<b>Activate (2):</b>\nDraw a card."));
            Eq("Divine Shield, Taunt, Windfury.", SpokenText.Curate("<b>Divine Shield,</b>\n<b>Taunt,</b>\n<b>Windfury</b>"));
            Eq("Divine Shield, Taunt.", SpokenText.Curate("<b>Divine Shield,</b> <b>Taunt</b>"));
            // Bold at the end of a line isn't always a sentence's end: the next line may go on with it
            Eq("Battlecry: Discover a spell.", SpokenText.Curate("[x]<b>Battlecry: Discover</b>\na spell."));
            Eq("Battlecry: Discover a spell.", SpokenText.Curate("<b>Battlecry:</b> <b>Discover</b>\na spell."));
            Eq("Battlecry: Discover 2 Demons.", SpokenText.Curate("<b><b>Battlecry:</b> Discover</b>\n2 Demons."));
            Eq("Is Reborn with full Health.", SpokenText.Curate("Is <b>Reborn</b>\nwith full Health."));
            Eq("Discover a Temporary Feral Rage or Swipe.", SpokenText.Curate("<b>Discover</b> a <b>Temporary</b>\nFeral Rage or Swipe."));
            Eq("Choose One - Draw a card or Gain 5 Armor.", SpokenText.Curate("<b>Choose One -</b>\nDraw a card or Gain 5 Armor."));
            Eq("Battlecry, Deathrattle, and Rally: Draw a card.", SpokenText.Curate("<b>Battlecry, Deathrattle, and\nRally:</b> Draw a card."));
            // And it is one after a card's layout mark, or another sentence
            Eq("Rush. After this attacks, draw a card.", SpokenText.Curate("[x]<b>Rush</b>\nAfter this attacks,\ndraw a card."));
            Eq("Hero Power. Steelskin. Passive. You can't damage yourself.", SpokenText.Curate("Hero Power. Steelskin. <b>Passive</b>\nYou can't damage yourself."));
            Eq("Rush, Lifesteal. Costs Corpses instead of Mana.", SpokenText.Curate("<b><b>Rush</b>, Lifesteal</b>\nCosts <b>Corpses</b> instead\nof Mana."));
            Eq("Taunt. Deathrattle: Draw a card.", SpokenText.Curate("[x]<b>Taunt </b>\n<b>Deathrattle:</b> Draw a card."));
            Eq("Prepare, Taunt. All minions cost (2) more.", SpokenText.Curate("<b>Prepare, Taunt</b>\nALL minions cost (2) more."));
            Eq("Deal 2 damage to all minions.", SpokenText.Curate("[x]Deal 2 damage to\nALL minions."));
            Eq("Secret Deity.", SpokenText.Curate("Secret Deity [DNT]"));
            Eq("Wait.", SpokenText.Curate("Wait..."));
            Eq("First line. Second one!", SpokenText.Curate("first line. second one!"));
            Eq("227 284, Golden.", SpokenText.Curate("227 284 , Golden"));
            // A language without full stops
            SpokenText.Period = () => "";
            SpokenText.SentenceEnds = () => "";
            Eq("Wait...", SpokenText.Curate("wait..."));
            SpokenText.Period = () => ".";
            SpokenText.SentenceEnds = () => ".!?;";
        }

        internal static void Combine()
        {
            Eq("One. Two! Three", SpokenText.CombineLines(new List<string> { "One", "", "Two!", "Three" }));
            Eq("One. Two", SpokenText.CombineSentences("One", "Two"));
            Eq("One? Two", SpokenText.CombineSentences("One?", "Two"));
            Eq("Two", SpokenText.CombineSentences("", "Two"));
            Eq("Ben, team 2.", SpokenText.EndSentence("Ben, team 2"));
            Eq("Ready!", SpokenText.EndSentence("Ready!"));
            Eq("", SpokenText.EndSentence(""));
            Eq("", SpokenText.HumanizeList(new string[0]));
            Eq("a", SpokenText.HumanizeList(new[] { "a" }));
            Eq("a and b", SpokenText.HumanizeList(new[] { "a", "b" }));
            Eq("a, b and c", SpokenText.HumanizeList(new[] { "a", "b", "c" }));
        }

        internal static void Shorten()
        {
            SpeechOptimizer.IsOrdinal = word => word == "second";
            const string attack = "Your second Wisp attacked your opponent's Boar.";
            Eq("Both minions died.", SpeechOptimizer.Shorten("Your opponent's Boar and your Wisp died.", attack));
            Eq("Your minion died.", SpeechOptimizer.Shorten("Your Wisp died.", attack));
            Eq("Your opponent's minion died.", SpeechOptimizer.Shorten("Your opponent's Boar died.", attack));
            Eq("Both minions took 2 damage.", SpeechOptimizer.Shorten("Your second Wisp and your opponent's Boar took 2 damage.", attack));
            Eq("Both characters took 2 damage.", SpeechOptimizer.Shorten("Your hero and your opponent's Boar took 2 damage.", "Your hero attacked your opponent's Boar."));
            Eq(null, SpeechOptimizer.Shorten("Your Murloc died.", attack), "someone else");
            Eq(null, SpeechOptimizer.Shorten("Your Wisp died.", "You drew a card."), "no attack before it");
            Eq(null, SpeechOptimizer.Shorten("Your Wisp died.", null));
        }

        internal static void Wav()
        {
            byte[] File16(int channels, params short[] samples)
            {
                var stream = new MemoryStream();
                var writer = new BinaryWriter(stream);
                void Id(string id) => writer.Write(id.ToCharArray());
                Id("RIFF");
                writer.Write(0);
                Id("WAVE");
                Id("LIST"); // something else first
                writer.Write(4);
                writer.Write(0);
                Id("fmt ");
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(44100);
                writer.Write(44100 * 2 * channels);
                writer.Write((short)(2 * channels));
                writer.Write((short)16);
                Id("data");
                writer.Write(samples.Length * 2);
                foreach (var sample in samples)
                {
                    writer.Write(sample);
                }
                return stream.ToArray();
            }
            var wav = WavFile.Parse(File16(2, 0, 16384, -32768, 32767));
            Eq(2, wav.Channels);
            Eq(44100, wav.SampleRate);
            Eq(4, wav.Samples.Length);
            Eq(0.5f, wav.Samples[1]);
            Eq(-1f, wav.Samples[2]);
            var padded = File16(1, 16384);
            padded[16] = 3; // odd LIST length, followed by one pad byte
            Eq(0.5f, WavFile.Parse(padded).Samples[0]);
            var truncated = File16(1, 1);
            truncated[52] = 8;
            var invalidSize = File16(1, 1);
            invalidSize[19] = 0x80;
            var shortFormat = File16(1, 1);
            shortFormat[28] = 12;
            foreach (var invalid in new[] { new byte[20], truncated, invalidSize, shortFormat, File16(0, 1), File16(2, 1) })
            {
                try
                {
                    WavFile.Parse(invalid);
                    throw new Exception("invalid WAV accepted");
                }
                catch (FormatException)
                {
                }
            }
        }
    }
}
