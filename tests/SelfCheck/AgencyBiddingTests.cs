using System;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Simulates sponsor bid offers across Commercial, R&amp;D Science, Prestige, and Balanced
    /// agencies to confirm sane Funds/Science/Rep/Deadline scaling.
    /// </summary>
    internal static class AgencyBiddingTests
    {
        private enum AgencyStyle { Commercial, RnDScience, Prestige, Balanced }

        private struct BidOffer
        {
            public double Funds;
            public double Science;
            public double Rep;
            public double DeadlineDays;
        }

        private static BidOffer SimulateBid(AgencyStyle style, double baseFunds, double baseSci, double baseRep, double baseDays)
        {
            switch (style)
            {
                case AgencyStyle.Commercial:
                    return new BidOffer { Funds = baseFunds * 1.25, Science = baseSci * 0.70, Rep = baseRep * 0.90, DeadlineDays = baseDays * 0.85 };
                case AgencyStyle.RnDScience:
                    return new BidOffer { Funds = baseFunds * 0.85, Science = baseSci * 1.40, Rep = baseRep * 1.00, DeadlineDays = baseDays * 1.15 };
                case AgencyStyle.Prestige:
                    return new BidOffer { Funds = baseFunds * 0.95, Science = baseSci * 0.90, Rep = baseRep * 1.45, DeadlineDays = baseDays * 1.00 };
                default:
                    return new BidOffer { Funds = baseFunds, Science = baseSci, Rep = baseRep, DeadlineDays = baseDays };
            }
        }

        public static void Register(Action<string, Action> run)
        {
            run("AgencyBidding: Commercial/R&D/Prestige/Balanced scaling sanity", () =>
            {
                var comm = SimulateBid(AgencyStyle.Commercial, 50000, 10, 8, 30);
                var sci = SimulateBid(AgencyStyle.RnDScience, 50000, 10, 8, 30);
                var pres = SimulateBid(AgencyStyle.Prestige, 50000, 10, 8, 30);
                var bal = SimulateBid(AgencyStyle.Balanced, 50000, 10, 8, 30);

                Program.AssertTrue(comm.Funds > bal.Funds && comm.DeadlineDays < bal.DeadlineDays, "Commercial should pay more with tighter deadline");
                Program.AssertTrue(sci.Science > bal.Science && sci.Funds < bal.Funds, "R&D should favor Science");
                Program.AssertTrue(pres.Rep > bal.Rep, "Prestige should favor Reputation");

                foreach (var b in new[] { comm, sci, pres, bal })
                {
                    Program.AssertTrue(b.Funds > 0 && b.Science >= 0 && b.Rep >= 0 && b.DeadlineDays > 0, "Non-positive bid field");
                }
            });
        }
    }
}
