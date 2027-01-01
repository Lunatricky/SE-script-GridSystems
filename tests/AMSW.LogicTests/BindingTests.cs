using NSubstitute;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class BindingTests
        {
            [Fact]
            public void Listen_same_tag_keeps_binding_and_does_not_save()
            {
                ProgramFixture fx = Bound("AMS_V1", "keep-storage");
                fx.Program.Listen();
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(333, fx.Program._motherGridId);
                Assert.Equal("AMS_V1", fx.Program._bindTag);
                Assert.Equal("keep-storage", fx.GridProgram.Storage);
            }

            [Fact]
            public void Listen_other_tag_while_bound_clears_binding_on_first_call()
            {
                ProgramFixture fx = Bound("OLD", "I|111\n");
                fx.SetChannel("NEW");
                fx.Program.Listen();
                Assert.Equal(0, fx.Program._motherPbId);
                Assert.Equal(0, fx.Program._motherGridId);
                Assert.Equal("NEW", fx.Program._bindTag);
                Assert.Contains("K|NEW", fx.GridProgram.Storage);
                fx.Tx.Tick(fx.Igc);
                fx.Igc.DidNotReceive().SendBroadcastMessage(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TransmissionDistance>());
            }

            [Fact]
            public void Listen_reload_other_tag_sends_registration_on_new_tag()
            {
                ProgramFixture fx = Bound("OLD", "I|111\n");
                fx.Program._lsnTag = "OLD";
                fx.Program._bcastListener = fx.Broadcast;
                fx.SetChannel("NEW");
                fx.Program.Listen();
                Assert.Equal(0, fx.Program._motherPbId);
                Assert.Equal("NEW", fx.Program._bindTag);
                fx.Tx.Tick(fx.Igc);
                fx.Igc.Received(1).SendBroadcastMessage("NEW", Arg.Any<string>(), Arg.Any<TransmissionDistance>());
            }

            [Fact]
            public void Listen_old_save_without_K_keeps_binding_and_adopts_tag()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "keep-storage");
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = null;
                fx.Program.Listen();
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(333, fx.Program._motherGridId);
                Assert.Equal("AMS_V1", fx.Program._bindTag);
                Assert.Contains("K|AMS_V1", fx.GridProgram.Storage);
            }

            [Fact]
            public void Bind_zero_pb_does_nothing()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "keep-storage");
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = "AMS_V1";
                fx.Program.Bind(0, 444);
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(333, fx.Program._motherGridId);
                Assert.Equal("keep-storage", fx.GridProgram.Storage);
            }

            [Fact]
            public void Bind_grid_id_zero_does_not_overwrite()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = "AMS_V1";
                fx.Program.Bind(222, 0);
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(333, fx.Program._motherGridId);
            }

            [Fact]
            public void Bind_no_change_does_not_save()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "keep-storage");
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = "AMS_V1";
                fx.Program.Bind(222, 333);
                Assert.Equal("keep-storage", fx.GridProgram.Storage);
            }

            [Fact]
            public void AcceptOrder_non_order_kind_is_accepted()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Assert.True(fx.Program.AcceptOrder("REG", 222));
            }

            [Fact]
            public void AcceptOrder_bound_accepts_mother_sender()
            {
                ProgramFixture fx = Bound("AMS_V1", "");
                Assert.True(fx.Program.AcceptOrder(MsgJob, 222));
            }

            [Fact]
            public void AcceptOrder_bound_rejects_other_sender()
            {
                ProgramFixture fx = Bound("AMS_V1", "");
                Assert.False(fx.Program.AcceptOrder(MsgJob, 999));
            }

            [Fact]
            public void AcceptOrder_unbound_RCL_undocked_is_accepted()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Assert.True(fx.Program.AcceptOrder(MsgRecall, 222));
            }

            [Fact]
            public void AcceptOrder_unbound_RCL_docked_elsewhere_is_refused()
            {
                ProgramFixture fx = DockedElsewhere();
                Assert.False(fx.Program.AcceptOrder(MsgRecall, 222));
            }

            [Fact]
            public void AcceptOrder_unbound_STP_SKP_LIM_are_refused()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Assert.False(fx.Program.AcceptOrder(MsgStop, 222));
                Assert.False(fx.Program.AcceptOrder(MsgSkip, 222));
                Assert.False(fx.Program.AcceptOrder(MsgLim, 222));
            }

            [Fact]
            public void AcceptOrder_unbound_JOB_HVR_DBCN_bind_to_sender()
            {
                AssertBinds(MsgJob);
                AssertBinds(MsgHover);
                AssertBinds(MsgDockBcn);
            }

            [Fact]
            public void AcceptOrder_unbound_SHF_END_accepted_without_binding()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Assert.True(fx.Program.AcceptOrder(MsgShaft, 222));
                Assert.Equal(0, fx.Program._motherPbId);
                Assert.True(fx.Program.AcceptOrder(MsgEnd, 222));
                Assert.Equal(0, fx.Program._motherPbId);
            }

            [Fact]
            public void TakeBind_too_few_fields_does_nothing()
            {
                ProgramFixture fx = DockedElsewhere();
                fx.Program.TakeBind(222, new string[] { "BND", "1", "222", "333" });
                Assert.Equal(0, fx.Program._motherPbId);
            }

            [Fact]
            public void TakeBind_not_docked_does_nothing()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program.TakeBind(222, BindFields(222, 333, 444));
                Assert.Equal(0, fx.Program._motherPbId);
            }

            [Fact]
            public void TakeBind_id_mismatch_does_nothing()
            {
                ProgramFixture fx = DockedElsewhere();
                fx.Program.TakeBind(222, BindFields(222, 999, 888));
                Assert.Equal(0, fx.Program._motherPbId);
            }

            [Fact]
            public void TakeBind_connector_match_binds()
            {
                ProgramFixture fx = DockedElsewhere();
                fx.Program.TakeBind(222, BindFields(222, 0, 444));
                Assert.Equal(222, fx.Program._motherPbId);
            }

            [Fact]
            public void TakeBind_grid_match_binds()
            {
                ProgramFixture fx = DockedElsewhere();
                fx.Program.TakeBind(222, BindFields(222, 555, 0));
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(555, fx.Program._motherGridId);
            }

            [Fact]
            public void TakeBind_sender_zero_uses_payload_pb_id()
            {
                ProgramFixture fx = DockedElsewhere();
                fx.Program.TakeBind(0, BindFields(777, 555, 444));
                Assert.Equal(777, fx.Program._motherPbId);
            }

            [Fact]
            public void Unicast_other_tag_is_consumed_and_not_handled()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bcastListener = fx.Broadcast;
                fx.UnicastQueue.Enqueue(new MyIGCMessage("JOB|1|0", "OTHER", 222));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Equal(0, fx.Program._motherPbId);
            }

            [Fact]
            public void Unicast_channel_tag_is_handled()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bcastListener = fx.Broadcast;
                fx.UnicastQueue.Enqueue(new MyIGCMessage("JOB|1|0", "AMS_V1", 222));
                fx.Program.ProcessIncomingIgc();
                Assert.Empty(fx.UnicastQueue);
                Assert.Equal(222, fx.Program._motherPbId);
            }

            static ProgramFixture Bound(string tag, string storage)
            {
                ProgramFixture fx = ProgramFixture.Create(111, storage);
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = tag;
                return fx;
            }

            static ProgramFixture DockedElsewhere()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                IMyShipConnector dock = Substitute.For<IMyShipConnector>();
                IMyShipConnector other = Substitute.For<IMyShipConnector>();
                IMyCubeGrid otherGrid = Substitute.For<IMyCubeGrid>();
                dock.Closed.Returns(false);
                dock.Status.Returns(MyShipConnectorStatus.Connected);
                other.Closed.Returns(false);
                other.EntityId.Returns(444);
                otherGrid.EntityId.Returns(555);
                other.CubeGrid.Returns(otherGrid);
                dock.OtherConnector.Returns(other);
                fx.Blocks.DockConnector = dock;
                return fx;
            }

            static void AssertBinds(string kind)
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                Assert.True(fx.Program.AcceptOrder(kind, 222));
                Assert.Equal(222, fx.Program._motherPbId);
            }

            static string[] BindFields(long pbId, long gridId, long connId)
            {
                return new string[] { "BND", "1", pbId.ToString(), gridId.ToString(), connId.ToString() };
            }
        }
    }

    [InvariantCulture]
    public class BindingDiscoveryTests
    {
        readonly Program.BindingTests _inner = new Program.BindingTests();

        [Fact] public void Listen_same_tag_keeps_binding_and_does_not_save() { _inner.Listen_same_tag_keeps_binding_and_does_not_save(); }
        [Fact] public void Listen_other_tag_while_bound_clears_binding_on_first_call() { _inner.Listen_other_tag_while_bound_clears_binding_on_first_call(); }
        [Fact] public void Listen_reload_other_tag_sends_registration_on_new_tag() { _inner.Listen_reload_other_tag_sends_registration_on_new_tag(); }
        [Fact] public void Listen_old_save_without_K_keeps_binding_and_adopts_tag() { _inner.Listen_old_save_without_K_keeps_binding_and_adopts_tag(); }
        [Fact] public void Bind_zero_pb_does_nothing() { _inner.Bind_zero_pb_does_nothing(); }
        [Fact] public void Bind_grid_id_zero_does_not_overwrite() { _inner.Bind_grid_id_zero_does_not_overwrite(); }
        [Fact] public void Bind_no_change_does_not_save() { _inner.Bind_no_change_does_not_save(); }
        [Fact] public void AcceptOrder_non_order_kind_is_accepted() { _inner.AcceptOrder_non_order_kind_is_accepted(); }
        [Fact] public void AcceptOrder_bound_accepts_mother_sender() { _inner.AcceptOrder_bound_accepts_mother_sender(); }
        [Fact] public void AcceptOrder_bound_rejects_other_sender() { _inner.AcceptOrder_bound_rejects_other_sender(); }
        [Fact] public void AcceptOrder_unbound_RCL_undocked_is_accepted() { _inner.AcceptOrder_unbound_RCL_undocked_is_accepted(); }
        [Fact] public void AcceptOrder_unbound_RCL_docked_elsewhere_is_refused() { _inner.AcceptOrder_unbound_RCL_docked_elsewhere_is_refused(); }
        [Fact] public void AcceptOrder_unbound_STP_SKP_LIM_are_refused() { _inner.AcceptOrder_unbound_STP_SKP_LIM_are_refused(); }
        [Fact] public void AcceptOrder_unbound_JOB_HVR_DBCN_bind_to_sender() { _inner.AcceptOrder_unbound_JOB_HVR_DBCN_bind_to_sender(); }
        [Fact] public void AcceptOrder_unbound_SHF_END_accepted_without_binding() { _inner.AcceptOrder_unbound_SHF_END_accepted_without_binding(); }
        [Fact] public void TakeBind_too_few_fields_does_nothing() { _inner.TakeBind_too_few_fields_does_nothing(); }
        [Fact] public void TakeBind_not_docked_does_nothing() { _inner.TakeBind_not_docked_does_nothing(); }
        [Fact] public void TakeBind_id_mismatch_does_nothing() { _inner.TakeBind_id_mismatch_does_nothing(); }
        [Fact] public void TakeBind_connector_match_binds() { _inner.TakeBind_connector_match_binds(); }
        [Fact] public void TakeBind_grid_match_binds() { _inner.TakeBind_grid_match_binds(); }
        [Fact] public void TakeBind_sender_zero_uses_payload_pb_id() { _inner.TakeBind_sender_zero_uses_payload_pb_id(); }
        [Fact] public void Unicast_other_tag_is_consumed_and_not_handled() { _inner.Unicast_other_tag_is_consumed_and_not_handled(); }
        [Fact] public void Unicast_channel_tag_is_handled() { _inner.Unicast_channel_tag_is_handled(); }
    }
}
