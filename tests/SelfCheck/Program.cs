using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Offline, sub-second math &amp; balance verification runner for Mission Controller 3.
    /// Runs without KSP or UnityEngine dependencies; exits 0 on pass, 1 on any failure.
    /// </summary>
    internal static class Program
    {
        private static int Main()
        {
            var sw = Stopwatch.StartNew();
            var failures = new List<string>();
            int passed = 0;

            void Run(string name, Action test)
            {
                try
                {
                    test();
                    passed++;
                    Console.WriteLine("  [PASS] " + name);
                }
                catch (Exception ex)
                {
                    failures.Add(name + ": " + ex.Message);
                    Console.WriteLine("  [FAIL] " + name + " -> " + ex.Message);
                }
            }

            Console.WriteLine("=== MC3 Offline SelfCheck ===");
            ConstellationMathTests.Register(Run);
            StageRecoveryMathTests.Register(Run);
            AgencyBiddingTests.Register(Run);
            ScanZoneMathTests.Register(Run);
            TechTreeFallbackTests.Register(Run);
            CrewTransferSaveLoadTests.Register(Run);
            StockAlarmTitleTests.Register(Run);
            ResourceApiTests.Register(Run);
            LedgerAndRecoveryApiTests.Register(Run);
            UiStressTests.Register(Run);
            StationExpansionTests.Register(Run);

            sw.Stop();
            Console.WriteLine();
            Console.WriteLine($"Completed {passed + failures.Count} checks in {sw.ElapsedMilliseconds} ms ({passed} passed, {failures.Count} failed).");

            return failures.Count == 0 ? 0 : 1;
        }

        internal static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        internal static void AssertNear(double actual, double expected, double tol, string label)
        {
            if (double.IsNaN(actual) || double.IsInfinity(actual) || Math.Abs(actual - expected) > tol)
                throw new Exception($"{label}: expected {expected:F4} +/- {tol:F4}, got {actual:F4}");
        }
    }
}
