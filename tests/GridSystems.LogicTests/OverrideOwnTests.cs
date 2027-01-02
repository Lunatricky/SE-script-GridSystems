using System;
using System.IO;
using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class OverrideOwnTests
    {
        [Fact]
        public void Fresh_dock_clears_leftover_overrides()
        {
            AssertCleared(OverrideOwn.ClearOnFreshDock());
        }

        [Fact]
        public void Dock_while_active_clears_leftover_overrides()
        {
            AssertCleared(OverrideOwn.ClearOnDockWhileActive());
        }

        [Fact]
        public void Reload_into_request_clears_leftover_overrides()
        {
            Assert.Equal(OverrideOwn.StRequest, OverrideOwn.RestoreState(2));
            Assert.Equal(OverrideOwn.StRequest, OverrideOwn.RestoreState(3));
            Assert.Equal(OverrideOwn.StRequest, OverrideOwn.RestoreState(OverrideOwn.StFinal));
            Assert.Equal(OverrideOwn.StRequest, OverrideOwn.RestoreState(OverrideOwn.StRequest));
            Assert.Equal(OverrideOwn.StIdle, OverrideOwn.RestoreState(OverrideOwn.StLaunch));
            Assert.False(OverrideOwn.ClearOnReloadRequest(OverrideOwn.StIdle));
            AssertCleared(OverrideOwn.ClearOnReloadRequest(OverrideOwn.RestoreState(3)));
        }

        [Fact]
        public void Launch_start_clears_leftover_overrides()
        {
            AssertCleared(OverrideOwn.ClearOnLaunch());
        }

        [Fact]
        public void Hand_back_clears_leftover_overrides()
        {
            AssertCleared(OverrideOwn.ClearOnHandBack());
        }

        [Fact]
        public void Docked_completion_clears_leftover_overrides()
        {
            AssertCleared(OverrideOwn.ClearOnDocked());
        }

        [Fact]
        public void Combat_drone_clears_on_launched_and_dockfail()
        {
            Assert.True(ReturnClear.OnLaunched("launched"));
            Assert.True(ReturnClear.OnLaunched("launched 42"));
            Assert.False(ReturnClear.OnLaunched("dock"));
            Assert.True(ReturnClear.OnDockfail("dockfail"));
            Assert.False(ReturnClear.OnDockfail("launched"));
            AssertCleared(ReturnClear.OnLaunched("launched 7"));
            AssertCleared(ReturnClear.OnDockfail("dockfail"));
        }

        [Fact]
        public void Missing_connector_keeps_last_grid_id()
        {
            Assert.Equal(1001, OverrideOwn.ReportGrid(1001, 9, 0));
            Assert.Equal(1001, OverrideOwn.ReportGrid(0, 9, 1001));
            Assert.Equal(9, OverrideOwn.ReportGrid(0, 9, 0));
            Assert.Equal(0, DockRules.PickMerge(-1, 0));
        }

        [Fact]
        public void Clear_call_sites_stay_in_the_scripts()
        {
            string root = RepoRoot();
            string dockRun = File.ReadAllText(Path.Combine(root, "Dock Pilot", "UseCases", "DockRun.cs"));
            string state = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Domain", "State.cs"));
            string program = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Program.cs"));
            string flight = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Features", "Flight.cs"));
            string handoff = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Features", "Handoff.cs"));
            string approach = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Features", "Approach.cs"));
            string launch = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Features", "Launch.cs"));
            string comms = File.ReadAllText(Path.Combine(root, "Dock Pilot", "Features", "Comms.cs"));
            string drone = File.ReadAllText(Path.Combine(root, "Combat Drone", "Features", "DockHandoff.cs"));

            Assert.Contains("ClearOnDockWhileActive()) ClearConstructOverrides()", dockRun);
            Assert.Contains("ClearOnFreshDock()) ClearConstructOverrides()", dockRun);
            Assert.Contains("ClearOnReloadRequest(_st)", state);
            Assert.Contains("ClearOnReloadRequest(_st)) ClearConstructOverrides()", program);
            Assert.Contains("GetBlocksOfType(_blocks.Thrusters", flight);
            Assert.Contains("GetBlocksOfType(_blocks.Gyros", flight);
            Assert.Contains("ClearOnHandBack()) ClearConstructOverrides()", handoff);
            Assert.Contains("ClearOnDocked()) ClearConstructOverrides()", approach);
            Assert.Contains("ClearOnLaunch()) ClearConstructOverrides()", launch);
            Assert.Contains("OverrideOwn.ReportGrid", comms);
            Assert.Contains("ReturnClear.OnLaunched(a)) ClearAllOverrides()", drone);
            Assert.Contains("ReturnClear.OnDockfail(a)) ClearAllOverrides()", drone);
        }

        static void AssertCleared(bool clear)
        {
            var thrust = new float[] { 1f, 0.00001f, 0f };
            var gyro = new bool[] { true, false };
            Assert.True(clear);
            if (clear) OverrideOwn.Apply(thrust, gyro);
            Assert.Equal(0f, thrust[0]);
            Assert.Equal(0f, thrust[1]);
            Assert.Equal(0f, thrust[2]);
            Assert.False(gyro[0]);
            Assert.False(gyro[1]);
        }

        static string RepoRoot()
        {
            string csproj = GameFreeGuard.FindLogicTestsCsproj(AppDomain.CurrentDomain.BaseDirectory);
            Assert.False(string.IsNullOrEmpty(csproj), "GridSystems.LogicTests.csproj was not found");
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(csproj), "..", ".."));
        }
    }
}
