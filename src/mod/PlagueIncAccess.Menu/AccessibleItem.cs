using System;
using System.Text;

namespace PlagueIncAccess.Menu;

public class AccessibleItem
{
	public string Label { get; set; }

	public string Value { get; set; }

	public Func<string> ValueProvider { get; set; }

	public ItemRole Role { get; set; }

	public bool IsDisabled { get; set; }

	public bool IsSelected { get; set; }

	public Func<bool> IsSelectedProvider { get; set; }

	public bool CurrentSelected
	{
		get
		{
			if (IsSelectedProvider != null)
			{
				try
				{
					return IsSelectedProvider();
				}
				catch
				{
					return IsSelected;
				}
			}
			return IsSelected;
		}
	}

	public string Description { get; set; }

	public Func<string> DescriptionProvider { get; set; }

	public string CurrentDescription
	{
		get
		{
			if (DescriptionProvider != null)
			{
				try
				{
					return DescriptionProvider() ?? string.Empty;
				}
				catch
				{
					return Description ?? string.Empty;
				}
			}
			return Description;
		}
	}

	public string Group { get; set; }

	public string TypeAheadText { get; set; }

	public virtual char TypeAheadChar
	{
		get
		{
			string text = (string.IsNullOrEmpty(TypeAheadText) ? Label : TypeAheadText);
			if (string.IsNullOrEmpty(text))
			{
				return '\0';
			}
			return char.ToLowerInvariant(text[0]);
		}
	}

	public Action OnActivate { get; set; }

	public Action OnLeft { get; set; }

	public Action OnRight { get; set; }

	public Action OnFocus { get; set; }

	public string CurrentValue
	{
		get
		{
			if (ValueProvider == null)
			{
				return Value;
			}
			return SafeProvide();
		}
	}

	public AccessibleItem()
	{
	}

	public AccessibleItem(string label, ItemRole role = ItemRole.Button, Action onActivate = null)
	{
		Label = label;
		Role = role;
		OnActivate = onActivate;
	}

	public virtual string ToSpeech()
	{
		return ToSpeech(verbose: false);
	}

	public virtual string ToSpeech(bool verbose)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(Label ?? string.Empty);
		string value = ((ValueProvider != null) ? SafeProvide() : Value);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(", ");
			stringBuilder.Append(value);
		}
		if (verbose || RoleIsSpokenLean(Role))
		{
			stringBuilder.Append(", ");
			stringBuilder.Append(RoleWord(Role));
		}
		if (IsDisabled)
		{
			stringBuilder.Append(", disabled");
		}
		else if (CurrentSelected)
		{
			stringBuilder.Append(", selected");
		}
		return stringBuilder.ToString();
	}

	private static bool RoleIsSpokenLean(ItemRole r)
	{
		if ((uint)(r - 1) <= 1u || (uint)(r - 5) <= 1u)
		{
			return true;
		}
		return false;
	}

	private string SafeProvide()
	{
		try
		{
			return ValueProvider?.Invoke() ?? string.Empty;
		}
		catch
		{
			return string.Empty;
		}
	}

	public static string RoleWord(ItemRole r)
	{
		return r switch
		{
			ItemRole.Button => "button", 
			ItemRole.Toggle => "toggle", 
			ItemRole.Tab => "tab", 
			ItemRole.ListItem => "item", 
			ItemRole.GroupHeader => "group", 
			ItemRole.Slider => "slider", 
			ItemRole.TextInput => "edit", 
			ItemRole.StaticText => "text", 
			ItemRole.Link => "link", 
			_ => "item", 
		};
	}
}
