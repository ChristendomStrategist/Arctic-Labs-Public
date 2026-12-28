using System;
using System.Collections;
using System.Collections.Generic;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

// Load, Save and Publish: the saved scenarios as a list, with what can be done to each on Enter.
public sealed class SCFilesBinder : SCFormBinder
{
	private readonly Dictionary<string, object> _known = new Dictionary<string, object>();

	public SCFilesBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	private bool Saving => TargetTypeName == "SaveScenarioScreen";

	private bool Publishing => TargetTypeName == "PublishScenarioScreen";

	protected override Transform FormRoot => null;

	private static object Api => GameRef.Static("ScenarioCreatorAPI", "Instance");

	private List<object> Files()
	{
		List<object> files = new List<object>();
		foreach (object button in (GameRef.Get(Target, "buttons") as IEnumerable) ?? new object[0])
		{
			if (button is Component component && component != null)
			{
				files.Add(button);
			}
		}
		return files;
	}

	protected override string ExtraSignature()
	{
		string all = GameRef.Bool(Target, "isLocked") ? "locked" : "";
		foreach (object file in Files())
		{
			all += ((Component)file).GetInstanceID() + ",";
		}
		return all;
	}

	protected override string Intro()
	{
		int n = Files().Count;
		return (n == 0) ? "No saved scenarios" : GameRef.Count(n, "saved scenario");
	}

	protected override void AddFields()
	{
		if (Saving)
		{
			Component input = GameRef.Get(Target, "m_filenameInput") as Component;
			AddField(new SCField { Kind = SCFieldKind.Edit, Comp = input, At = input.transform, Row = new SCRow(), Label = "File name" });
			Row("ok", "Save", ItemRole.Button, delegate
			{
				if (GameRef.Bool(Target, "m_saveButton.isEnabled"))
				{
					GameRef.Call(Target, "OnSaveScenarioClicked");
				}
				else
				{
					Say("Give it a file name first.");
				}
			}, () => "Asks first when a scenario with this name is already there.");
		}
		Group("Saved scenarios");
		foreach (object item in Files())
		{
			object file = item;
			string name = GameRef.Get(file, "filename") as string;
			AccessibleItem row = Row("file " + name, name, ItemRole.ListItem, () => Open(file, name), () => About(name));
			row.ValueProvider = () => Publishing ? GameRef.Clean(GameRef.Get(file, "publishStatusLabel.text") as string) : null;
		}
		if (Files().Count == 0)
		{
			Text("none", "None yet");
		}
		Group("Finish");
		Row("cancel", Publishing ? "Close" : "Cancel", ItemRole.Button, GoBack);
	}

	private string About(string name)
	{
		if (!_known.TryGetValue(name, out object info))
		{
			info = GameRef.TryCall(Api, "GetScenarioInformation", name);
			_known[name] = info;
		}
		string title = GameRef.Clean(GameRef.Get(info, "scenTitle") as string);
		string author = GameRef.Clean(GameRef.Get(info, "scenAuthorName") as string);
		string edited = GameRef.Clean(GameRef.Get(info, "scenEditedDate") as string);
		return GameRef.Sentence((title == name) ? null : title, GameRef.Clean(GameRef.Get(info, "scenDescription") as string), string.IsNullOrEmpty(author) ? null : "By " + author, string.IsNullOrEmpty(edited) ? null : "Last changed " + edited, Saving ? "Enter uses this name" : "Enter lists what can be done with it");
	}

	private void Open(object file, string name)
	{
		if (GameRef.Bool(Target, "isLocked"))
		{
			Say("Wait until the last job is finished.");
			return;
		}
		GameRef.Call(Target, "OnScenarioItemClicked", name);
		if (Saving)
		{
			Rebuild();
			FocusKey("ok");
			Say("File name " + name + ". Save.");
			return;
		}
		List<KeyValuePair<string, Action>> menu = new List<KeyValuePair<string, Action>>();
		void Add(string label, string method)
		{
			menu.Add(new KeyValuePair<string, Action>(label, () => GameRef.Call(Target, method)));
		}
		if (Publishing)
		{
			bool published = GameRef.Get(Target, "m_republishButton") is Component again && again.gameObject.activeSelf;
			Add(published ? "Update it on the Steam Workshop" : "Publish it on the Steam Workshop", published ? "OnRepublishClicked" : "OnPublishClicked");
			object list = GameRef.Get(Target, "m_categoryDropDown");
			string now = ListValue(list);
			menu.Add(new KeyValuePair<string, Action>("Category, now " + now, () => Choose("Category", () => ListChoices(list))));
			if (published)
			{
				Add("Change who can see it", "TabVisibility");
				Add("Take it off the Steam Workshop", "TabUnpublish");
			}
		}
		else
		{
			Add("Load it", "OnLoadScenarioClicked");
		}
		Add("Delete the file", "TabDelete");
		Choose(name, menu, echo: false);
	}

	protected override void GoBack()
	{
		GameRef.Call(Target, "CloseOverlay");
	}
}
