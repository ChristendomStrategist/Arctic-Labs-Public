namespace PlagueIncAccess.Plugin;

public static class GameConstants
{
	public static readonly string[] DiseaseTypes = new string[13]
	{
		"Bacteria", "Virus", "Fungus", "Parasite", "Prion", "Nano-Virus", "Bio-Weapon", "Neurax Worm", "Necroa Virus", "Simian Flu",
		"Shadow Plague", "Frozen Virus", "Xenolith"
	};

	public static readonly string[] DifficultyLevels = new string[4] { "Casual", "Normal", "Brutal", "Mega Brutal" };

	public static readonly string[] EvolutionTabs = new string[3] { "Transmissions", "Symptoms", "Abilities" };

	public static readonly string[] WorldMenuTabs = new string[3] { "World", "Cure", "Data" };
}
