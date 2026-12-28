using System;
using System.Collections.Generic;

namespace PlagueIncAccess.Plugin;

public static class CountryContinentMap
{
	public static readonly string[] ContinentOrder = new string[13]
	{
		"North America", "Caribbean", "South America", "Europe", "Africa", "Middle East", "Central Asia", "South Asia", "East Asia", "Southeast Asia",
		"Oceania", "Polar", "Other"
	};

	private static readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		{ "USA", "North America" },
		{ "United States of America", "North America" },
		{ "Canada", "North America" },
		{ "Mexico", "North America" },
		{ "Greenland", "North America" },
		{ "Central America", "North America" },
		{ "Caribbean", "Caribbean" },
		{ "Cuba", "Caribbean" },
		{ "Brazil", "South America" },
		{ "Argentina", "South America" },
		{ "Colombia", "South America" },
		{ "Peru", "South America" },
		{ "Bolivia", "South America" },
		{ "Venezuela", "South America" },
		{ "Paraguay", "South America" },
		{ "Chile", "South America" },
		{ "Ecuador", "South America" },
		{ "Guyana", "South America" },
		{ "United Kingdom", "Europe" },
		{ "UK", "Europe" },
		{ "Great Britain", "Europe" },
		{ "Ireland", "Europe" },
		{ "France", "Europe" },
		{ "Spain", "Europe" },
		{ "Portugal", "Europe" },
		{ "Germany", "Europe" },
		{ "Italy", "Europe" },
		{ "Norway", "Europe" },
		{ "Sweden", "Europe" },
		{ "Finland", "Europe" },
		{ "Iceland", "Europe" },
		{ "Poland", "Europe" },
		{ "Russia", "Europe" },
		{ "Belarus", "Europe" },
		{ "Ukraine", "Europe" },
		{ "Czech Republic", "Europe" },
		{ "Czechia", "Europe" },
		{ "Slovakia", "Europe" },
		{ "Hungary", "Europe" },
		{ "Romania", "Europe" },
		{ "Bulgaria", "Europe" },
		{ "Greece", "Europe" },
		{ "Albania", "Europe" },
		{ "Serbia", "Europe" },
		{ "Bosnia", "Europe" },
		{ "Croatia", "Europe" },
		{ "Slovenia", "Europe" },
		{ "Montenegro", "Europe" },
		{ "North Macedonia", "Europe" },
		{ "Macedonia", "Europe" },
		{ "Belgium", "Europe" },
		{ "Netherlands", "Europe" },
		{ "Luxembourg", "Europe" },
		{ "Switzerland", "Europe" },
		{ "Austria", "Europe" },
		{ "Denmark", "Europe" },
		{ "Eastern Europe", "Europe" },
		{ "Western Europe", "Europe" },
		{ "Southern Europe", "Europe" },
		{ "Baltic States", "Europe" },
		{ "Egypt", "Africa" },
		{ "Libya", "Africa" },
		{ "Morocco", "Africa" },
		{ "Algeria", "Africa" },
		{ "Tunisia", "Africa" },
		{ "Sudan", "Africa" },
		{ "South Sudan", "Africa" },
		{ "Ethiopia", "Africa" },
		{ "Somalia", "Africa" },
		{ "Kenya", "Africa" },
		{ "Uganda", "Africa" },
		{ "Tanzania", "Africa" },
		{ "Rwanda", "Africa" },
		{ "Burundi", "Africa" },
		{ "South Africa", "Africa" },
		{ "Madagascar", "Africa" },
		{ "Nigeria", "Africa" },
		{ "Niger", "Africa" },
		{ "Mali", "Africa" },
		{ "Mauritania", "Africa" },
		{ "Chad", "Africa" },
		{ "DR Congo", "Africa" },
		{ "Congo", "Africa" },
		{ "Democratic Republic of the Congo", "Africa" },
		{ "Angola", "Africa" },
		{ "Mozambique", "Africa" },
		{ "Zimbabwe", "Africa" },
		{ "Zambia", "Africa" },
		{ "Botswana", "Africa" },
		{ "Namibia", "Africa" },
		{ "Cameroon", "Africa" },
		{ "Senegal", "Africa" },
		{ "Ghana", "Africa" },
		{ "Ivory Coast", "Africa" },
		{ "West Africa", "Africa" },
		{ "Central Africa", "Africa" },
		{ "East Africa", "Africa" },
		{ "Southern Africa", "Africa" },
		{ "Northern Africa", "Africa" },
		{ "Saudi Arabia", "Middle East" },
		{ "Iran", "Middle East" },
		{ "Iraq", "Middle East" },
		{ "Yemen", "Middle East" },
		{ "Turkey", "Middle East" },
		{ "Israel", "Middle East" },
		{ "Syria", "Middle East" },
		{ "Jordan", "Middle East" },
		{ "United Arab Emirates", "Middle East" },
		{ "UAE", "Middle East" },
		{ "Oman", "Middle East" },
		{ "Lebanon", "Middle East" },
		{ "Kuwait", "Middle East" },
		{ "Qatar", "Middle East" },
		{ "Kazakhstan", "Central Asia" },
		{ "Uzbekistan", "Central Asia" },
		{ "Turkmenistan", "Central Asia" },
		{ "Tajikistan", "Central Asia" },
		{ "Kyrgyzstan", "Central Asia" },
		{ "Mongolia", "Central Asia" },
		{ "Afghanistan", "Central Asia" },
		{ "India", "South Asia" },
		{ "Pakistan", "South Asia" },
		{ "Bangladesh", "South Asia" },
		{ "Sri Lanka", "South Asia" },
		{ "Nepal", "South Asia" },
		{ "Bhutan", "South Asia" },
		{ "Maldives", "South Asia" },
		{ "China", "East Asia" },
		{ "Japan", "East Asia" },
		{ "South Korea", "East Asia" },
		{ "North Korea", "East Asia" },
		{ "Taiwan", "East Asia" },
		{ "Vietnam", "Southeast Asia" },
		{ "Thailand", "Southeast Asia" },
		{ "Myanmar", "Southeast Asia" },
		{ "Burma", "Southeast Asia" },
		{ "Laos", "Southeast Asia" },
		{ "Cambodia", "Southeast Asia" },
		{ "Philippines", "Southeast Asia" },
		{ "Indonesia", "Southeast Asia" },
		{ "Malaysia", "Southeast Asia" },
		{ "Brunei", "Southeast Asia" },
		{ "Singapore", "Southeast Asia" },
		{ "Timor-Leste", "Southeast Asia" },
		{ "Australia", "Oceania" },
		{ "New Zealand", "Oceania" },
		{ "Papua New Guinea", "Oceania" },
		{ "Pacific Islands", "Oceania" },
		{ "Fiji", "Oceania" },
		{ "Balkan States", "Europe" },
		{ "Central Europe", "Europe" },
		{ "C. America", "North America" },
		{ "Central Asia", "Central Asia" },
		{ "Korea", "East Asia" },
		{ "Middle East", "Middle East" },
		{ "New Guinea", "Oceania" },
		{ "S. E Asia", "Southeast Asia" },
		{ "South East Asia", "Southeast Asia" },
		{ "South-East Asia", "Southeast Asia" },
		{ "Antarctica", "Polar" },
		{ "Arctic", "Polar" }
	};

	public static string ContinentOf(string countryName)
	{
		if (string.IsNullOrEmpty(countryName))
		{
			return "Other";
		}
		if (!_map.TryGetValue(countryName.Trim(), out var value))
		{
			return "Other";
		}
		return value;
	}

	public static int ContinentRank(string continent)
	{
		for (int i = 0; i < ContinentOrder.Length; i++)
		{
			if (string.Equals(ContinentOrder[i], continent, StringComparison.Ordinal))
			{
				return i;
			}
		}
		return ContinentOrder.Length;
	}
}
