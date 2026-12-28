namespace PlagueIncAccess.Plugin.Binders;

public interface IOverlayBinder : IScreenBinder
{
	bool BindsAsOverlay { get; }
}
