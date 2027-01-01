using GridSystems.LogicTests;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class MotherAlertLabelTests
        {
            [Fact]
            public void AlertLabel_covers_all_four_values_and_an_out_of_range_cast()
            {
                Assert.Equal("OK", MotherLabels.AlertLabel(MotherAlert.None));
                Assert.Equal("NO CAMERA", MotherLabels.AlertLabel(MotherAlert.NoCamera));
                Assert.Equal("NO CONTROLLER", MotherLabels.AlertLabel(MotherAlert.NoController));
                Assert.Equal("NO CONNECTOR", MotherLabels.AlertLabel(MotherAlert.NoConnector));
                Assert.Equal("OK", MotherLabels.AlertLabel((MotherAlert)99));
            }

            [Fact]
            public void AlertLabel_values_are_unique()
            {
                string[] labels = new string[]
                {
                    MotherLabels.AlertLabel(MotherAlert.None),
                    MotherLabels.AlertLabel(MotherAlert.NoCamera),
                    MotherLabels.AlertLabel(MotherAlert.NoController),
                    MotherLabels.AlertLabel(MotherAlert.NoConnector)
                };
                Assert.Equal(4, DistinctCount(labels));
            }

            static int DistinctCount(string[] labels)
            {
                int count = 0;
                int i;
                for (i = 0; i < labels.Length; i++)
                {
                    int j;
                    bool seen = false;
                    for (j = 0; j < i; j++)
                    {
                        if (labels[j] == labels[i]) seen = true;
                    }
                    if (!seen) count++;
                }
                return count;
            }
        }
    }
}

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class MotherAlertLabelDiscoveryTests
    {
        readonly IngameScript.Program.MotherAlertLabelTests _inner = new IngameScript.Program.MotherAlertLabelTests();

        [Fact]
        public void AlertLabel_covers_all_four_values_and_an_out_of_range_cast()
        {
            _inner.AlertLabel_covers_all_four_values_and_an_out_of_range_cast();
        }

        [Fact]
        public void AlertLabel_values_are_unique()
        {
            _inner.AlertLabel_values_are_unique();
        }
    }
}
