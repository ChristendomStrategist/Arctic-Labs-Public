using System;
using System.Globalization;

namespace UnfairFlipsAccess;

internal static class Fmt
{
	public static string Money(long cents)
	{
		string text = "";
		if (cents < 0)
		{
			text = "minus ";
			cents = -cents;
		}
		long num = cents / 100;
		long num2 = cents % 100;
		string text2 = num.ToString("N0", CultureInfo.InvariantCulture);
		if (num == 0L && num2 == 0L)
		{
			return text + "nothing";
		}
		if (num == 0L)
		{
			return text + num2 + ((num2 == 1) ? " cent" : " cents");
		}
		if (num2 == 0L)
		{
			return text + text2 + ((num == 1) ? " dollar" : " dollars");
		}
		return text + text2 + ((num == 1) ? " dollar " : " dollars ") + num2 + ((num2 == 1) ? " cent" : " cents");
	}

	public static string Percent(float unit)
	{
		float num = unit * 100f;
		if (num < 0f)
		{
			num = 0f;
		}
		if (num > 100f)
		{
			num = 100f;
		}
		string text = num.ToString("0.0", CultureInfo.InvariantCulture);
		if (text.EndsWith(".0", StringComparison.Ordinal))
		{
			text = text.Substring(0, text.Length - 2);
		}
		return text + " percent";
	}

	public static string Multiplier(float m)
	{
		return m.ToString("0.##", CultureInfo.InvariantCulture) + " times";
	}

	public static string Plural(int n, string one, string many)
	{
		return n + " " + ((n == 1) ? one : many);
	}
}
