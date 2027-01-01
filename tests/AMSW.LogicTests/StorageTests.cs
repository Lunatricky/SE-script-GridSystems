using System;
using Sandbox.ModAPI.Ingame;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class StorageTests
        {
            const string Rec = "Transit: Checking exit|None|16.8|16.8|3|3|rock|0.0|0.00";

            [Fact]
            public void Empty_storage_load_does_nothing()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program._bindTag = "OLD";
                fx.Blocks.SavedDockConnId = 444;
                fx.Program._stkRec = Rec;
                fx.Program.LoadStorage();
                Assert.Equal(222, fx.Program._motherPbId);
                Assert.Equal(333, fx.Program._motherGridId);
                Assert.Equal("OLD", fx.Program._bindTag);
                Assert.Equal(444, fx.Blocks.SavedDockConnId);
                Assert.Equal(Rec, fx.Program._stkRec);
            }

            [Fact]
            public void Copy_starts_fresh_and_skips_saved_fields()
            {
                string storage =
                    "I|222\n" +
                    "C|444\n" +
                    "M|555\n" +
                    "G|666\n" +
                    "K|OTHER\n" +
                    "X|" + Rec + "\n";
                ProgramFixture fx = ProgramFixture.Create(111, storage);
                fx.Program.LoadStorage();
                Assert.Equal(0, fx.Program._motherPbId);
                Assert.Equal(0, fx.Program._motherGridId);
                Assert.Null(fx.Program._bindTag);
                Assert.Equal(0, fx.Blocks.SavedDockConnId);
                Assert.Equal("", fx.Program._stkRec);
            }

            [Fact]
            public void Own_storage_restores_C_M_G_K_X()
            {
                string storage =
                    "I|111\n" +
                    "C|444\n" +
                    "M|555\n" +
                    "G|666\n" +
                    "K|AMS_V1\n" +
                    "X|" + Rec + "\n";
                ProgramFixture fx = ProgramFixture.Create(111, storage);
                fx.Program.LoadStorage();
                Assert.Equal(444, fx.Blocks.SavedDockConnId);
                Assert.Equal(555, fx.Program._motherPbId);
                Assert.Equal(666, fx.Program._motherGridId);
                Assert.Equal("AMS_V1", fx.Program._bindTag);
                Assert.Equal(Rec, fx.Program._stkRec);
            }

            [Fact]
            public void Save_writes_I_first_and_K_only_when_bind_tag_set()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bindTag = null;
                fx.Program.Save();
                string saved = fx.GridProgram.Storage;
                string[] lines = saved.Split('\n');
                Assert.Equal("I|111", lines[0]);
                Assert.DoesNotContain("K|", saved);

                fx.Program._bindTag = "AMS_V1";
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Program.Save();
                saved = fx.GridProgram.Storage;
                lines = saved.Split('\n');
                Assert.Equal("I|111", lines[0]);
                Assert.Contains("K|AMS_V1", saved);
                Assert.Contains("M|222", saved);
                Assert.Contains("G|333", saved);
            }

            [Fact]
            public void Save_load_round_trip_keeps_binding_and_tag()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._bindTag = "AMS_V1";
                fx.Program._motherPbId = 222;
                fx.Program._motherGridId = 333;
                fx.Blocks.SavedDockConnId = 444;
                fx.Program.Save();
                string saved = fx.GridProgram.Storage;

                ProgramFixture loaded = ProgramFixture.Create(111, saved);
                loaded.Program.LoadStorage();
                Assert.Equal(222, loaded.Program._motherPbId);
                Assert.Equal(333, loaded.Program._motherGridId);
                Assert.Equal("AMS_V1", loaded.Program._bindTag);
                Assert.Equal(444, loaded.Blocks.SavedDockConnId);
            }

            [Fact]
            public void X_record_round_trip_is_verbatim()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|111\nX|" + Rec + "\n");
                fx.Program.LoadStorage();
                Assert.Equal(Rec, fx.Program._stkRec);
                fx.Program.Save();
                Assert.Contains("X|" + Rec, fx.GridProgram.Storage);
            }

            [Fact]
            public void StkWhy_returns_text_before_first_bar()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._stkRec = Rec;
                Assert.Equal("Transit: Checking exit", fx.Program.StkWhy());
            }

            [Fact]
            public void Empty_X_record_writes_no_X_line()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Program._stkRec = "";
                fx.Program.Save();
                Assert.DoesNotContain("X|", fx.GridProgram.Storage);
            }

            [Fact]
            public void Copy_does_not_restore_X_record()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|222\nX|" + Rec + "\n");
                fx.Program._stkRec = "";
                fx.Program.LoadStorage();
                Assert.Equal("", fx.Program._stkRec);
            }
        }
    }

    [InvariantCulture]
    public class StorageDiscoveryTests
    {
        readonly Program.StorageTests _inner = new Program.StorageTests();

        [Fact]
        public void Empty_storage_load_does_nothing()
        {
            _inner.Empty_storage_load_does_nothing();
        }

        [Fact]
        public void Copy_starts_fresh_and_skips_saved_fields()
        {
            _inner.Copy_starts_fresh_and_skips_saved_fields();
        }

        [Fact]
        public void Own_storage_restores_C_M_G_K_X()
        {
            _inner.Own_storage_restores_C_M_G_K_X();
        }

        [Fact]
        public void Save_writes_I_first_and_K_only_when_bind_tag_set()
        {
            _inner.Save_writes_I_first_and_K_only_when_bind_tag_set();
        }

        [Fact]
        public void Save_load_round_trip_keeps_binding_and_tag()
        {
            _inner.Save_load_round_trip_keeps_binding_and_tag();
        }

        [Fact]
        public void X_record_round_trip_is_verbatim()
        {
            _inner.X_record_round_trip_is_verbatim();
        }

        [Fact]
        public void StkWhy_returns_text_before_first_bar()
        {
            _inner.StkWhy_returns_text_before_first_bar();
        }

        [Fact]
        public void Empty_X_record_writes_no_X_line()
        {
            _inner.Empty_X_record_writes_no_X_line();
        }

        [Fact]
        public void Copy_does_not_restore_X_record()
        {
            _inner.Copy_does_not_restore_X_record();
        }
    }
}
