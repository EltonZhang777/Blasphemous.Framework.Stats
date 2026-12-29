using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.PenitentReach;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.Tests
{
    internal static class PenitentReachTestHelpers
    {
        internal static PenitentData CreateData(float? criticalChance)
        {
            return new PenitentData
            {
                owned = new PenitentOwnedValues
                {
                    attributes = new PenitentOwnedAttributeValues { criticalChance = criticalChance },
                },
            };
        }

        internal static PenitentStatsPatch CreateOwnedPatch(string name, float? criticalChance)
        {
            return new PenitentStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [CreateData(criticalChance)],
            };
        }

        internal static PatchSession CreateSession(FakePenitentReachHost host)
        {
            return new PatchSession
            {
                ReachHost = host,
                IsGameSceneLoaded = () => false,
                ReportConflict = _ => { },
            };
        }

        internal static List<PenitentReachDiagnostic> Diagnostics(PatchSession session)
        {
            return session.Reach.Diagnostics.ToList();
        }
    }
}
