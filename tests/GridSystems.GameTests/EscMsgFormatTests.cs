using System.Text;
using IngameScript;
using VRageMath;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class EscMsgFormatTests
    {
        // Receiver minimums, cited as format constants only (D-12):
        // ECAL 4, MSTA MotherFields, EENY EnemyFields (Combat Drone/Features/Comms.cs lines 85, 86, 101)
        // ESTA StatusFields (Dock Control/Features/Comms.cs line 42)

        [Fact]
        public void ECAL_built_with_DockMsg_has_4_parts_and_reads_back()
        {
            // Documented ECAL: [3] mother grid id (Shared/EscortProtocol.cs line 5).
            StringBuilder sb = DockMsg.Start(EscMsg.Call, 21);
            DockMsg.Add(sb, 601L);
            string[] p = Split(sb.ToString());
            Assert.Equal(4, p.Length);
            Assert.True(FleetMsg.Is(p, EscMsg.Call, 4));
            Assert.Equal(601L, DockMsg.L(p, 3));
            Assert.False(FleetMsg.Is(Cut(p, 3), EscMsg.Call, 4));
        }

        [Fact]
        public void ESTA_built_with_DockMsg_has_StatusFields_parts_and_reads_back()
        {
            // Documented ESTA [0..14] (Shared/EscortProtocol.cs lines 6-8).
            StringBuilder sb = DockMsg.Start(EscMsg.Status, 22);
            DockMsg.Add(sb, 701L);
            DockMsg.Add(sb, 702L);
            DockMsg.Add(sb, "EscA");
            DockMsg.Add(sb, "patrol");
            DockMsg.Add(sb, new Vector3D(1.25, 2.5, 3.75));
            DockMsg.Add(sb, new Vector3D(-4.5, 5.25, 6.125));
            DockMsg.Add(sb, 80L);
            DockMsg.Add(sb, 40L);
            string[] p = Split(sb.ToString());
            Assert.Equal(EscMsg.StatusFields, p.Length);
            Assert.True(FleetMsg.Is(p, EscMsg.Status, EscMsg.StatusFields));
            Assert.Equal(701L, DockMsg.L(p, 3));
            Assert.Equal(702L, DockMsg.L(p, 4));
            Assert.Equal("EscA", p[5]);
            Assert.Equal("patrol", p[6]);
            AssertVec(p, 7, 1.25, 2.5, 3.75);
            AssertVec(p, 10, -4.5, 5.25, 6.125);
            Assert.Equal(80.0, DockMsg.D(p, 13));
            Assert.Equal(40.0, DockMsg.D(p, 14));
            Assert.False(FleetMsg.Is(Cut(p, EscMsg.StatusFields - 1), EscMsg.Status, EscMsg.StatusFields));
        }

        [Fact]
        public void MSTA_built_with_DockMsg_has_MotherFields_parts_and_reads_back()
        {
            // Documented MSTA [0..16] (Shared/EscortProtocol.cs lines 9-10).
            StringBuilder sb = DockMsg.Start(EscMsg.Mother, 23);
            DockMsg.Add(sb, 801L);
            DockMsg.Add(sb, new Vector3D(1.5, 2.5, 3.5));
            DockMsg.Add(sb, new Vector3D(4.5, 5.5, 6.5));
            DockMsg.Add(sb, 7.25);
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, 2L);
            DockMsg.Add(sb, 5L);
            DockMsg.Add(sb, "P");
            string[] p = Split(sb.ToString());
            Assert.Equal(EscMsg.MotherFields, p.Length);
            Assert.True(FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields));
            Assert.Equal(801L, DockMsg.L(p, 3));
            AssertVec(p, 4, 1.5, 2.5, 3.5);
            AssertVec(p, 7, 4.5, 5.5, 6.5);
            Assert.Equal(7.25, DockMsg.D(p, 10));
            AssertVec(p, 11, 0.0, 1.0, 0.0);
            Assert.Equal(2.0, DockMsg.D(p, 14));
            Assert.Equal(5.0, DockMsg.D(p, 15));
            Assert.Equal("P", p[16]);
            Assert.False(FleetMsg.Is(Cut(p, EscMsg.MotherFields - 1), EscMsg.Mother, EscMsg.MotherFields));
        }

        [Fact]
        public void MSTA_with_box_fields_has_MotherBoxFields_parts_and_reads_back()
        {
            // Appended after field 16: [17..19] forward, [20..22] up, [23..25] half-extents. MotherFields stays 17.
            StringBuilder sb = DockMsg.Start(EscMsg.Mother, 25);
            DockMsg.Add(sb, 801L);
            DockMsg.Add(sb, new Vector3D(1.5, 2.5, 3.5));
            DockMsg.Add(sb, new Vector3D(4.5, 5.5, 6.5));
            DockMsg.Add(sb, 7.25);
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, 2L);
            DockMsg.Add(sb, 5L);
            DockMsg.Add(sb, "P");
            DockMsg.Add(sb, new Vector3D(0.0, 0.0, 1.0));
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, new Vector3D(10.0, 4.0, 20.0));
            string[] p = Split(sb.ToString());
            Assert.Equal(EscMsg.MotherBoxFields, p.Length);
            Assert.True(FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields));
            Assert.True(FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherBoxFields));
            AssertVec(p, 17, 0.0, 0.0, 1.0);
            AssertVec(p, 20, 0.0, 1.0, 0.0);
            AssertVec(p, 23, 10.0, 4.0, 20.0);
            Assert.False(FleetMsg.Is(Cut(p, EscMsg.MotherBoxFields - 1), EscMsg.Mother, EscMsg.MotherBoxFields));
        }

        [Fact]
        public void EENY_built_with_DockMsg_has_EnemyFields_parts_and_reads_back()
        {
            // Documented EENY [0..9] (Shared/EscortProtocol.cs line 11).
            StringBuilder sb = DockMsg.Start(EscMsg.Enemy, 24);
            DockMsg.Add(sb, 901L);
            DockMsg.Add(sb, new Vector3D(1.1, 2.2, 3.3));
            DockMsg.Add(sb, new Vector3D(4.4, 5.5, 6.6));
            string[] p = Split(sb.ToString());
            Assert.Equal(EscMsg.EnemyFields, p.Length);
            Assert.True(FleetMsg.Is(p, EscMsg.Enemy, EscMsg.EnemyFields));
            Assert.Equal(901L, DockMsg.L(p, 3));
            AssertVec(p, 4, 1.1, 2.2, 3.3);
            AssertVec(p, 7, 4.4, 5.5, 6.6);
            Assert.False(FleetMsg.Is(Cut(p, EscMsg.EnemyFields - 1), EscMsg.Enemy, EscMsg.EnemyFields));
        }

        static string[] Split(string text)
        {
            return text.Split(FleetMsg.Sep);
        }

        static void AssertVec(string[] p, int i, double x, double y, double z)
        {
            Vector3D v = DockMsg.V(p, i);
            Assert.Equal(x, v.X);
            Assert.Equal(y, v.Y);
            Assert.Equal(z, v.Z);
        }

        static string[] Cut(string[] p, int length)
        {
            string[] cut = new string[length];
            int i;
            for (i = 0; i < length; i++)
                cut[i] = p[i];
            return cut;
        }
    }
}
