namespace PlagueIncAccess.Windowless;

public sealed class AchievementId
{
	public readonly object Value;

	public readonly int Ordinal;

	public readonly string EnumName;

	internal AchievementId(object value, int ordinal, string enumName)
	{
		Value = value;
		Ordinal = ordinal;
		EnumName = enumName;
	}
}
