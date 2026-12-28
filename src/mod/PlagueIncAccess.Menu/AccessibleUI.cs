using PlagueIncAccess.Input;

namespace PlagueIncAccess.Menu;

public interface AccessibleUI
{
	bool HandleAccessibleInput(LogicalAction action);

	string GetAccessibleHelp();

	string GetFocusAnnouncement();

	void HandleAccessibleText(char ch);
}
