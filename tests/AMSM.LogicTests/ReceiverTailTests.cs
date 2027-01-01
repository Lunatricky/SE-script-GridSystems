using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class ReceiverTailTests
        {
            [Fact]
            public void Older_REG_tail_is_accepted_and_missing_fields_keep_defaults()
            {
                ProgramFixture fx = Ready();
                string full = fx.Program.EncodeReg(
                    1, 222, 333, 444, 4, 81, 72, 63, "MinerA",
                    5.5, 6.5, 0, 7.5, 8.5, 111, 1,
                    9.5, 10.5, 11.5, 12.5, 13.5, 14.5, 15.5, 16.5);
                string[] cut = Cut(full.Split('|'), 10);
                // AMSM Features/DockBeacon.cs line 69: REG min 10.
                Assert.Equal(10, cut.Length);
                fx.UnicastQueue.Enqueue(new MyIGCMessage(Join(cut), "AMS_V1", 222));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Single(fx.Registry.Workers);
                WorkerEntry w = fx.Registry.Workers[0];
                Assert.Equal(222, w.WorkerPbId);
                Assert.Equal(333, w.WorkerGridId);
                Assert.Equal(4, w.StateCode);
                Assert.Equal(81, w.BattPct);
                Assert.Equal(72, w.H2Pct);
                Assert.Equal(63, w.DrillPct);
                Assert.Equal("MinerA", w.Name);
                Assert.Equal(0.0, w.SpacingX);
                Assert.Equal(0.0, w.SpacingY);
                Assert.True(w.HexHead);
                Assert.Equal(25.0, w.HoverClearance);
                Assert.Equal(0.0, w.ReportedRadius);
                Assert.Equal(0.0, w.HullW);
                Assert.Equal(0.0, w.HullH);
                Assert.Equal(0.0, w.HullLeft);
                Assert.Equal(0.0, w.RowShiftX);
                Assert.Equal(0.0, w.ColShiftY);
                Assert.False(w.HasHead);
            }

            [Fact]
            public void Older_STAT_tail_is_accepted_and_missing_fields_keep_defaults()
            {
                ProgramFixture fx = Ready();
                string full = fx.Program.EncodeStat(
                    1, 333, 4, 2, 5, 11.5, 21, 31, 41,
                    new Vector3D(1.5, 2.5, 3.5), new Vector3D(4.5, 5.5, 6.5),
                    7.5, 1, 9, 111, 1, 1, 12.5);
                string[] cut = Cut(full.Split('|'), 10);
                // AMSM Features/DockBeacon.cs line 182: STAT min 10.
                Assert.Equal(10, cut.Length);
                fx.UnicastQueue.Enqueue(new MyIGCMessage(Join(cut), "AMS_V1", 222));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Single(fx.Registry.Workers);
                WorkerEntry w = fx.Registry.Workers[0];
                Assert.Equal(222, w.WorkerPbId);
                Assert.Equal(333, w.WorkerGridId);
                Assert.Equal(4, w.StateCode);
                Assert.Equal(2, w.RtbCode);
                Assert.Equal(5, w.ShaftIdx);
                Assert.Equal(11.5, w.DepthM);
                Assert.Equal(21, w.DrillPct);
                Assert.Equal(31, w.BattPct);
                Assert.Equal(41, w.H2Pct);
                Assert.False(w.HasTelemetry);
                Assert.Equal(0.0, w.Pos.X);
                Assert.Equal(0.0, w.MinerRadius);
                Assert.False(w.WantsDock);
                Assert.False(w.ShadowPhase);
                Assert.Equal(0.0, w.PlaneDepth);
            }

            static ProgramFixture Ready()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bcastListener = fx.Broadcast;
                return fx;
            }

            static string[] Cut(string[] p, int length)
            {
                string[] cut = new string[length];
                int i;
                for (i = 0; i < length; i++)
                    cut[i] = p[i];
                return cut;
            }

            static string Join(string[] p)
            {
                string text = p[0];
                int i;
                for (i = 1; i < p.Length; i++)
                    text = text + "|" + p[i];
                return text;
            }
        }
    }

    [InvariantCulture]
    public class ReceiverTailDiscoveryTests
    {
        readonly Program.ReceiverTailTests _inner = new Program.ReceiverTailTests();

        [Fact]
        public void Older_REG_tail_is_accepted_and_missing_fields_keep_defaults()
        {
            _inner.Older_REG_tail_is_accepted_and_missing_fields_keep_defaults();
        }

        [Fact]
        public void Older_STAT_tail_is_accepted_and_missing_fields_keep_defaults()
        {
            _inner.Older_STAT_tail_is_accepted_and_missing_fields_keep_defaults();
        }
    }
}
