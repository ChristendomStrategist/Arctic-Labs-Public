using System;
using System.IO;
using System.Reflection;
using BepInEx;
using UnfairFlipsAccess.Windowless;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnfairFlipsAccess;

[BepInPlugin("com.julianlee.unfairflipsaccess", "Unfair Flips Access", "0.3.0")]
public class Plugin : BaseUnityPlugin
{
	public const string Guid = "com.julianlee.unfairflipsaccess";

	public const string Name = "Unfair Flips Access";

	public const string Version = "0.3.0";

	private void Awake()
	{
		string text;
		try
		{
			text = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
		}
		catch
		{
			text = ".";
		}
		ModLog.Init(text);
		ModLog.Info("Unfair Flips Access v0.3.0 starting. plugin dir: " + text);
		ModLog.Info("Unity " + Application.unityVersion + ", platform " + Application.platform);
		Speech.Init();
		base.gameObject.AddComponent<AccessBehaviour>();
		EndingWatcher.Install();
		SceneManager.sceneLoaded += OnSceneLoaded;
		Speech.Say("Unfair Flips access 0.3.0 loaded. Space flips the coin. The arrow keys read the game. Press H for the key list.");
		ModLog.Info("Unfair Flips Access ready.");
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		try
		{
			ModLog.Info("scene loaded: " + scene.name + " -- invalidating cached roots");
			GameBinding.Invalidate();
			CoinSim.Reset();
			MessageWatcher.Reset();
			EndingWatcher.Reset();
			AccessBehaviour.OnSceneChanged();
		}
		catch (Exception e)
		{
			ModLog.Error("OnSceneLoaded", e);
		}
	}

	private void OnDestroy()
	{
		try
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			EndingWatcher.Uninstall();
			Speech.Shutdown();
		}
		catch
		{
		}
	}
}
