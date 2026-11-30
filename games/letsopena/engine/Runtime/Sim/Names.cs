namespace Orion.LetsOpenA
{
    /// The everyday words every game in the series shares (series task E3): people's names for staff and
    /// reviewers, the days of the week and the seasons (a season is 28 days; day 0 is an autumn Monday).
    public static class Names
    {
        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static string Day(int day) => DayNames[((day % 7) + 7) % 7];
    }
}
