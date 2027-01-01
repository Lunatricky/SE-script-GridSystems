using NSubstitute;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class StuckAndJobTests
        {
            const string Rec = "Transit: Checking exit|None|16.8|16.8|3|3|rock|0.0|0.00";

            [Fact]
            public void RaiseStuckAlarm_writes_nine_fields_in_order()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                IMyShipController controller = Substitute.For<IMyShipController>();
                controller.Closed.Returns(false);
                MyShipVelocities velocities = new MyShipVelocities(new Vector3D(3, 4, 0), new Vector3D(0, 0, 0.5));
                controller.GetShipVelocities().Returns(velocities);
                fx.Blocks.Controller = controller;

                fx.Program.RaiseStuckAlarm(new Vector3D(1, 2, 3));

                string rec = fx.Program._stkRec;
                string[] fields = rec.Split('|');
                Assert.Equal(9, fields.Length);
                Assert.Equal("Idle: ", fields[0]);
                Assert.Equal("None", fields[1]);
                Assert.Equal("0.0", fields[2]);
                Assert.Equal("0.0", fields[3]);
                Assert.Equal("0", fields[4]);
                Assert.Equal("0", fields[5]);
                Assert.Equal("none", fields[6]);
                Assert.Equal("5.0", fields[7]);
                Assert.Equal("0.50", fields[8]);
                Assert.Equal("Idle: |None|0.0|0.0|0|0|none|5.0|0.50", rec);
                Assert.Contains("X|" + rec, fx.GridProgram.Storage);
            }

            [Fact]
            public void Reset_clears_stkRec_and_the_next_Save_has_no_X_line()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._stkRec = Rec;
                fx.Program.HandleCommand("reset");
                Assert.Equal("", fx.Program._stkRec);
                fx.Program.Save();
                Assert.DoesNotContain("X|", fx.GridProgram.Storage);
            }

            [Fact]
            public void BeginJob_on_a_new_target_clears_stkRec()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._stkRec = Rec;
                fx.Program.BeginJob(new Vector3D(10, 0, 0), new Vector3D(0, 0, 1), 16, 10, new Vector3D(0, 1, 0), false, 0, 0, 0, 3.2, 3.2, true, -9999, -9999, 16);
                Assert.Equal("", fx.Program._stkRec);
            }

            [Fact]
            public void BeginJob_on_the_saved_target_keeps_stkRec()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Vector3D hit = new Vector3D(10, 0, 0);
                Vector3D dir = new Vector3D(0, 0, 1);
                fx.Program.BeginJob(hit, dir, 16, 10, new Vector3D(0, 1, 0), false, 0, 0, 0, 3.2, 3.2, true, -9999, -9999, 16);
                fx.Program._stkRec = Rec;
                fx.Program.BeginJob(hit, dir, 16, 10, new Vector3D(0, 1, 0), false, 0, 0, 0, 3.2, 3.2, true, -9999, -9999, 16);
                Assert.Equal(Rec, fx.Program._stkRec);
            }

            [Fact]
            public void Fresh_fixture_Save_writes_F_0_0_2()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program.Save();
                Assert.Contains("F|0|0|2", fx.GridProgram.Storage);
            }
        }
    }

    [InvariantCulture]
    public class StuckAndJobDiscoveryTests
    {
        readonly Program.StuckAndJobTests _inner = new Program.StuckAndJobTests();

        [Fact]
        public void RaiseStuckAlarm_writes_nine_fields_in_order()
        {
            _inner.RaiseStuckAlarm_writes_nine_fields_in_order();
        }

        [Fact]
        public void Reset_clears_stkRec_and_the_next_Save_has_no_X_line()
        {
            _inner.Reset_clears_stkRec_and_the_next_Save_has_no_X_line();
        }

        [Fact]
        public void BeginJob_on_a_new_target_clears_stkRec()
        {
            _inner.BeginJob_on_a_new_target_clears_stkRec();
        }

        [Fact]
        public void BeginJob_on_the_saved_target_keeps_stkRec()
        {
            _inner.BeginJob_on_the_saved_target_keeps_stkRec();
        }

        [Fact]
        public void Fresh_fixture_Save_writes_F_0_0_2()
        {
            _inner.Fresh_fixture_Save_writes_F_0_0_2();
        }
    }
}
