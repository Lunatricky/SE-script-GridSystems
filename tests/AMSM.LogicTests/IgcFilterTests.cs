using Sandbox.ModAPI.Ingame;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class IgcFilterTests
        {
            [Fact]
            public void Unicast_other_tag_is_consumed_and_not_handled()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bcastListener = fx.Broadcast;
                fx.UnicastQueue.Enqueue(Reg(222, "OTHER"));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Empty(fx.Registry.Workers);
            }

            [Fact]
            public void Unicast_channel_tag_is_handled()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bcastListener = fx.Broadcast;
                fx.UnicastQueue.Enqueue(Reg(222, "AMS_V1"));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Single(fx.Registry.Workers);
                Assert.Equal(222, fx.Registry.Workers[0].WorkerPbId);
            }

            static MyIGCMessage Reg(long source, string tag)
            {
                return new MyIGCMessage("REG|1|222|333|0|0|0|0|0|Miner", tag, source);
            }
        }
    }

    [InvariantCulture]
    public class IgcFilterDiscoveryTests
    {
        readonly Program.IgcFilterTests _inner = new Program.IgcFilterTests();

        [Fact]
        public void Unicast_other_tag_is_consumed_and_not_handled()
        {
            _inner.Unicast_other_tag_is_consumed_and_not_handled();
        }

        [Fact]
        public void Unicast_channel_tag_is_handled()
        {
            _inner.Unicast_channel_tag_is_handled();
        }
    }
}
