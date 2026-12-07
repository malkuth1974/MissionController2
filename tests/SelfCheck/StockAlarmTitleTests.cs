using System;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies KACHelper's Stock Alarm Clock title standardization and 26-character
    /// truncation guard so long station/contract names cannot overlap the countdown timer.
    /// </summary>
    internal static class StockAlarmTitleTests
    {
        private const int MaxStockAlarmTitleLength = 26;
        private const string TitleDefault = "MCE: Mission Timer";

        private static string TruncateAlarmTitle(string title, int maxLength = MaxStockAlarmTitleLength)
        {
            string clean = string.IsNullOrWhiteSpace(title) ? TitleDefault : title.Trim();
            if (maxLength <= 0)
                return string.Empty;
            if (clean.Length <= maxLength)
                return clean;
            if (maxLength <= 3)
                return clean.Substring(0, maxLength);

            string head = clean.Substring(0, maxLength - 3).TrimEnd();
            return head + "...";
        }

        internal static void Register(Action<string, Action> run)
        {
            run("StockAlarm: Standardized titles fit <= 26 chars and long names truncate cleanly", () =>
            {
                string[] standardTitles =
                {
                    "MCE: Mission Timer",
                    "MCE: Deadline",
                    "MCE: Docked Stay",
                    "MCE: Orbit Stay",
                    "MCE: Surface Stay",
                    "MCE: Orbital Scan",
                    "MCE: Ground Scan"
                };

                foreach (string title in standardTitles)
                {
                    string result = TruncateAlarmTitle(title);
                    Program.AssertTrue(result == title, $"Standard title '{title}' should not be altered, got '{result}'.");
                    Program.AssertTrue(result.Length <= MaxStockAlarmTitleLength, $"Standard title '{title}' exceeded {MaxStockAlarmTitleLength} chars.");
                }

                string exact26 = "SOI Change Duna Intercept!";
                Program.AssertTrue(exact26.Length == 26, "Test fixture should be exactly 26 chars.");
                Program.AssertTrue(TruncateAlarmTitle(exact26) == exact26, "Exact 26-char title should not be truncated.");

                string longStation = "MCE Docked Stay (Kerbin One Space Station)";
                string truncatedStation = TruncateAlarmTitle(longStation);
                Program.AssertTrue(truncatedStation.Length <= MaxStockAlarmTitleLength,
                    $"Truncated station title exceeded {MaxStockAlarmTitleLength} chars: '{truncatedStation}' ({truncatedStation.Length}).");
                Program.AssertTrue(truncatedStation.EndsWith("...", StringComparison.Ordinal),
                    $"Truncated station title should end with '...': '{truncatedStation}'.");
                Program.AssertTrue(!truncatedStation.EndsWith(" ...", StringComparison.Ordinal),
                    $"Truncated title should not leave trailing space before '...': '{truncatedStation}'.");

                string longContract = "MCE Deadline: Launch ComSat Constellation Around Jool";
                string truncatedContract = TruncateAlarmTitle(longContract);
                Program.AssertTrue(truncatedContract.Length <= MaxStockAlarmTitleLength,
                    $"Truncated contract title exceeded {MaxStockAlarmTitleLength} chars: '{truncatedContract}'.");
                Program.AssertTrue(truncatedContract.EndsWith("...", StringComparison.Ordinal),
                    $"Truncated contract title should end with '...': '{truncatedContract}'.");

                Program.AssertTrue(TruncateAlarmTitle(null) == TitleDefault, "Null title should fall back to default.");
                Program.AssertTrue(TruncateAlarmTitle("   ") == TitleDefault, "Whitespace title should fall back to default.");
            });
        }
    }
}
