using System;
using System.Collections.Generic;

namespace UnfairFlipsAccess.Windowless;

internal sealed class WindowlessSettingsScreen : WindowlessScreen
{
	private const string TagSound = "row.sound";

	private const string TagSave = "row.save";

	private const string TagQuit = "row.quit";

	private const string TagKeys = "row.keys";

	private const string TagSelfTest = "row.selftest";

	public override string Title => "Settings";

	protected override void BuildRows(List<ModRow> rows)
	{
		SettingsSnapshot s = SettingsSim.Capture();
		rows.Add(new ModRow
		{
			Tag = "row.sound",
			Label = "Sound: " + (s.SoundOn ? "on" : "off"),
			Detail = () => "Enter toggles the game's sound. This is the game's own setting, not the mod's -- speech is unaffected either way.",
			Unavailable = () => (!(s.Audio == null)) ? null : "the sound button is not loaded",
			Commit = delegate
			{
				bool flag = SettingsSim.SoundOn(s.Audio);
				try
				{
					s.Audio.Click();
				}
				catch (Exception e)
				{
					ModLog.Error("AudioButton.Click", e);
					Speech.Say("That did not work.");
					return;
				}
				bool flag2 = SettingsSim.SoundOn(s.Audio);
				Speech.Say((flag2 == flag) ? "The sound setting did not change." : ("Sound " + (flag2 ? "on" : "off") + "."));
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.save",
			Label = "Save game",
			Detail = () => "Writes the save file now. The game already saves automatically after every flip.",
			Unavailable = () => (!s.MetaReady) ? "the save manager is not loaded" : null,
			Commit = delegate
			{
				long num = GameBinding.MoneyInCents();
				GameBinding.SaveGame();
				ModLog.Info("SaveGame() called at money=" + num);
				Speech.Say("Save requested.");
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.keys",
			Label = "Read the key list",
			Detail = () => "The same list the H key speaks from anywhere.",
			Commit = delegate
			{
				AccessBehaviour.SpeakHelp();
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.selftest",
			Label = "Run the self test",
			Detail = () => "Checks that every game member the mod reads still exists, and reports how many passed. Run this first if the mod has gone quiet after a game update.",
			Commit = delegate
			{
				SelfTest.RunAndSpeak();
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.quit",
			Label = "Quit the game",
			Detail = () => "The game asks for a second press to confirm. Progress is saved automatically.",
			Unavailable = () => (!(s.Quit == null)) ? null : "the quit button is not loaded",
			Commit = delegate
			{
				try
				{
					s.Quit.Click();
					Speech.Say("Press Enter again to quit. Progress is saved.");
				}
				catch (Exception e2)
				{
					ModLog.Error("QuitButton.Click", e2);
					Speech.Say("That did not work.");
				}
			}
		});
	}
}
