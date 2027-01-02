using System;
using IngameScript;
using VRageMath;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class SlotRouteTests
    {
        // Long carrier: half-extents X right 20, Y up 10, Z forward 40. Axes world-aligned.
        static readonly Vector3D C = Vector3D.Zero;
        static readonly Vector3D F = Vector3D.Forward;
        static readonly Vector3D U = Vector3D.Up;
        static readonly Vector3D MotherH = new Vector3D(20, 10, 40);
        static readonly Vector3D HullH = new Vector3D(4, 2, 6);
        const double HullMargin = 5;
        const double SafeMargin = 20;
        const double SafeSpeed = 10;

        static Vector3D Pad()
        {
            return SlotRoute.PadHalf(MotherH, SlotRoute.DroneRadius(HullH), HullMargin);
        }

        static Vector3D RightHover()
        {
            // Above the right face, toward the rear: a straight line to a rear slot clips the padded box.
            var h = Pad();
            return new Vector3D(h.X + 8, h.Y - 4, 8);
        }

        static Vector3D RearSlot()
        {
            var h = Pad();
            return new Vector3D(0, h.Y - 4, -h.Z - 40);
        }

        static Vector3D FarSlot()
        {
            return new Vector3D(-1000, 0, 0);
        }

        static Vector3D ClearSlot()
        {
            var h = Pad();
            return new Vector3D(h.X + 8, 0, 1000);
        }

        [Fact]
        public void Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box()
        {
            Vector3D start = RightHover();
            Vector3D slot = RearSlot();
            Vector3D oldWp = SlotRoute.StraightGoal(slot);
            Assert.Equal(slot, oldWp);
            Assert.True(SlotRoute.SegmentHitsBox(start, oldWp, C, F, U, Pad()));
            bool detour;
            Vector3D pref;
            Vector3D wp = SlotRoute.NextWaypoint(start, slot, C, F, U, Pad(), false, Vector3D.Zero, out detour, out pref);
            Assert.True(detour);
            Assert.NotEqual(slot, wp);
        }

        [Fact]
        public void Old_straight_line_from_right_hover_to_far_slot_hits_padded_box()
        {
            Vector3D start = RightHover();
            Vector3D slot = FarSlot();
            Assert.True(SlotRoute.SegmentHitsBox(start, SlotRoute.StraightGoal(slot), C, F, U, Pad()));
            bool detour;
            Vector3D pref;
            Vector3D wp = SlotRoute.NextWaypoint(start, slot, C, F, U, Pad(), false, Vector3D.Zero, out detour, out pref);
            Assert.True(detour);
            Assert.NotEqual(slot, wp);
        }

        [Fact]
        public void Far_side_slot_from_right_hover_routes_around_padded_box()
        {
            AssertRouteClear(RightHover(), FarSlot());
        }

        [Fact]
        public void Rear_slot_from_right_hover_routes_around_padded_box()
        {
            AssertRouteClear(RightHover(), RearSlot());
        }

        [Fact]
        public void Start_inside_padded_box_exits_then_stays_outside()
        {
            Vector3D start = new Vector3D(5, 0, 0);
            Assert.True(SlotRoute.IsInsideBox(start, C, F, U, Pad()));
            bool detour;
            Vector3D pref;
            Vector3D wp = SlotRoute.NextWaypoint(start, RearSlot(), C, F, U, Pad(), false, Vector3D.Zero, out detour, out pref);
            Assert.True(detour);
            Assert.False(SlotRoute.IsInsideBox(wp, C, F, U, Pad()));
            AssertRouteClear(wp, RearSlot());
        }

        [Fact]
        public void Straight_line_already_clear_returns_slot()
        {
            Vector3D start = RightHover();
            Vector3D slot = ClearSlot();
            Assert.False(SlotRoute.SegmentHitsBox(start, slot, C, F, U, Pad()));
            bool detour;
            Vector3D pref;
            Vector3D wp = SlotRoute.NextWaypoint(start, slot, C, F, U, Pad(), false, Vector3D.Zero, out detour, out pref);
            Assert.False(detour);
            Assert.Equal(slot, wp);
        }

        [Fact]
        public void Route_legs_never_enter_padded_box()
        {
            AssertRouteClear(RightHover(), RearSlot());
            AssertRouteClear(RightHover(), FarSlot());
        }

        [Fact]
        public void Sticky_side_is_kept_until_straight_leg_is_clear()
        {
            Vector3D start = RightHover();
            Vector3D slot = RearSlot();
            bool detour;
            Vector3D pref;
            Vector3D wp1 = SlotRoute.NextWaypoint(start, slot, C, F, U, Pad(), false, Vector3D.Zero, out detour, out pref);
            Assert.True(detour);
            Vector3D mid = start + (wp1 - start) * 0.3;
            Vector3D pref2;
            bool detour2;
            Vector3D wpKeep = SlotRoute.NextWaypoint(mid, slot, C, F, U, Pad(), true, pref, out detour2, out pref2);
            Assert.True(detour2);
            Vector3D wpFreshPref;
            bool detourFresh;
            Vector3D wpFresh = SlotRoute.NextWaypoint(mid, slot, C, F, U, Pad(), false, Vector3D.Zero, out detourFresh, out wpFreshPref);
            double keep = (SlotRoute.ToBox(wpKeep, C, F, U) - pref).LengthSquared();
            double fresh = (SlotRoute.ToBox(wpFresh, C, F, U) - pref).LengthSquared();
            Assert.True(keep <= fresh + 1e-6);

            // A start on the opposite side: a fresh choice takes that side; the kept preference holds the first side
            // when that kept face is still a reachable hop.
            Vector3D otherStart = new Vector3D(-Pad().X - 8, Pad().Y - 4, 8);
            bool detourOther;
            Vector3D prefOther;
            Vector3D wpOther = SlotRoute.NextWaypoint(otherStart, slot, C, F, U, Pad(), false, Vector3D.Zero, out detourOther, out prefOther);
            Assert.True(detourOther);
            Vector3D midOther = otherStart + (wpOther - otherStart) * 0.3;
            bool detourHeld;
            Vector3D prefHeld;
            Vector3D wpHeld = SlotRoute.NextWaypoint(midOther, slot, C, F, U, Pad(), true, pref, out detourHeld, out prefHeld);
            bool detourFreshOther;
            Vector3D prefFreshOther;
            Vector3D wpFreshOther = SlotRoute.NextWaypoint(midOther, slot, C, F, U, Pad(), false, Vector3D.Zero, out detourFreshOther, out prefFreshOther);
            Assert.True(detourHeld);
            Assert.True(detourFreshOther);
            if ((wpFreshOther - wpHeld).LengthSquared() > 1.0)
            {
                double heldToPref = (SlotRoute.ToBox(wpHeld, C, F, U) - pref).LengthSquared();
                double freshToPref = (SlotRoute.ToBox(wpFreshOther, C, F, U) - pref).LengthSquared();
                Assert.True(heldToPref <= freshToPref + 1e-6);
            }
            else
            {
                // Search a band of starts until a fresh choice picks the other side while the kept side is held.
                bool found = false;
                int ix, iy, iz;
                for (ix = -2; ix <= 2 && !found; ix++)
                    for (iy = -2; iy <= 2 && !found; iy++)
                        for (iz = -2; iz <= 2 && !found; iz++)
                        {
                            Vector3D s = midOther + new Vector3D(ix * 6, iy * 6, iz * 6);
                            bool dHeld, dFresh;
                            Vector3D pHeld, pFresh, wHeld, wFresh;
                            wHeld = SlotRoute.NextWaypoint(s, slot, C, F, U, Pad(), true, pref, out dHeld, out pHeld);
                            wFresh = SlotRoute.NextWaypoint(s, slot, C, F, U, Pad(), false, Vector3D.Zero, out dFresh, out pFresh);
                            if (!dHeld || !dFresh) continue;
                            if ((wHeld - wFresh).LengthSquared() <= 1.0) continue;
                            double h = (SlotRoute.ToBox(wHeld, C, F, U) - pref).LengthSquared();
                            double f = (SlotRoute.ToBox(wFresh, C, F, U) - pref).LengthSquared();
                            Assert.True(h <= f + 1e-6);
                            found = true;
                        }
                Assert.True(found);
            }
        }

        [Fact]
        public void Speed_cap_inside_safety_zone_and_released_outside_when_straight_clear()
        {
            Vector3D pad = Pad();
            Vector3D inside = RightHover();
            Assert.True(SlotRoute.InSafetyZone(inside, C, F, U, pad, SafeMargin));
            Assert.Equal(SafeSpeed, SlotRoute.CapSpeed(100, true, false, SafeSpeed));
            Assert.Equal(SafeSpeed, SlotRoute.CapSpeed(40, true, true, SafeSpeed));
            Vector3D outside = new Vector3D(pad.X + SafeMargin + 50, 0, 0);
            Assert.False(SlotRoute.InSafetyZone(outside, C, F, U, pad, SafeMargin));
            Vector3D slot = new Vector3D(pad.X + SafeMargin + 50, 0, 1000);
            bool clear = !SlotRoute.SegmentHitsBox(outside, slot, C, F, U, pad);
            Assert.True(clear);
            Assert.Equal(40, SlotRoute.CapSpeed(40, false, true, SafeSpeed));
            Assert.Equal(SafeSpeed, SlotRoute.CapSpeed(40, false, false, SafeSpeed));
        }

        [Fact]
        public void No_box_known_near_mother_holds_far_does_not()
        {
            double droneR = SlotRoute.DroneRadius(HullH);
            Assert.True(SlotRoute.ShouldHold(false, 30, 50, droneR, SafeMargin));
            Assert.False(SlotRoute.ShouldHold(false, 500, 50, droneR, SafeMargin));
            Assert.False(SlotRoute.ShouldHold(true, 30, 50, droneR, SafeMargin));
        }

        [Fact]
        public void Mother_hit_on_straight_leg_is_blocked_planned_route_may_ignore()
        {
            Assert.False(SlotRoute.LookHitClear(99, 1, 99, false));
            Assert.True(SlotRoute.LookHitClear(99, 1, 99, true));
            Assert.True(SlotRoute.LookHitClear(0, 1, 99, false));
            Assert.True(SlotRoute.LookHitClear(1, 1, 99, false));
            Assert.False(SlotRoute.LookHitClear(7, 1, 99, false));
        }

        [Fact]
        public void Larger_hull_grows_padded_box()
        {
            Vector3D small = SlotRoute.PadHalf(MotherH, SlotRoute.DroneRadius(new Vector3D(2, 1, 3)), HullMargin);
            Vector3D large = SlotRoute.PadHalf(MotherH, SlotRoute.DroneRadius(new Vector3D(8, 4, 12)), HullMargin);
            Assert.True(large.X > small.X && large.Y > small.Y && large.Z > small.Z);
        }

        static void AssertRouteClear(Vector3D start, Vector3D slot)
        {
            Vector3D pad = Pad();
            Vector3D pos = start;
            bool hasPref = false;
            Vector3D pref = Vector3D.Zero;
            int i;
            for (i = 0; i < 24; i++)
            {
                bool detour;
                Vector3D nextPref;
                Vector3D wp = SlotRoute.NextWaypoint(pos, slot, C, F, U, pad, hasPref, pref, out detour, out nextPref);
                if (!SlotRoute.IsInsideBox(pos, C, F, U, pad))
                    Assert.False(SlotRoute.SegmentHitsBox(pos, wp, C, F, U, pad));
                if (!detour)
                {
                    Assert.Equal(slot, wp);
                    Assert.False(SlotRoute.SegmentHitsBox(pos, slot, C, F, U, pad));
                    return;
                }
                hasPref = true;
                pref = nextPref;
                pos = wp;
            }
            Assert.Fail("route did not clear within 24 hops");
        }
    }
}
