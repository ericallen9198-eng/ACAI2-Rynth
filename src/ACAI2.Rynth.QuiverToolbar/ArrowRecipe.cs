namespace ACAI2.Rynth.QuiverToolbar;

internal sealed record ArrowRecipe(string Heads, string Shafts, string Output, int Difficulty)
{
    // Wrapped bow recipes from RynthSuite's ACE-derived ammo table (MIT, tombohar).
    internal static readonly ArrowRecipe[] Wrapped =
    [
        new("Wrapped Bundle of Deadly Prismatic Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Prismatic Arrow", 400),
        new("Wrapped Bundle of Greater Prismatic Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Prismatic Arrow", 375),
        new("Wrapped Bundle of Greater Deadly Broad Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Broadhead Arrow", 325),
        new("Wrapped Bundle of Greater Deadly Armor Piercing Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Deadly Armor Piercing Arrow", 325),
        new("Wrapped Bundle of Greater Deadly Frog Crotch Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Deadly Frog Crotch Arrow", 325),
        new("Wrapped Bundle of Greater Deadly Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Arrow", 320),
        new("Wrapped Bundle of Greater Deadly Blunt Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Deadly Blunt Arrow", 320),
        new("Wrapped Bundle of Burning Sands Arrowheads", "Wrapped Bundle of Arrowshafts", "Burning Sands Arrow", 300),
        new("Wrapped Bundle of Gear Blade Slashing Arrowheads", "Wrapped Bundle of Arrowshafts", "Gear Blade Slashing Arrow", 300),
        new("Wrapped Bundle of Olthoi Acid Arrowheads", "Wrapped Bundle of Arrowshafts", "Olthoi Acid Arrow", 300),
        new("Wrapped Bundle of Raider Lightning Arrowheads", "Wrapped Bundle of Arrowshafts", "Raider Lightning Arrow", 300),
        new("Wrapped Bundle of Prismatic Arrowheads", "Wrapped Bundle of Arrowshafts", "Prismatic Arrow", 275),
        new("Wrapped Bundle of Deadly Acid Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Acid Arrow", 250),
        new("Wrapped Bundle of Deadly Fire Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Fire Arrow", 250),
        new("Wrapped Bundle of Deadly Frost Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Frost Arrow", 250),
        new("Wrapped Bundle of Deadly Lightning Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Lightning Arrow", 250),
        new("Wrapped Bundle of Greater Acid Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Acid Arrow", 230),
        new("Wrapped Bundle of Greater Fire Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Fire Arrow", 230),
        new("Wrapped Bundle of Greater Frost Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Frost Arrow", 230),
        new("Wrapped Bundle of Greater Lightning Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Lightning Arrow", 230),
        new("Wrapped Bundle of Deadly Armor Piercing Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Armor Piercing Arrow", 200),
        new("Wrapped Bundle of Deadly Barbed Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Barbed Arrow", 200),
        new("Wrapped Bundle of Deadly Frog Crotch Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Frog Crotch Arrow", 200),
        new("Wrapped Bundle of Greater Armor Piercing Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Armor Piercing Arrow", 190),
        new("Wrapped Bundle of Greater Barbed Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Barbed Arrow", 190),
        new("Wrapped Bundle of Greater Frog Crotch Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Frog Crotch Arrow", 190),
        new("Wrapped Bundle of Deadly Blunt Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Blunt Arrow", 180),
        new("Wrapped Bundle of Deadly Broad Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Broadhead Arrow", 180),
        new("Wrapped Bundle of Deadly Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Arrow", 175),
        new("Wrapped Bundle of Deadly Chorizite Arrowheads", "Wrapped Bundle of Arrowshafts", "Deadly Chorizite Arrow", 175),
        new("Wrapped Bundle of Greater Blunt Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Blunt Arrow", 170),
        new("Wrapped Bundle of Greater Broad Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Broadhead Arrow", 170),
        new("Wrapped Bundle of Chorizite Arrowheads", "Wrapped Bundle of Arrowshafts", "Chorizite Arrow", 150),
        new("Wrapped Bundle of Greater Arrowheads", "Wrapped Bundle of Arrowshafts", "Greater Arrow", 150),
        new("Wrapped Bundle of Acid Arrowheads", "Wrapped Bundle of Arrowshafts", "Acid Arrow", 90),
        new("Wrapped Bundle of Fire Arrowheads", "Wrapped Bundle of Arrowshafts", "Fire Arrow", 90),
        new("Wrapped Bundle of Frost Arrowheads", "Wrapped Bundle of Arrowshafts", "Frost Arrow", 90),
        new("Wrapped Bundle of Lightning Arrowheads", "Wrapped Bundle of Arrowshafts", "Lightning Arrow", 90),
        new("Wrapped Bundle of Armor Piercing Arrowheads", "Wrapped Bundle of Arrowshafts", "Armor Piercing Arrow", 50),
        new("Wrapped Bundle of Barbed Arrowheads", "Wrapped Bundle of Arrowshafts", "Barbed Arrow", 50),
        new("Wrapped Bundle of Frog Crotch Arrowheads", "Wrapped Bundle of Arrowshafts", "Frog Crotch Arrow", 50),
        new("Wrapped Bundle of Blunt Arrowheads", "Wrapped Bundle of Arrowshafts", "Blunt Arrow", 40),
        new("Wrapped Bundle of Broad Arrowheads", "Wrapped Bundle of Arrowshafts", "Broadhead Arrow", 40),
        new("Wrapped Bundle of Arrowheads", "Wrapped Bundle of Arrowshafts", "Arrow", 35),
    ];

    internal bool CanCraft(int fletching) => fletching >= Difficulty + 74;
}
