using System;
using System.Collections.Generic;

namespace PlagueIncAccess.Speech;

internal static class SpeechOptimizer
{
	internal sealed class SpokenRecord
	{
		public string Text;

		public DateTime At;
	}

	internal static string Optimize(string text, IList<SpokenRecord> recent)
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		if (recent != null && recent.Count > 0)
		{
			SpokenRecord spokenRecord = recent[recent.Count - 1];
			if (string.Equals(spokenRecord.Text, text, StringComparison.Ordinal) && (DateTime.UtcNow - spokenRecord.At).TotalSeconds < 4.0)
			{
				return null;
			}
		}
		if (recent != null && recent.Count > 0)
		{
			SpokenRecord spokenRecord2 = recent[recent.Count - 1];
			if (string.Equals(spokenRecord2.Text, text, StringComparison.Ordinal) && (DateTime.UtcNow - spokenRecord2.At).TotalSeconds < 15.0)
			{
				return "Again.";
			}
		}
		return text;
	}
}
