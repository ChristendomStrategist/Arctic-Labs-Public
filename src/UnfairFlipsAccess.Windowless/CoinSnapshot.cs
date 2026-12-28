namespace UnfairFlipsAccess.Windowless;

internal sealed class CoinSnapshot
{
	public bool Valid;

	public long MoneyCents;

	public float HeadsChance;

	public int BaseWorthCents;

	public float ComboMult;

	public int Streak;

	public int NumFlips;

	public bool IsFlipping;

	public bool FlipBlocked;

	public bool FlippedThisSession;

	public bool PrevWasHeads;

	public long NextHeadsPayout;

	public int PanelArrangement;

	public bool AtEnding;

	public bool BigMoment;

	public bool HasLastResult
	{
		get
		{
			if (FlippedThisSession)
			{
				return !IsFlipping;
			}
			return false;
		}
	}
}
