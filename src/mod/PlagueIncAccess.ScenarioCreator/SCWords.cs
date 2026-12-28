using System.Collections;
using System.Collections.Generic;

namespace PlagueIncAccess.ScenarioCreator;

// Conditions and effects as sentences instead of formulas.
internal static class SCWords
{
	public static readonly string[] Comparators = new string[6] { "=", "≠", ">", "<", "≥", "≤" };

	public static readonly string[] Assignments = new string[5] { "=", "+=", "-=", "*=", "/=" };

	public static string Operator(string symbol)
	{
		return symbol switch
		{
			"=" => "is", 
			"≠" => "is not", 
			">" => "is more than", 
			"<" => "is less than", 
			"≥" => "is at least", 
			"≤" => "is at most", 
			"+" => "plus", 
			"-" => "minus", 
			"*" => "times", 
			"/" => "divided by", 
			"^" => "to the power of", 
			_ => symbol
		};
	}

	public static string Assignment(string symbol)
	{
		return symbol switch
		{
			"=" => "Set to", 
			"+=" => "Increase by", 
			"-=" => "Decrease by", 
			"*=" => "Multiply by", 
			"/=" => "Divide by", 
			_ => symbol
		};
	}

	public static bool IsNull(object node)
	{
		return node == null || (string)GameRef.Get(node, "Type") == "null";
	}

	private static List<object> Children(object node)
	{
		List<object> children = new List<object>();
		foreach (object child in (GameRef.Get(node, "Children") as IEnumerable) ?? new object[0])
		{
			children.Add(child);
		}
		return children;
	}

	public static string Describe(object node, bool effect = false, bool inner = false)
	{
		if (IsNull(node))
		{
			return inner ? "something" : (effect ? "nothing yet" : "not set");
		}
		string type = GameRef.Get(node, "Type") as string;
		string data = GameRef.Get(node, "Data") as string ?? "";
		List<object> children = Children(node);
		if (type == "operator" && children.Count == 2 && (data == "and" || data == "or") == false)
		{
			string left = Describe(children[0], inner: true);
			string right = Describe(children[1], inner: true);
			if (effect)
			{
				return data switch
				{
					"+=" => "increase " + left + " by " + right, 
					"-=" => "decrease " + left + " by " + right, 
					"*=" => "multiply " + left + " by " + right, 
					"/=" => "divide " + left + " by " + right, 
					_ => "set " + left + " to " + right
				};
			}
			string words = left + " " + Operator(data) + " " + right;
			return (inner && children.Exists(c => (string)GameRef.Get(c, "Type") == "operator")) ? "(" + words + ")" : words;
		}
		if (type == "operator" || type == "do")
		{
			List<string> parts = new List<string>();
			foreach (object child in children)
			{
				if (!IsNull(child))
				{
					string words = Describe(child, inner: true);
					if (words.Length > 0)
					{
						parts.Add(words);
					}
				}
			}
			return string.Join((data == "or") ? ", or " : ", and ", parts.ToArray());
		}
		if (type == "function" && data == "random")
		{
			return "a random number from " + Described(node, "minimum") + " to " + Described(node, "maximum");
		}
		if (type == "function" && data.StartsWith("triggers"))
		{
			return ((data == "triggers.tech") ? "traits: " : "events: ") + (GameRef.Clean(GameRef.TryCall(node, "Summary", true) as string) ?? "not set");
		}
		if (type == "function" && data == "news")
		{
			string title = Described(node, "popup.title");
			string news = Described(node, "news.message");
			return GameRef.Sentence(string.IsNullOrEmpty(title) ? null : "show the pop-up " + title, string.IsNullOrEmpty(news) ? null : "show the news " + news).TrimEnd('.');
		}
		if (type == "parameter.string")
		{
			return Described(node, "text");
		}
		return GameRef.Clean(GameRef.TryCall(node, "Summary", true) as string) ?? "";
	}

	private static string Described(object node, string label)
	{
		object found = GameRef.TryCall(node, "Find", label, false);
		return (found == null) ? "" : Describe(found, inner: true);
	}
}
