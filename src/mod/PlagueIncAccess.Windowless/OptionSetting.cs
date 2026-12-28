using System;

namespace PlagueIncAccess.Windowless;

public sealed class OptionSetting
{
	public readonly string Key;

	public readonly string Group;

	public readonly string Name;

	public readonly string What;

	public readonly SettingKind Kind;

	internal readonly Func<string> Read;

	internal readonly Func<int, bool> Write;

	internal readonly Func<string> ExtraDetail;

	internal OptionSetting(string key, string group, string name, string what, SettingKind kind, Func<string> read, Func<int, bool> write, Func<string> extraDetail = null)
	{
		Key = key;
		Group = group;
		Name = name;
		What = what;
		Kind = kind;
		Read = read;
		Write = write;
		ExtraDetail = extraDetail;
	}
}
