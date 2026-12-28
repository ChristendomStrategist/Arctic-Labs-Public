using System;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class CountrySelectBinder : IScreenBinder, IBinderContract
{
	private readonly WindowlessStartCountryScreen _model = new WindowlessStartCountryScreen();

	private AccessibleScreen _screen;

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	public string TargetTypeName => "CCountrySelect";

	public string[] RequiredGameMembers => new string[] { "CCountrySelect.CountrySelected", "CCountrySelect.OnCountryClick", "CCountrySelect.AllowInteraction", "CCountrySelect.SetContextCountry", "CCountrySelect.mpSelectedCountry", "CCountrySelect.SetMPMessage", "CountryView.countryID", "World.countries", "World.nexusCountries" };

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		AccessibilityMgr.ForgetCountryPickMessage();
		_screen = new AccessibleScreen("Select starting country", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true);
		_model.Attach(core);
		_model.UseScreen(gameScreen);
		BuildItems();
		core.SetActiveScreen(_screen);
		FocusFixedCountry();
		string namedAtBind = _model.FixedCountryName();
		core.Output(_model.Header(), SpeechPriority.Critical, null, interrupt: true);
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null) && (_model.Count == 0 || _model.IsFixedStart()))
				{
					BuildItems();
					FocusFixedCountry();
					if (string.IsNullOrEmpty(namedAtBind) && !string.IsNullOrEmpty(_model.FixedCountryName()))
					{
						_core?.Output(_model.Header(), SpeechPriority.Critical, null, interrupt: true);
					}
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private void FocusFixedCountry()
	{
		try
		{
			string text = _model.FixedCountryLabel();
			if (_screen != null && !string.IsNullOrEmpty(text) && !_screen.TryFocusLabel(text))
			{
				PIALog.Warn("CountrySelectBinder: fixed start country '" + text + "' is not in the list");
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public void Refresh()
	{
		int focused = _screen?.FocusedIndex ?? -1;
		BuildItems();
		FocusFixedCountry();
		_screen?.TryFocusIndex(focused);
	}

	public void Unbind()
	{
		_screen = null;
		_core = null;
		_gameScreen = null;
	}

	private void BuildItems()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_model.UseScreen(_gameScreen);
		_model.Refresh();
		_screen.ClearItems();
		if (_model.Count == 0)
		{
			BuildLegacyItems();
			return;
		}
		foreach (ModelRow row in _model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
			{
				Group = captured.Group,
				IsDisabled = false,
				DescriptionProvider = () => (captured.Detail != null) ? captured.Detail() : null,
				OnActivate = delegate
				{
					if (captured.Commit != null)
					{
						captured.Commit();
					}
				}
			});
		}
	}

	private void BuildLegacyItems()
	{
		PIALog.Warn("CountrySelectBinder: country model empty (World.instance.countries not ready)");
		_screen.AddItem(new AccessibleItem("Country list not ready. Wait a moment, then press Escape and re-enter, or click a country with the mouse.", ItemRole.StaticText));
	}
}
