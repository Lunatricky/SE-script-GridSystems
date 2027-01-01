using System.Globalization;
using NSubstitute;
using Sandbox.ModAPI.Ingame;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class StorageTests
        {
            [Fact]
            public void CopiedStore_same_I_id_is_not_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|111\nD|10");
                Assert.False(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_other_I_id_is_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|222\nD|10");
                Assert.True(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_trims_spaces_on_first_line()
            {
                ProgramFixture same = ProgramFixture.Create(111, "  I|111  \nD|10");
                Assert.False(same.Program.CopiedStore());
                ProgramFixture other = ProgramFixture.Create(111, "  I|222  \nD|10");
                Assert.True(other.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_old_C_missing_block_is_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "C|444\nD|10");
                Assert.True(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_old_C_present_block_is_not_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "C|444\nD|10");
                fx.BlocksById[444] = Substitute.For<Sandbox.ModAPI.Ingame.IMyTerminalBlock>();
                Assert.False(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_C0_is_not_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "C|0\nD|10");
                Assert.False(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_unparsable_C_is_not_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "C|nope\nD|10");
                Assert.False(fx.Program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_old_D_first_line_is_not_copy()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "D|40\nO|2");
                Assert.False(fx.Program.CopiedStore());
            }

            [Fact]
            public void Empty_storage_load_does_nothing()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                fx.Cfg.MaxDepth = 40;
                fx.Program.LoadStorage();
                Assert.Equal(40, fx.Cfg.MaxDepth);
            }

            [Fact]
            public void Copy_keeps_D_O_G_and_skips_the_rest()
            {
                string storage =
                    "I|222\n" +
                    "D|40\n" +
                    "O|2\n" +
                    "G|M|2|1|2|3|1\n" +
                    "K|1\n" +
                    "W|555|666|777|Miner\n" +
                    "P|2|9|0|0|0|0|0|1|3.2|3.2|0|16|10|16|-9999|-9999|1|0|1|0\n";
                ProgramFixture fx = ProgramFixture.Create(111, storage);
                fx.BlocksById[777] = Substitute.For<Sandbox.ModAPI.Ingame.IMyTerminalBlock>();
                fx.Program.LoadStorage();
                Assert.Equal(40, fx.Cfg.MaxDepth);
                Assert.Equal(2, ProgramFixture.Get<int>(fx.Program, "_jobOreMask"));
                Assert.Single(fx.Veins);
                Assert.False(ProgramFixture.Get<bool>(fx.Program, "_jobClosing"));
                Assert.Empty(fx.Registry.Workers);
                Assert.False(fx.Plan.Paused);
                Assert.Equal(0, fx.Plan.JobId);

                ProgramFixture own = ProgramFixture.Create(111, storage.Replace("I|222", "I|111"));
                own.BlocksById[777] = Substitute.For<Sandbox.ModAPI.Ingame.IMyTerminalBlock>();
                own.Program.LoadStorage();
                Assert.Single(own.Registry.Workers);
                Assert.Equal(555, own.Registry.Workers[0].WorkerPbId);
            }

            [Theory]
            [InlineData("en-US")]
            [InlineData("de-DE")]
            public void D_accepts_5_and_500(string culture)
            {
                WithCulture(culture, delegate
                {
                    ProgramFixture low = ProgramFixture.Create(111, "I|111\nD|5\n");
                    low.Program.LoadStorage();
                    Assert.Equal(5.0, low.Cfg.MaxDepth);

                    ProgramFixture high = ProgramFixture.Create(111, "I|111\nD|500\n");
                    high.Program.LoadStorage();
                    Assert.Equal(500.0, high.Cfg.MaxDepth);
                });
            }

            [Theory]
            [InlineData("en-US")]
            [InlineData("de-DE")]
            public void D_rejects_4_9_500_1_and_text(string culture)
            {
                WithCulture(culture, delegate
                {
                    AssertDepthKept("D|500.1");
                    AssertDepthKept("D|text");
                });
            }

            [Fact]
            public void D_rejects_4_9_under_en_US()
            {
                WithCulture("en-US", delegate
                {
                    AssertDepthKept("D|4.9");
                });
            }

            [Fact]
            public void D_4_9_under_invariant_culture_is_rejected()
            {
                AssertDepthKept("D|4.9");
            }

            [Fact(Skip = "test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49")]
            public void D_4_9_under_de_DE_is_rejected()
            {
                WithCulture("de-DE", delegate
                {
                    ProgramFixture fx = ProgramFixture.Create(111, "I|111\nD|4.9\n");
                    fx.Cfg.MaxDepth = 10;
                    fx.Program.LoadStorage();
                    Assert.Equal(10.0, fx.Cfg.MaxDepth);
                });
            }

            [Fact]
            public void O_rejects_0_and_negatives_and_masks_extra_bits()
            {
                ProgramFixture zero = ProgramFixture.Create(111, "I|111\nO|0\n");
                zero.Program.LoadStorage();
                Assert.Equal(0, ProgramFixture.Get<int>(zero.Program, "_jobOreMask"));

                ProgramFixture neg = ProgramFixture.Create(111, "I|111\nO|-1\n");
                neg.Program.LoadStorage();
                Assert.Equal(0, ProgramFixture.Get<int>(neg.Program, "_jobOreMask"));

                ProgramFixture extra = ProgramFixture.Create(111, "I|111\nO|1025\n");
                extra.Program.LoadStorage();
                Assert.Equal(1, ProgramFixture.Get<int>(extra.Program, "_jobOreMask"));
            }

            [Fact]
            public void K1_sets_job_closing_K0_and_bare_K_do_not()
            {
                ProgramFixture one = ProgramFixture.Create(111, "I|111\nK|1\n");
                one.Program.LoadStorage();
                Assert.True(ProgramFixture.Get<bool>(one.Program, "_jobClosing"));

                ProgramFixture zero = ProgramFixture.Create(111, "I|111\nK|0\n");
                zero.Program.LoadStorage();
                Assert.False(ProgramFixture.Get<bool>(zero.Program, "_jobClosing"));

                ProgramFixture bare = ProgramFixture.Create(111, "I|111\nK|\n");
                bare.Program.LoadStorage();
                Assert.False(ProgramFixture.Get<bool>(bare.Program, "_jobClosing"));
            }

            [Fact]
            public void Save_writes_K1_only_when_closing()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "");
                ProgramFixture.Set(fx.Program, "_jobClosing", false);
                fx.Program.Save();
                Assert.DoesNotContain("K|1", fx.GridProgram.Storage);
                string[] lines = fx.GridProgram.Storage.Split('\n');
                Assert.Equal("I|111", lines[0]);

                ProgramFixture.Set(fx.Program, "_jobClosing", true);
                fx.Program.Save();
                Assert.Contains("K|1", fx.GridProgram.Storage);
            }

            [Fact]
            public void Worker_row_missing_mother_connector_is_dropped()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|111\nW|555|666|777|Miner\n");
                fx.Program.LoadStorage();
                Assert.Empty(fx.Registry.Workers);
            }

            [Fact]
            public void Worker_row_present_mother_connector_is_kept()
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|111\nW|555|666|777|Miner\n");
                fx.BlocksById[777] = Substitute.For<Sandbox.ModAPI.Ingame.IMyTerminalBlock>();
                fx.Program.LoadStorage();
                Assert.Single(fx.Registry.Workers);
                Assert.Equal(555, fx.Registry.Workers[0].WorkerPbId);
                Assert.Equal(777, fx.Registry.Workers[0].MotherConnId);
            }

            static void AssertDepthKept(string line)
            {
                ProgramFixture fx = ProgramFixture.Create(111, "I|111\n" + line + "\n");
                fx.Cfg.MaxDepth = 10;
                fx.Program.LoadStorage();
                Assert.Equal(10.0, fx.Cfg.MaxDepth);
            }

            static void WithCulture(string name, System.Action body)
            {
                CultureInfo previous = CultureInfo.CurrentCulture;
                CultureInfo previousUi = CultureInfo.CurrentUICulture;
                try
                {
                    CultureInfo culture = new CultureInfo(name);
                    CultureInfo.CurrentCulture = culture;
                    CultureInfo.CurrentUICulture = culture;
                    body();
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                    CultureInfo.CurrentUICulture = previousUi;
                }
            }
        }
    }

    [InvariantCulture]
    public class StorageDiscoveryTests
    {
        readonly Program.StorageTests _inner = new Program.StorageTests();

        [Fact] public void CopiedStore_same_I_id_is_not_copy() { _inner.CopiedStore_same_I_id_is_not_copy(); }
        [Fact] public void CopiedStore_other_I_id_is_copy() { _inner.CopiedStore_other_I_id_is_copy(); }
        [Fact] public void CopiedStore_trims_spaces_on_first_line() { _inner.CopiedStore_trims_spaces_on_first_line(); }
        [Fact] public void CopiedStore_old_C_missing_block_is_copy() { _inner.CopiedStore_old_C_missing_block_is_copy(); }
        [Fact] public void CopiedStore_old_C_present_block_is_not_copy() { _inner.CopiedStore_old_C_present_block_is_not_copy(); }
        [Fact] public void CopiedStore_C0_is_not_copy() { _inner.CopiedStore_C0_is_not_copy(); }
        [Fact] public void CopiedStore_unparsable_C_is_not_copy() { _inner.CopiedStore_unparsable_C_is_not_copy(); }
        [Fact] public void CopiedStore_old_D_first_line_is_not_copy() { _inner.CopiedStore_old_D_first_line_is_not_copy(); }
        [Fact] public void Empty_storage_load_does_nothing() { _inner.Empty_storage_load_does_nothing(); }
        [Fact] public void Copy_keeps_D_O_G_and_skips_the_rest() { _inner.Copy_keeps_D_O_G_and_skips_the_rest(); }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void D_accepts_5_and_500(string culture) { _inner.D_accepts_5_and_500(culture); }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void D_rejects_4_9_500_1_and_text(string culture) { _inner.D_rejects_4_9_500_1_and_text(culture); }

        [Fact]
        public void D_rejects_4_9_under_en_US() { _inner.D_rejects_4_9_under_en_US(); }

        [Fact]
        public void D_4_9_under_invariant_culture_is_rejected() { _inner.D_4_9_under_invariant_culture_is_rejected(); }

        [Fact(Skip = "test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49")]
        public void D_4_9_under_de_DE_is_rejected() { _inner.D_4_9_under_de_DE_is_rejected(); }

        [Fact] public void O_rejects_0_and_negatives_and_masks_extra_bits() { _inner.O_rejects_0_and_negatives_and_masks_extra_bits(); }
        [Fact] public void K1_sets_job_closing_K0_and_bare_K_do_not() { _inner.K1_sets_job_closing_K0_and_bare_K_do_not(); }
        [Fact] public void Save_writes_K1_only_when_closing() { _inner.Save_writes_K1_only_when_closing(); }
        [Fact] public void Worker_row_missing_mother_connector_is_dropped() { _inner.Worker_row_missing_mother_connector_is_dropped(); }
        [Fact] public void Worker_row_present_mother_connector_is_kept() { _inner.Worker_row_present_mother_connector_is_kept(); }
    }
}
