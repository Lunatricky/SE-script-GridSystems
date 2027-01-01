using System;
using VRageMath;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class ResumeTests
        {
            [Fact]
            public void NearTarget_dot_just_above_0_99_is_accepted()
            {
                ShaftPlan plan = Frame();
                Assert.True(plan.NearTarget(plan.Origin, Dir(0.9900001)));
            }

            [Fact]
            public void NearTarget_dot_just_below_0_99_is_rejected()
            {
                ShaftPlan plan = Frame();
                Assert.False(plan.NearTarget(plan.Origin, Dir(0.9899999)));
            }

            [Fact]
            public void NearTarget_sideways_exactly_at_limit_is_accepted()
            {
                ShaftPlan plan = Frame();
                double m = 3.0 * Math.Max(plan.SpacingX, plan.SpacingY);
                Assert.True(plan.NearTarget(new Vector3D(m, 0, 0), plan.DigDir));
            }

            [Fact]
            public void NearTarget_sideways_just_over_limit_is_rejected()
            {
                ShaftPlan plan = Frame();
                double m = 3.0 * Math.Max(plan.SpacingX, plan.SpacingY);
                Assert.False(plan.NearTarget(new Vector3D(m + 0.001, 0, 0), plan.DigDir));
            }

            [Fact]
            public void NearTarget_along_axis_at_limit_is_accepted()
            {
                ShaftPlan plan = Frame();
                double limit = plan.MaxDepth + 10.0;
                Assert.True(plan.NearTarget(new Vector3D(0, 0, limit), plan.DigDir));
                Assert.True(plan.NearTarget(new Vector3D(0, 0, -limit), plan.DigDir));
            }

            [Fact]
            public void NearTarget_along_axis_just_over_limit_is_rejected()
            {
                ShaftPlan plan = Frame();
                double over = plan.MaxDepth + 10.0 + 0.001;
                Assert.False(plan.NearTarget(new Vector3D(0, 0, over), plan.DigDir));
                Assert.False(plan.NearTarget(new Vector3D(0, 0, -over), plan.DigDir));
            }

            [Fact]
            public void NearTarget_no_frame_is_rejected()
            {
                ShaftPlan plan = Frame();
                plan.DigDir = Vector3D.Zero;
                Assert.False(plan.NearTarget(plan.Origin, new Vector3D(0, 0, 1)));
            }

            [Fact]
            public void NearTarget_short_dig_direction_is_rejected()
            {
                ShaftPlan plan = Frame();
                Assert.False(plan.NearTarget(plan.Origin, new Vector3D(0, 0, 0.05)));
            }

            [Fact]
            public void TryMine_job_closing_refuses()
            {
                ProgramFixture fx = ReadyResume();
                ProgramFixture.Set(fx.Program, "_jobClosing", true);
                fx.Program.TryMine(false, 0);
                Assert.Equal("Job finishing. dock or stop first.", fx.Program._lastAction);
                Assert.True(fx.Plan.Paused);
                Assert.False(fx.Plan.Active);
            }

            [Fact]
            public void TryMine_resumes_when_mother_within_5000m()
            {
                ProgramFixture fx = ReadyResume();
                fx.SetMePosition(5000, 0, 0);
                fx.Program.TryMine(false, 0);
                Assert.True(fx.Plan.Active);
                Assert.False(fx.Plan.Paused);
                Assert.StartsWith("Resumed job #", fx.Program._lastAction);
            }

            [Fact]
            public void TryMine_does_not_resume_when_mother_just_over_5000m()
            {
                ProgramFixture fx = ReadyResume();
                fx.SetMePosition(5000.1, 0, 0);
                fx.Program.TryMine(false, 0);
                Assert.False(fx.Plan.Active);
                Assert.True(fx.Plan.Paused);
                Assert.Equal("No drill head reported yet", fx.Program._lastAction);
            }

            [Fact]
            public void TryMine_does_not_resume_when_not_paused()
            {
                ProgramFixture fx = ReadyResume();
                fx.Plan.Paused = false;
                fx.Program.TryMine(false, 0);
                Assert.False(fx.Program._lastAction.StartsWith("Resumed job #"));
            }

            [Fact]
            public void TryMine_new_job_gets_id_2_when_counter_starts_at_1()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Lidar.HasTarget = true;
                fx.Lidar.HitPos = Vector3D.Zero;
                fx.Lidar.DigDir = new Vector3D(0, 0, 1);
                WorkerEntry worker = new WorkerEntry();
                worker.WorkerPbId = 222;
                worker.HasHead = true;
                worker.LastSeenTick = 0;
                worker.SpacingX = 3.2;
                worker.SpacingY = 3.2;
                worker.StateCode = 4;
                fx.Registry.Workers.Add(worker);
                fx.Program.TryMine(false, 0);
                Assert.Equal(2, fx.Plan.JobId);
            }

            static ShaftPlan Frame()
            {
                ShaftPlan plan = new ShaftPlan();
                plan.Origin = Vector3D.Zero;
                plan.DigDir = new Vector3D(0, 0, 1);
                plan.SpacingX = 4.0;
                plan.SpacingY = 5.0;
                plan.MaxDepth = 10.0;
                return plan;
            }

            static Vector3D Dir(double dot)
            {
                double x = Math.Sqrt(1.0 - dot * dot);
                return new Vector3D(x, 0, dot);
            }

            static ProgramFixture ReadyResume()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Lidar.HasTarget = true;
                fx.Lidar.HitPos = Vector3D.Zero;
                fx.Lidar.DigDir = new Vector3D(0, 0, 1);
                fx.Plan.Paused = true;
                fx.Plan.Active = false;
                fx.Plan.JobId = 7;
                fx.Plan.Origin = Vector3D.Zero;
                fx.Plan.DigDir = new Vector3D(0, 0, 1);
                fx.Plan.SpacingX = 4.0;
                fx.Plan.SpacingY = 5.0;
                fx.Plan.MaxDepth = 10.0;
                return fx;
            }
        }
    }

    [InvariantCulture]
    public class ResumeDiscoveryTests
    {
        readonly Program.ResumeTests _inner = new Program.ResumeTests();

        [Fact] public void NearTarget_dot_just_above_0_99_is_accepted() { _inner.NearTarget_dot_just_above_0_99_is_accepted(); }
        [Fact] public void NearTarget_dot_just_below_0_99_is_rejected() { _inner.NearTarget_dot_just_below_0_99_is_rejected(); }
        [Fact] public void NearTarget_sideways_exactly_at_limit_is_accepted() { _inner.NearTarget_sideways_exactly_at_limit_is_accepted(); }
        [Fact] public void NearTarget_sideways_just_over_limit_is_rejected() { _inner.NearTarget_sideways_just_over_limit_is_rejected(); }
        [Fact] public void NearTarget_along_axis_at_limit_is_accepted() { _inner.NearTarget_along_axis_at_limit_is_accepted(); }
        [Fact] public void NearTarget_along_axis_just_over_limit_is_rejected() { _inner.NearTarget_along_axis_just_over_limit_is_rejected(); }
        [Fact] public void NearTarget_no_frame_is_rejected() { _inner.NearTarget_no_frame_is_rejected(); }
        [Fact] public void NearTarget_short_dig_direction_is_rejected() { _inner.NearTarget_short_dig_direction_is_rejected(); }
        [Fact] public void TryMine_job_closing_refuses() { _inner.TryMine_job_closing_refuses(); }
        [Fact] public void TryMine_resumes_when_mother_within_5000m() { _inner.TryMine_resumes_when_mother_within_5000m(); }
        [Fact] public void TryMine_does_not_resume_when_mother_just_over_5000m() { _inner.TryMine_does_not_resume_when_mother_just_over_5000m(); }
        [Fact] public void TryMine_does_not_resume_when_not_paused() { _inner.TryMine_does_not_resume_when_not_paused(); }
        [Fact] public void TryMine_new_job_gets_id_2_when_counter_starts_at_1() { _inner.TryMine_new_job_gets_id_2_when_counter_starts_at_1(); }
    }
}
