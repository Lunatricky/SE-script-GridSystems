using System.Collections.Generic;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class MinerLabelTests
        {
            [Fact]
            public void StateLabel_covers_every_MinerState_and_out_of_range()
            {
                Assert.Equal("Idle", MinerLabels.StateLabel(MinerState.Idle));
                Assert.Equal("Docked", MinerLabels.StateLabel(MinerState.Docked));
                Assert.Equal("Undocking", MinerLabels.StateLabel(MinerState.Undocking));
                Assert.Equal("Transit", MinerLabels.StateLabel(MinerState.TransitToStandoff));
                Assert.Equal("Digging", MinerLabels.StateLabel(MinerState.Digging));
                Assert.Equal("Ejecting", MinerLabels.StateLabel(MinerState.EjectingStone));
                Assert.Equal("BackingOut", MinerLabels.StateLabel(MinerState.BackingOut));
                Assert.Equal("Returning", MinerLabels.StateLabel(MinerState.Returning));
                Assert.Equal("DockApproach", MinerLabels.StateLabel(MinerState.DockApproach));
                Assert.Equal("FinalDock", MinerLabels.StateLabel(MinerState.FinalDocking));
                Assert.Equal("Stopped", MinerLabels.StateLabel(MinerState.Stopped));
                Assert.Equal("Unknown", MinerLabels.StateLabel((MinerState)99));
            }

            [Fact]
            public void RtbLabel_covers_every_RtbReason_and_out_of_range()
            {
                Assert.Equal("None", MinerLabels.RtbLabel(RtbReason.None));
                Assert.Equal("Cargo Full", MinerLabels.RtbLabel(RtbReason.CargoFull));
                Assert.Equal("No Ore", MinerLabels.RtbLabel(RtbReason.NoOre));
                Assert.Equal("Low Fuel", MinerLabels.RtbLabel(RtbReason.LowFuel));
                Assert.Equal("Block Damaged", MinerLabels.RtbLabel(RtbReason.Damaged));
                Assert.Equal("Recalled", MinerLabels.RtbLabel(RtbReason.Recalled));
                Assert.Equal("Stuck", MinerLabels.RtbLabel(RtbReason.Stuck));
                Assert.Equal("HELP Stuck", MinerLabels.RtbLabel(RtbReason.Help));
                Assert.Equal("RTB", MinerLabels.RtbLabel((RtbReason)99));
            }

            [Fact]
            public void State_and_Rtb_labels_are_unique()
            {
                List<string> states = new List<string>();
                int i;
                for (i = 0; i <= 10; i++)
                {
                    string label = MinerLabels.StateLabel((MinerState)i);
                    Assert.DoesNotContain(label, states);
                    states.Add(label);
                }

                List<string> rtbs = new List<string>();
                for (i = 0; i <= 7; i++)
                {
                    string label = MinerLabels.RtbLabel((RtbReason)i);
                    Assert.DoesNotContain(label, rtbs);
                    rtbs.Add(label);
                }
            }
        }
    }

    [InvariantCulture]
    public class MinerLabelDiscoveryTests
    {
        readonly Program.MinerLabelTests _inner = new Program.MinerLabelTests();

        [Fact]
        public void StateLabel_covers_every_MinerState_and_out_of_range()
        {
            _inner.StateLabel_covers_every_MinerState_and_out_of_range();
        }

        [Fact]
        public void RtbLabel_covers_every_RtbReason_and_out_of_range()
        {
            _inner.RtbLabel_covers_every_RtbReason_and_out_of_range();
        }

        [Fact]
        public void State_and_Rtb_labels_are_unique()
        {
            _inner.State_and_Rtb_labels_are_unique();
        }
    }
}
