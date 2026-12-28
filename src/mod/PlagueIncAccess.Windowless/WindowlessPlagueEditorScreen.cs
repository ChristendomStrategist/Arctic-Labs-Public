using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessPlagueEditorScreen : WindowlessScreen
{
	private struct Gate
	{
		public bool Ok;

		public string Reason;

		public static Gate Yes()
		{
			Gate result = default(Gate);
			result.Ok = true;
			result.Reason = null;
			return result;
		}

		public static Gate No(string why)
		{
			Gate result = default(Gate);
			result.Ok = false;
			result.Reason = why;
			return result;
		}
	}

	private sealed class EditorAction
	{
		public Func<string> Label;

		public string What;

		public Func<Gate> Available;

		public Action Run;

		public string Group;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const int StNone = 0;

	private const int StDisease = 1;

	private const int StGene1 = 2;

	private const int StGene2 = 3;

	private const int StGene3 = 4;

	private const string EmptyIdFallback = "_empty";

	private const string IndevIdFallback = "_indev";

	private static readonly string TagSlotDisease = "plagueeditor.slot.disease";

	private static readonly string TagSlotGene1 = "plagueeditor.slot.gene1";

	private static readonly string TagSlotGene2 = "plagueeditor.slot.gene2";

	private static readonly string TagSlotGene3 = "plagueeditor.slot.gene3";

	private static readonly string TagProgress = "plagueeditor.progress";

	private static readonly string TagEmptyList = "plagueeditor.empty";

	private readonly Dictionary<string, string> _tags = new Dictionary<string, string>(StringComparer.Ordinal);

	private const string GFinish = "Finish";

	private const string GLoadout = "Your plague";

	private const string GChoices = "Choices";

	private const string GStatus = "Progress";

	private readonly List<EditorAction> _actions = new List<EditorAction>();

	private UnityEngine.Object _bound;

	private static string s_emptyId;

	private static string s_indevId;

	public override string Title => "Plague editor";

	private string TagFor(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return TagEmptyList;
		}
		if (_tags.TryGetValue(key, out var value))
		{
			return value;
		}
		_tags[key] = key;
		return key;
	}

	public WindowlessPlagueEditorScreen()
	{
		_actions.Add(new EditorAction
		{
			Group = "Finish",
			Label = () => "Finish and close the plague editor",
			What = "Saves your disease and genes, closes the editor and returns you to the lobby. You cannot ready up until the editor is closed, so this is how you get back to the match. Backspace does the same thing.",
			Available = FinishGate,
			Run = CommitFinish
		});
	}

	public void SetEditor(UnityEngine.Object editor)
	{
		_bound = editor;
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		object obj = Editor();
		foreach (EditorAction action in _actions)
		{
			EditorAction a = action;
			Gate gate = Evaluate(a);
			string text = SafeLabel(a);
			rows.Add(new ModelRow
			{
				Label = (gate.Ok ? text : (text + ", unavailable, " + (gate.Reason ?? "not available right now"))),
				Group = a.Group,
				Tag = a,
				Detail = () => Describe(a),
				Commit = delegate
				{
					Commit(a);
				}
			});
		}
		if (obj == null)
		{
			rows.Add(new ModelRow
			{
				Label = "The plague editor could not be read",
				Group = "Your plague",
				Tag = TagEmptyList,
				Detail = () => "Your disease and gene choices are not readable right now. Finish and close, above, still works, and so does Escape."
			});
		}
		else
		{
			BuildLoadoutRows(rows, obj);
			BuildChoiceRows(rows, obj);
			BuildProgressRow(rows, obj);
		}
	}

	private void BuildLoadoutRows(List<ModelRow> rows, object ed)
	{
		int state = State(ed);
		rows.Add(new ModelRow
		{
			Label = "Disease, " + (DiseaseName(InsertedDiseaseType(ed)) ?? "not chosen") + ((state == 1) ? ", open" : ""),
			Group = "Your plague",
			Tag = TagSlotDisease,
			Detail = () => "Your disease type is " + (DiseaseName(InsertedDiseaseType(ed)) ?? "not chosen") + ". " + ((state == 1) ? "The disease list is below." : "Press Enter to list the diseases you can choose."),
			Commit = delegate
			{
				CommitTab(1, "Diseases");
			}
		});
		for (int i = 0; i < 3; i++)
		{
			int s = i;
			int tabState = 2 + s;
			object gene = InsertedGene(ed, s);
			string text = (GeneIsEmpty(gene) ? "empty" : (GeneName(gene) ?? "chosen"));
			rows.Add(new ModelRow
			{
				Label = "Gene slot " + (s + 1) + ", " + text + ((state == tabState) ? ", open" : ""),
				Group = "Your plague",
				Tag = ((s == 0) ? TagSlotGene1 : ((s == 1) ? TagSlotGene2 : TagSlotGene3)),
				Detail = () => GeneSlotDetail(ed, s, tabState),
				Commit = delegate
				{
					CommitTab(tabState, "Gene slot " + (s + 1));
				}
			});
		}
	}

	private string GeneSlotDetail(object ed, int slot, int tabState)
	{
		StringBuilder stringBuilder = new StringBuilder(192);
		object gene = InsertedGene(ed, slot);
		if (GeneIsEmpty(gene))
		{
			stringBuilder.Append("Gene slot ").Append(slot + 1).Append(" is empty. Empty slots are allowed.");
		}
		else
		{
			stringBuilder.Append("Gene slot ").Append(slot + 1).Append(" holds ")
				.Append(GeneName(gene) ?? "a gene")
				.Append('.');
			string value = GeneDescription(gene);
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(' ');
				stringBuilder.Append(value);
			}
		}
		stringBuilder.Append((State(ed) == tabState) ? " The gene list for this slot is below." : " Press Enter to list the genes you can put here.");
		return stringBuilder.ToString();
	}

	private void BuildChoiceRows(List<ModelRow> rows, object ed)
	{
		int num = State(ed);
		switch (num)
		{
		case 1:
			BuildDiseaseChoices(rows, ed);
			return;
		case 2:
		case 3:
		case 4:
			BuildGeneChoices(rows, ed, num - 2);
			return;
		}
		rows.Add(new ModelRow
		{
			Label = "No slot is open yet",
			Group = "Choices",
			Tag = TagEmptyList,
			Detail = () => "Choose Disease or one of the gene slots above to see what you can pick."
		});
	}

	private void BuildDiseaseChoices(List<ModelRow> rows, object ed)
	{
		List<object> list = ListOf(Get(ed, "availableDiseaseTypes"));
		if (list == null || list.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No diseases are listed",
				Group = "Choices",
				Tag = TagEmptyList,
				Detail = () => "The editor has not been given a disease list yet."
			});
			return;
		}
		object objB = InsertedDiseaseType(ed);
		foreach (object item in list)
		{
			object type = item;
			if (type != null)
			{
				bool num = object.Equals(type, objB);
				bool? flag = DiseaseUnlocked(ed, type);
				string text = DiseaseName(type) ?? EnumName(type) ?? "Disease";
				string text2 = text;
				if (num)
				{
					text2 += ", your disease";
				}
				else if (flag.HasValue && !flag.Value)
				{
					text2 += ", locked";
				}
				rows.Add(new ModelRow
				{
					Label = text2,
					Group = "Choices",
					Tag = TagFor("disease." + (EnumName(type) ?? text)),
					Detail = () => DiseaseChoiceDetail(ed, type),
					Commit = delegate
					{
						CommitDisease(ed, type);
					}
				});
			}
		}
	}

	private string DiseaseChoiceDetail(object ed, object type)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		stringBuilder.Append(DiseaseName(type) ?? "Disease").Append(". ");
		if (object.Equals(type, InsertedDiseaseType(ed)))
		{
			stringBuilder.Append("This is already your disease. ");
		}
		else
		{
			bool? flag = DiseaseUnlocked(ed, type);
			if (flag.HasValue && !flag.Value)
			{
				stringBuilder.Append("Locked. You unlock multiplayer diseases by playing ").Append(ModeName(ed) ?? "multiplayer").Append(". ");
			}
			else
			{
				stringBuilder.Append("Press Enter to make this your disease. ");
			}
		}
		string text = InvokeStatic("CGameManager", "GetDiseaseDescriptionMPLoc", new object[1] { type }) as string;
		if (!string.IsNullOrEmpty(text))
		{
			stringBuilder.Append(Clean(text));
		}
		return stringBuilder.ToString();
	}

	private void BuildGeneChoices(List<ModelRow> rows, object ed, int slot)
	{
		List<object> list = ListOf(Get(ed, "availableGenes"));
		if (list == null || list.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No genes are listed",
				Group = "Choices",
				Tag = TagEmptyList,
				Detail = () => "The editor has not been given a gene list yet."
			});
			return;
		}
		object obj = InsertedGene(ed, slot);
		foreach (object item in list)
		{
			object gene = item;
			if (gene != null)
			{
				bool flag = GeneIsEmpty(gene);
				bool num = gene == obj;
				int num2 = GeneUsedInSlot(ed, gene);
				bool? flag2 = GeneUnlocked(ed, gene);
				string text = (flag ? "Leave this slot empty" : (GeneName(gene) ?? Str(gene, "id") ?? "Gene"));
				string text2 = text;
				if (num)
				{
					text2 += (flag ? ", already empty" : ", in this slot");
				}
				else if (num2 >= 0)
				{
					text2 = text2 + ", already in gene slot " + (num2 + 1);
				}
				else if (flag2.HasValue && !flag2.Value)
				{
					text2 += ", locked";
				}
				rows.Add(new ModelRow
				{
					Label = text2,
					Group = "Choices",
					Tag = TagFor("gene." + (Str(gene, "id") ?? text)),
					Detail = () => GeneChoiceDetail(ed, gene, slot),
					Commit = delegate
					{
						CommitGene(ed, gene, slot);
					}
				});
			}
		}
	}

	private string GeneChoiceDetail(object ed, object gene, int slot)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		bool flag = GeneIsEmpty(gene);
		stringBuilder.Append(flag ? "Leave this slot empty" : (GeneName(gene) ?? "Gene")).Append(". ");
		Gate gate = GeneGate(ed, gene, slot);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason).Append(". ");
		}
		else if (flag)
		{
			stringBuilder.Append("Press Enter to take the gene out of gene slot ").Append(slot + 1).Append(". ");
		}
		else
		{
			stringBuilder.Append("Press Enter to put this gene in gene slot ").Append(slot + 1).Append(". ");
		}
		string value = GeneCategory(gene);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append("Category ").Append(value).Append(". ");
		}
		string value2 = GeneDescription(gene);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(value2);
		}
		return stringBuilder.ToString();
	}

	private void BuildProgressRow(List<ModelRow> rows, object ed)
	{
		int num = State(ed);
		int have = 0;
		int total = 0;
		string what = "options";
		try
		{
			switch (num)
			{
			case 1:
			{
				what = "diseases";
				List<object> list2 = ListOf(Get(ed, "availableDiseaseTypes"));
				if (list2 == null)
				{
					break;
				}
				total = list2.Count;
				foreach (object item in list2)
				{
					bool? flag2 = DiseaseUnlocked(ed, item);
					if (!flag2.HasValue || flag2.Value)
					{
						have++;
					}
				}
				break;
			}
			case 2:
			case 3:
			case 4:
			{
				what = "genes";
				List<object> list = ListOf(Get(ed, "availableGenes"));
				if (list == null)
				{
					break;
				}
				total = list.Count - 1;
				foreach (object item2 in list)
				{
					if (item2 != null && !GeneIsEmpty(item2))
					{
						bool? flag = GeneUnlocked(ed, item2);
						if (!flag.HasValue || flag.Value)
						{
							have++;
						}
					}
				}
				break;
			}
			}
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessPlagueEditor progress", e);
		}
		if (total > 0)
		{
			int pct = (int)Math.Round((double)have * 100.0 / (double)total, MidpointRounding.AwayFromZero);
			rows.Add(new ModelRow
			{
				Label = "Unlocked, " + have + " of " + total + " " + what,
				Group = "Progress",
				Tag = TagProgress,
				Detail = () => "You have unlocked " + have + " of " + total + " " + what + " for " + (ModeName(ed) ?? "this mode") + ", " + pct.ToString(CultureInfo.InvariantCulture) + " percent. Locked entries are still listed so you know they exist."
			});
		}
	}

	public string Brief()
	{
		StringBuilder stringBuilder = new StringBuilder(288);
		try
		{
			stringBuilder.Append("Plague editor. Choose your disease and up to three genes. ");
			stringBuilder.Append("Finish and close, at the top of the list, saves and returns you to the lobby; you cannot ready up until you do. Backspace does the same. ");
			object obj = Editor();
			if (obj == null)
			{
				stringBuilder.Append("Your current choices could not be read.");
				return stringBuilder.ToString();
			}
			stringBuilder.Append(Loadout(obj));
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessPlagueEditor Brief", e);
			if (stringBuilder.Length == 0)
			{
				return "Plague editor. Use Finish and close, or Escape, to return to the lobby.";
			}
		}
		return stringBuilder.ToString();
	}

	private string Loadout(object ed)
	{
		StringBuilder stringBuilder = new StringBuilder(160);
		stringBuilder.Append(DiseaseName(InsertedDiseaseType(ed)) ?? "No disease chosen");
		List<string> list = new List<string>(3);
		int num = 0;
		for (int i = 0; i < 3; i++)
		{
			object obj = InsertedGene(ed, i);
			if (obj == null || GeneIsEmpty(obj))
			{
				num++;
			}
			else
			{
				list.Add(GeneName(obj) ?? "a gene");
			}
		}
		if (list.Count > 0)
		{
			stringBuilder.Append(", with ").Append(string.Join(", ", list.ToArray()));
		}
		switch (num)
		{
		case 3:
			stringBuilder.Append(", no genes chosen yet");
			break;
		case 1:
			stringBuilder.Append(", and one empty gene slot");
			break;
		case 2:
			stringBuilder.Append(", and two empty gene slots");
			break;
		}
		stringBuilder.Append('.');
		return stringBuilder.ToString();
	}

	private void Commit(EditorAction a)
	{
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			Say(SafeLabel(a) + " is unavailable. " + (gate.Reason ?? "It cannot be used right now") + ".", interrupt: true);
			return;
		}
		if (a.Run == null)
		{
			Say(SafeLabel(a) + " cannot be used from here.", interrupt: true);
			return;
		}
		try
		{
			a.Run();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(SafeLabel(a) + " failed.", interrupt: true);
		}
	}

	private void CommitFinish()
	{
		object obj = Lobby();
		object ed = Editor();
		if (obj == null)
		{
			Say("The lobby could not be reached, so the editor cannot be closed safely. Press Escape — the game closes the editor itself and re-enables ready up.", interrupt: true);
			return;
		}
		bool flag = EditorOpen(ed);
		bool flag2 = false;
		try
		{
			Invoke0(obj, "FinishEditPlague");
		}
		catch (Exception e)
		{
			flag2 = true;
			AccessibilityUtils.LogFatalError(e);
		}
		if (!EditorOpen(Editor()))
		{
			try
			{
				AccessibilityMgr.RunAfterDelay(0f, delegate
				{
					try
					{
						if (!AccessibilityMgr.HasHealthyActiveScreen())
						{
							AccessibilityMgr.ForceRebindActiveScreen();
						}
					}
					catch (Exception e2)
					{
						AccessibilityUtils.LogFatalError(e2);
					}
				});
			}
			catch (Exception e3)
			{
				AccessibilityUtils.LogFatalError(e3);
			}
			Say("Plague editor closed. " + Loadout(ed) + " You can ready up now.", interrupt: true);
		}
		else if (flag && flag2)
		{
			Say("The editor did not close. Press Escape to close it.", interrupt: true);
		}
		else
		{
			Say("The editor did not close. Press Escape to close it, then ready up.", interrupt: true);
		}
	}

	private void CommitTab(int wanted, string spokenName)
	{
		object obj = Editor();
		if (obj == null)
		{
			Say("The plague editor is not ready yet.", interrupt: true);
			return;
		}
		if (State(obj) == wanted)
		{
			Say(spokenName + " is already open.", interrupt: true);
			return;
		}
		object obj2 = TabToggle(obj, wanted);
		if (obj2 != null)
		{
			try
			{
				PropertyInfo property = obj2.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (property != null)
				{
					property.SetValue(obj2, true, null);
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		if (State(obj) != wanted && !InvokeUpdateState(obj, wanted))
		{
			Say(spokenName + " could not be opened.", interrupt: true);
		}
		else if (State(obj) != wanted)
		{
			Say(spokenName + " could not be opened.", interrupt: true);
		}
		else
		{
			Say(spokenName + " open.", interrupt: true);
		}
	}

	private void CommitDisease(object ed, object type)
	{
		ed = Editor() ?? ed;
		if (ed == null)
		{
			Say("The plague editor is not ready yet.", interrupt: true);
			return;
		}
		Gate gate = DiseaseGate(ed, type);
		if (!gate.Ok)
		{
			Say((DiseaseName(type) ?? "That disease") + " is unavailable. " + gate.Reason + ".", interrupt: true);
			return;
		}
		try
		{
			InvokeOn(ed, "OnDiseaseConfirmed", new object[1] { type });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("That disease could not be chosen.", interrupt: true);
			return;
		}
		if (object.Equals(InsertedDiseaseType(ed), type))
		{
			Say((DiseaseName(type) ?? "Disease") + " is now your disease.", interrupt: true);
		}
		else
		{
			Say("That disease did not take.", interrupt: true);
		}
	}

	private void CommitGene(object ed, object gene, int slot)
	{
		ed = Editor() ?? ed;
		if (ed == null)
		{
			Say("The plague editor is not ready yet.", interrupt: true);
			return;
		}
		Gate gate = GeneGate(ed, gene, slot);
		if (!gate.Ok)
		{
			Say((GeneName(gene) ?? "That gene") + " is unavailable. " + gate.Reason + ".", interrupt: true);
			return;
		}
		bool flag = GeneIsEmpty(gene);
		try
		{
			InvokeOn(ed, "OnGeneConfirmed", new object[2] { slot, gene });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("That gene could not be used.", interrupt: true);
			return;
		}
		bool flag2 = InsertedGene(ed, slot) == gene;
		if (flag2 && flag)
		{
			Say("Gene slot " + (slot + 1) + " is now empty.", interrupt: true);
		}
		else if (flag2)
		{
			Say((GeneName(gene) ?? "Gene") + " is now in gene slot " + (slot + 1) + ".", interrupt: true);
		}
		else
		{
			Say("That gene did not take.", interrupt: true);
		}
	}

	private Gate FinishGate()
	{
		object obj = Editor();
		if (obj == null)
		{
			return Gate.Yes();
		}
		if (!EditorOpen(obj))
		{
			return Gate.No("the editor is already closed");
		}
		if (Lobby() == null)
		{
			return Gate.No("the lobby cannot be reached; press Escape instead");
		}
		return Gate.Yes();
	}

	private Gate DiseaseGate(object ed, object type)
	{
		if (object.Equals(InsertedDiseaseType(ed), type))
		{
			return Gate.No("it is already your disease");
		}
		bool? flag = DiseaseUnlocked(ed, type);
		if (flag.HasValue && !flag.Value)
		{
			return Gate.No("it is locked; unlock it by playing " + (ModeName(ed) ?? "multiplayer"));
		}
		return Gate.Yes();
	}

	private Gate GeneGate(object ed, object gene, int slot)
	{
		if (gene == null)
		{
			return Gate.No("that gene could not be read");
		}
		bool flag = GeneIsEmpty(gene);
		if (InsertedGene(ed, slot) == gene)
		{
			if (!flag)
			{
				return Gate.No("it is already in this slot; choose Leave this slot empty to take it out");
			}
			return Gate.No("this slot is already empty");
		}
		if (!flag)
		{
			int num = GeneUsedInSlot(ed, gene);
			if (num >= 0)
			{
				return Gate.No("it is already in gene slot " + (num + 1) + "; a gene can only be used once");
			}
			bool? flag2 = GeneUnlocked(ed, gene);
			if (flag2.HasValue && !flag2.Value)
			{
				return Gate.No("it is locked; unlock it by playing " + (ModeName(ed) ?? "multiplayer"));
			}
		}
		return Gate.Yes();
	}

	private static Gate Evaluate(EditorAction a)
	{
		if (a.Available == null)
		{
			return Gate.Yes();
		}
		try
		{
			return a.Available();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessPlagueEditor gate", e);
			return Gate.Yes();
		}
	}

	private static string SafeLabel(EditorAction a)
	{
		try
		{
			return (a.Label != null) ? (a.Label() ?? "Action") : "Action";
		}
		catch
		{
			return "Action";
		}
	}

	private static string Describe(EditorAction a)
	{
		StringBuilder stringBuilder = new StringBuilder(224);
		stringBuilder.Append(SafeLabel(a)).Append(". ");
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not available right now").Append(". ");
		}
		if (!string.IsNullOrEmpty(a.What))
		{
			stringBuilder.Append(a.What);
		}
		return stringBuilder.ToString();
	}

	private static int State(object ed)
	{
		try
		{
			object obj = Get(ed, "state");
			if (obj == null)
			{
				return -1;
			}
			return Convert.ToInt32(obj, CultureInfo.InvariantCulture);
		}
		catch
		{
			return -1;
		}
	}

	private static bool EditorOpen(object ed)
	{
		return Flag(ed, "isActive");
	}

	private static object InsertedDiseaseType(object ed)
	{
		return Get(ed, "insertedDiseaseType");
	}

	private static object InsertedGene(object ed, int slot)
	{
		try
		{
			if (!(Get(ed, "insertedGenes") is Array array) || slot < 0 || slot >= array.Length)
			{
				return null;
			}
			return array.GetValue(slot);
		}
		catch
		{
			return null;
		}
	}

	private static int GeneUsedInSlot(object ed, object gene)
	{
		if (gene == null || GeneIsEmpty(gene))
		{
			return -1;
		}
		for (int i = 0; i < 3; i++)
		{
			if (InsertedGene(ed, i) == gene)
			{
				return i;
			}
		}
		return -1;
	}

	private static bool? DiseaseUnlocked(object ed, object type)
	{
		try
		{
			if (Flag(ed, "isCheatUnlockAll"))
			{
				return true;
			}
			object obj = LocalPlayerInfo();
			if (obj == null || type == null)
			{
				return null;
			}
			string method = (IsCoop(ed) ? "GetMP_Coop_DiseaseUnlocked" : "GetMP_VS_DiseaseUnlocked");
			object obj2 = InvokeOn1(obj, method, type);
			return (obj2 == null) ? ((bool?)null) : new bool?(Convert.ToBoolean(obj2));
		}
		catch
		{
			return null;
		}
	}

	private static bool? GeneUnlocked(object ed, object gene)
	{
		try
		{
			if (gene == null)
			{
				return null;
			}
			if (Flag(ed, "isCheatUnlockAll"))
			{
				return true;
			}
			string text = Str(gene, "id");
			if (text == EmptyId() || text == IndevId())
			{
				return true;
			}
			object obj = LocalPlayerInfo();
			if (obj == null)
			{
				return null;
			}
			string method = (IsCoop(ed) ? "GetMP_Coop_GeneUnlocked" : "GetGeneUnlocked");
			object obj2 = InvokeOn1(obj, method, gene);
			return (obj2 == null) ? ((bool?)null) : new bool?(Convert.ToBoolean(obj2));
		}
		catch
		{
			return null;
		}
	}

	private static object LocalPlayerInfo()
	{
		try
		{
			object obj = TypeOf("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (Alive(obj))
			{
				object obj2 = obj.GetType().GetProperty("LocalPlayerInfo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
				if (obj2 != null)
				{
					return obj2;
				}
			}
		}
		catch
		{
		}
		try
		{
			return TypeOf("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static string DiseaseName(object type)
	{
		if (type == null)
		{
			return null;
		}
		try
		{
			string text = InvokeStatic("CGameManager", "GetDiseaseNameLoc", new object[1] { type }) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return Clean(text);
			}
			return Prettify(EnumName(type));
		}
		catch
		{
			return Prettify(EnumName(type));
		}
	}

	private static string GeneName(object gene)
	{
		if (gene == null)
		{
			return null;
		}
		string text = Localise(Str(gene, "geneName"));
		if (!string.IsNullOrEmpty(text))
		{
			return Clean(text);
		}
		return Prettify(Str(gene, "id"));
	}

	private static string GeneDescription(object gene)
	{
		if (gene == null)
		{
			return null;
		}
		string text = Localise(Str(gene, "geneDescription"));
		if (!string.IsNullOrEmpty(text))
		{
			return Clean(text);
		}
		return null;
	}

	private static string GeneCategory(object gene)
	{
		string text = EnumName(Get(gene, "geneCategory"));
		if (string.IsNullOrEmpty(text) || text == "NONE")
		{
			return null;
		}
		return Prettify(text);
	}

	private static bool IsCoop(object ed)
	{
		try
		{
			object obj = Get(ed, "gameType");
			return obj != null && string.Equals(obj.ToString(), "CoopMP", StringComparison.Ordinal);
		}
		catch
		{
			return false;
		}
	}

	private static string ModeName(object ed)
	{
		try
		{
			object obj = Get(ed, "gameType");
			if (obj == null)
			{
				return null;
			}
			string text = InvokeStatic("CGameManager", "GetGameModeName", new object[1] { obj }) as string;
			if (string.IsNullOrEmpty(text))
			{
				return IsCoop(ed) ? "co-op" : "versus";
			}
			string text2 = Localise(text);
			return Clean(string.IsNullOrEmpty(text2) ? text : text2);
		}
		catch
		{
			return null;
		}
	}

	private static string EmptyId()
	{
		if (s_emptyId != null)
		{
			return s_emptyId;
		}
		try
		{
			s_emptyId = TypeOf("Gene")?.GetField("ID_EMPTY", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as string;
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(s_emptyId))
		{
			s_emptyId = "_empty";
		}
		return s_emptyId;
	}

	private static string IndevId()
	{
		if (s_indevId != null)
		{
			return s_indevId;
		}
		try
		{
			s_indevId = TypeOf("Gene")?.GetField("ID_INDEV", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as string;
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(s_indevId))
		{
			s_indevId = "_indev";
		}
		return s_indevId;
	}

	private static bool GeneIsEmpty(object gene)
	{
		if (gene == null)
		{
			return true;
		}
		return string.Equals(Str(gene, "id"), EmptyId(), StringComparison.Ordinal);
	}

	private object Editor()
	{
		try
		{
			if (Alive(_bound))
			{
				return _bound;
			}
			object obj = Get(Lobby(), "plagueEditorUI");
			if (Alive(obj))
			{
				return obj;
			}
			return FindInScene("LobbyPlagueEditorUI");
		}
		catch
		{
			return null;
		}
	}

	private static object Lobby()
	{
		try
		{
			Type type = TypeOf("MultiplayerLobbyScreen");
			if (type == null)
			{
				return null;
			}
			object obj = type.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (Alive(obj))
			{
				return obj;
			}
			return FindInScene("MultiplayerLobbyScreen");
		}
		catch
		{
			return null;
		}
	}

	private static object TabToggle(object ed, int state)
	{
		try
		{
			string member;
			switch (state)
			{
			case 1:
				member = "menuDiseaseItem";
				break;
			case 2:
				member = "menuGene1Item";
				break;
			case 3:
				member = "menuGene2Item";
				break;
			case 4:
				member = "menuGene3Item";
				break;
			default:
				return null;
			}
			object obj = Get(Get(ed, member), "mainTgl");
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool InvokeUpdateState(object ed, int state)
	{
		try
		{
			if (ed == null)
			{
				return false;
			}
			Type type = ed.GetType();
			Type nestedType = type.GetNestedType("EState", BindingFlags.Public | BindingFlags.NonPublic);
			if (nestedType == null || !nestedType.IsEnum)
			{
				return false;
			}
			MethodInfo method = type.GetMethod("UpdateState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { nestedType }, null);
			if (method == null)
			{
				return false;
			}
			method.Invoke(ed, new object[1] { Enum.ToObject(nestedType, state) });
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	private static Type TypeOf(string name)
	{
		try
		{
			return TypeCache.Resolve(name);
		}
		catch
		{
			return null;
		}
	}

	private static object FindInScene(string typeName)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
		}
	}

	private static object Get(object o, string member)
	{
		if (o == null)
		{
			return null;
		}
		try
		{
			Type type = o.GetType();
			PropertyInfo property = type.GetProperty(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanRead)
			{
				return property.GetValue(o, null);
			}
			return type.GetField(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
		}
		catch
		{
			return null;
		}
	}

	private static string Str(object o, string member)
	{
		try
		{
			return Get(o, member) as string;
		}
		catch
		{
			return null;
		}
	}

	private static bool Flag(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
			bool flag = false;
			int num;
			if (obj is bool)
			{
				flag = (bool)obj;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private static List<object> ListOf(object o)
	{
		try
		{
			if (!(o is IList list))
			{
				return null;
			}
			List<object> list2 = new List<object>(list.Count);
			for (int i = 0; i < list.Count; i++)
			{
				list2.Add(list[i]);
			}
			return list2;
		}
		catch
		{
			return null;
		}
	}

	private static void Invoke0(object target, string method)
	{
		if (target != null)
		{
			MethodInfo method2 = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method2 == null)
			{
				throw new MissingMethodException(target.GetType().Name + "." + method);
			}
			method2.Invoke(target, null);
		}
	}

	private static void InvokeOn(object target, string method, object[] args)
	{
		if (target == null)
		{
			throw new ArgumentNullException("target");
		}
		MethodInfo[] methods = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo methodInfo in methods)
		{
			if (methodInfo.Name != method)
			{
				continue;
			}
			ParameterInfo[] parameters = methodInfo.GetParameters();
			if (parameters.Length != args.Length)
			{
				continue;
			}
			object[] array = new object[args.Length];
			bool flag = true;
			for (int j = 0; j < parameters.Length && flag; j++)
			{
				Type parameterType = parameters[j].ParameterType;
				object obj = args[j];
				if (obj == null)
				{
					flag = !parameterType.IsValueType;
				}
				else if (parameterType.IsInstanceOfType(obj))
				{
					array[j] = obj;
				}
				else if (parameterType.IsPrimitive && obj is IConvertible)
				{
					try
					{
						array[j] = Convert.ChangeType(obj, parameterType, CultureInfo.InvariantCulture);
					}
					catch
					{
						flag = false;
					}
				}
				else
				{
					flag = false;
				}
			}
			if (flag)
			{
				methodInfo.Invoke(target, array);
				return;
			}
		}
		throw new MissingMethodException(target.GetType().Name + "." + method);
	}

	private static object InvokeOn1(object target, string method, object arg)
	{
		try
		{
			if (target == null || arg == null)
			{
				return null;
			}
			MethodInfo[] methods = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != method))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(arg))
					{
						return methodInfo.Invoke(target, new object[1] { arg });
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object InvokeStatic(string typeName, string method, object[] args)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != method)
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != args.Length)
				{
					continue;
				}
				object[] array = new object[args.Length];
				bool flag = true;
				for (int j = 0; j < parameters.Length && flag; j++)
				{
					Type parameterType = parameters[j].ParameterType;
					object obj = args[j];
					if (obj == null)
					{
						flag = !parameterType.IsValueType;
					}
					else if (parameterType.IsInstanceOfType(obj))
					{
						array[j] = obj;
					}
					else if (parameterType.IsPrimitive && obj is IConvertible)
					{
						try
						{
							array[j] = Convert.ChangeType(obj, parameterType, CultureInfo.InvariantCulture);
						}
						catch
						{
							flag = false;
						}
					}
					else
					{
						flag = false;
					}
				}
				if (flag)
				{
					return methodInfo.Invoke(null, array);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string EnumName(object boxedEnum)
	{
		try
		{
			if (boxedEnum == null)
			{
				return null;
			}
			if (!boxedEnum.GetType().IsEnum)
			{
				return null;
			}
			return boxedEnum.ToString();
		}
		catch
		{
			return null;
		}
	}

	private static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		try
		{
			string text = AccessibilityMgr.LocaliseGameKey(key);
			return string.IsNullOrEmpty(text) ? null : text;
		}
		catch
		{
			return null;
		}
	}

	private static string Clean(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		try
		{
			s = s.Replace("\\n", ". ").Replace("\r", " ").Replace("\n", ". ");
			s = s.Replace("[-]", "").Replace("[b]", "").Replace("[/b]", "");
			while (s.Contains("  "))
			{
				s = s.Replace("  ", " ");
			}
			return s.Trim();
		}
		catch
		{
			return s;
		}
	}

	private static string Prettify(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return raw;
		}
		string text = raw.Replace('_', ' ').Trim();
		if (text.Length == 0)
		{
			return raw;
		}
		string[] array = text.Split(' ');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Length != 0)
			{
				array[i] = char.ToUpperInvariant(array[i][0]) + array[i].Substring(1).ToLowerInvariant();
			}
		}
		return string.Join(" ", array);
	}

	private static bool Alive(object o)
	{
		if (o == null)
		{
			return false;
		}
		UnityEngine.Object @object = (UnityEngine.Object)((o is UnityEngine.Object) ? o : null);
		if (@object != null)
		{
			return @object != null;
		}
		return true;
	}
}
