using System.Text;
using IngameScript;
using VRageMath;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class MotherReadTests
    {
        [Fact]
        public void Receiver_17_field_MSTA_sets_hasBox_false()
        {
            string[] p = Split(Build17());
            Assert.True(FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields));
            long grid;
            Vector3D pos, vel, pole, boxF, boxU, boxH;
            double rad;
            int slot, slots;
            bool recall, hasBox;
            Assert.True(MotherRecv.TryReceive(p, true, 50, 50, out grid, out pos, out vel, out rad, out pole, out slot, out slots, out recall, out hasBox, out boxF, out boxU, out boxH));
            Assert.Equal(801L, grid);
            Assert.False(hasBox);
            Assert.False(recall);
            Assert.False(MotherRecv.TryReceive(p, false, 50, 50, out grid, out pos, out vel, out rad, out pole, out slot, out slots, out recall, out hasBox, out boxF, out boxU, out boxH));
        }

        [Fact]
        public void Receiver_26_field_MSTA_sets_hasBox_and_box_values()
        {
            string[] p = Split(Build26());
            Assert.True(FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields));
            long grid;
            Vector3D pos, vel, pole, boxF, boxU, boxH;
            double rad;
            int slot, slots;
            bool recall, hasBox;
            Assert.True(MotherRecv.TryReceive(p, true, 50, 50, out grid, out pos, out vel, out rad, out pole, out slot, out slots, out recall, out hasBox, out boxF, out boxU, out boxH));
            Assert.True(hasBox);
            Assert.Equal(0.0, boxF.X);
            Assert.Equal(0.0, boxF.Y);
            Assert.Equal(1.0, boxF.Z);
            Assert.Equal(0.0, boxU.X);
            Assert.Equal(1.0, boxU.Y);
            Assert.Equal(0.0, boxU.Z);
            Assert.Equal(10.0, boxH.X);
            Assert.Equal(4.0, boxH.Y);
            Assert.Equal(20.0, boxH.Z);
        }

        static string Build17()
        {
            StringBuilder sb = DockMsg.Start(EscMsg.Mother, 23);
            DockMsg.Add(sb, 801L);
            DockMsg.Add(sb, new Vector3D(1.5, 2.5, 3.5));
            DockMsg.Add(sb, new Vector3D(4.5, 5.5, 6.5));
            DockMsg.Add(sb, 7.25);
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, 2L);
            DockMsg.Add(sb, 5L);
            DockMsg.Add(sb, "P");
            return sb.ToString();
        }

        static string Build26()
        {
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
            return sb.ToString();
        }

        static string[] Split(string text)
        {
            return text.Split(FleetMsg.Sep);
        }
    }
}
