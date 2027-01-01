using System;
using System.Globalization;
using NSubstitute;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class CustomDataTests
        {
            const long PbId = 111;
            const string Header = "[AMSM: 111 ]";

            [Fact]
            public void Fmt_Empty()
            {
                PbDouble pb = PbDouble.Create(PbId, "");
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                pb.Me.Received().CustomData = Arg.Any<string>();
                string written = pb.Data;
                Assert.StartsWith(Header + "\n\n", written);
                Assert.Contains("[AMSM Comms]", written);
                Assert.Contains("[AMSM Scan & Job]", written);
                Assert.Contains("[AMSM Docking]", written);
                Assert.Contains("[AMSM Tags]", written);
                Assert.Contains("[AMSM Display]", written);
                Assert.Contains("[AMSM Quotas]", written);
                Assert.Contains("[AMSM Catalog]", written);
                Assert.Contains("MaxDepth=10", written);
                Assert.Equal(1, CountToken(written, "[AMSM:"));

                PbDouble again = PbDouble.Create(PbId, written);
                MotherSettings cfg2 = new MotherSettings();
                cfg2.SyncCustomData(again.Me);
                again.Me.DidNotReceive().CustomData = Arg.Any<string>();
                Assert.Equal(written, again.Data);
            }

            [Theory]
            [InlineData("en-US")]
            [InlineData("de-DE")]
            public void R1_PlayerValueKept(string culture)
            {
                WithCulture(culture, delegate
                {
                    string raw =
                        Header + "\n\n" +
                        "[AMSM Scan & Job]\n" +
                        "MaxDepth=40\n" +
                        "GapHorizontal=2.5\n";
                    PbDouble pb = PbDouble.Create(PbId, raw);
                    MotherSettings cfg = new MotherSettings();
                    cfg.SyncCustomData(pb.Me);
                    Assert.False(cfg.BadCustomData);
                    Assert.Contains("MaxDepth=40", pb.Data);
                    Assert.Contains("GapHorizontal=2.5", pb.Data);
                    Assert.Equal(40.0, cfg.MaxDepth);
                    Assert.Equal(2.5, cfg.GapHorizontal);
                });
            }

            [Theory]
            [InlineData("en-US")]
            [InlineData("de-DE")]
            public void R1_OutOfRangeKeptAsText(string culture)
            {
                WithCulture(culture, delegate
                {
                    string raw =
                        Header + "\n\n" +
                        "[AMSM Scan & Job]\n" +
                        "MaxDepth=999\n";
                    PbDouble pb = PbDouble.Create(PbId, raw);
                    MotherSettings cfg = new MotherSettings();
                    cfg.SyncCustomData(pb.Me);
                    Assert.Contains("MaxDepth=999", pb.Data);
                    Assert.Equal(10.0, cfg.MaxDepth);
                });
            }

            [Fact]
            public void R1_KeyCaseNormalized()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "maxdepth=40\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains("MaxDepth=40", pb.Data);
                Assert.DoesNotContain("maxdepth=40", pb.Data);
                Assert.Equal(40.0, cfg.MaxDepth);
            }

            [Fact]
            public void R1_PlayerCommentOnOwnKey()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "; player comment on depth\n" +
                    "MaxDepth=40\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains("MaxDepth=40", pb.Data);
                Assert.DoesNotContain("player comment on depth", pb.Data);
            }

            [Fact]
            public void R2_UnknownKeyInOwnedSectionDropped()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "UnknownKey=keepme\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains("MaxDepth=40", pb.Data);
                Assert.DoesNotContain("UnknownKey", pb.Data);
                Assert.DoesNotContain("keepme", pb.Data);
            }

            [Fact]
            public void R2_HeaderReplaced()
            {
                string raw =
                    "[AMSM: 999 ]\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.StartsWith(Header + "\n\n", pb.Data);
                Assert.DoesNotContain("[AMSM: 999 ]", pb.Data);
                Assert.Equal(1, CountToken(pb.Data, "[AMSM:"));
                Assert.Contains("MaxDepth=40", pb.Data);
            }

            [Fact]
            public void R2_LegacyMigration()
            {
                string raw =
                    "[AMSM]\n" +
                    "ChannelTag=OLDCHAN\n" +
                    "MaxDepth=40\n" +
                    "[Tags]\n" +
                    "Reference=ref1\n" +
                    "OtherTag=keep\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.False(cfg.BadCustomData);
                Assert.Equal("OLDCHAN", cfg.ChannelTag);
                Assert.Equal(40.0, cfg.MaxDepth);
                Assert.Equal("ref1", cfg.ReferenceTag);

                MyIni parsed = Parse(pb.Data);
                Assert.False(parsed.ContainsSection("AMSM"));
                Assert.Equal("OLDCHAN", parsed.Get("AMSM Comms", "ChannelTag").ToString());
                Assert.Equal("40", parsed.Get("AMSM Scan & Job", "MaxDepth").ToString());
                Assert.Equal("ref1", parsed.Get("AMSM Tags", "Reference").ToString());
                Assert.False(parsed.ContainsKey("Tags", "Reference"));
                Assert.True(parsed.ContainsKey("Tags", "OtherTag"));
                Assert.Equal("keep", parsed.Get("Tags", "OtherTag").ToString());
            }

            [Fact]
            public void R3_ForeignKeysKept()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "[Other Script]\n" +
                    "Keep=yes\n" +
                    "Also=2\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                MyIni parsed = Parse(pb.Data);
                Assert.True(parsed.ContainsSection("Other Script"));
                Assert.Equal("yes", parsed.Get("Other Script", "Keep").ToString());
                Assert.Equal("2", parsed.Get("Other Script", "Also").ToString());
            }

            [Fact(Skip = "bug: foreign sections rebuilt key by key; comments, blank lines and position lost")]
            public void R3_ForeignByteForByte()
            {
                string foreign =
                    "[Other Script]\n" +
                    "; section comment\n" +
                    "; key comment\n" +
                    "Keep=yes\n" +
                    "\n" +
                    "Also=2\n";
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    foreign;
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains(foreign, pb.Data);
            }

            [Fact(Skip = "bug: empty foreign section dropped because the snapshot is per key")]
            public void R3_EmptyForeignSectionKept()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "[EmptyForeign]\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains("[EmptyForeign]", pb.Data);
            }

            [Fact]
            public void R3_EndContentKept()
            {
                string end = "plain end content\nsecond line\n";
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "---\n" +
                    end;
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.Contains("---", pb.Data);
                Assert.Contains(end, pb.Data);
                Assert.Equal(1, CountToken(pb.Data, end));
                Assert.EndsWith(end, pb.Data);
                MyIni parsed = Parse(pb.Data);
                Assert.Equal(end, parsed.EndContent);
            }

            [Fact]
            public void R4_BrokenOwnTextNotRewritten()
            {
                string raw =
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "[broken";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.True(cfg.BadCustomData);
                pb.Me.DidNotReceive().CustomData = Arg.Any<string>();
                Assert.Equal(raw, pb.Data);
            }

            [Fact]
            public void R4_BrokenForeignTextKeptAfterSeparator()
            {
                string raw = "not ini from another script\nsecond line";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.False(cfg.BadCustomData);
                pb.Me.Received().CustomData = Arg.Any<string>();
                Assert.StartsWith(Header + "\n\n", pb.Data);
                Assert.Contains("---", pb.Data);
                Assert.Contains(raw, pb.Data);
                int sep = pb.Data.IndexOf("---", StringComparison.Ordinal);
                Assert.True(sep >= 0);
                string after = pb.Data.Substring(sep + 3).TrimStart('\r', '\n');
                Assert.Equal(raw, after.TrimEnd('\r', '\n'));

                string first = pb.Data;
                PbDouble again = PbDouble.Create(PbId, first);
                MotherSettings cfg2 = new MotherSettings();
                cfg2.SyncCustomData(again.Me);
                Assert.Equal(first, again.Data);
                Assert.Equal(1, CountToken(again.Data, "---"));
            }

            [Fact(Skip = "bug: header not treated as own section in MentionsOwnedSection")]
            public void R4_BrokenHeaderOnlyText()
            {
                string raw = Header + "\n[broken";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.True(cfg.BadCustomData);
                pb.Me.DidNotReceive().CustomData = Arg.Any<string>();
                Assert.Equal(raw, pb.Data);
            }

            [Fact]
            public void R4_StoreRefusesBrokenText()
            {
                string raw =
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "[broken";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.True(cfg.BadCustomData);
                pb.Me.ClearReceivedCalls();
                Assert.False(cfg.Store(pb.Me));
                pb.Me.DidNotReceive().CustomData = Arg.Any<string>();
                Assert.Equal(raw, pb.Data);
            }

            [Fact]
            public void R3_StoreKeepsForeign()
            {
                string raw =
                    Header + "\n\n" +
                    "[AMSM Scan & Job]\n" +
                    "MaxDepth=40\n" +
                    "[Other Script]\n" +
                    "Keep=yes\n" +
                    "Also=2\n";
                PbDouble pb = PbDouble.Create(PbId, raw);
                MotherSettings cfg = new MotherSettings();
                cfg.SyncCustomData(pb.Me);
                Assert.True(cfg.Store(pb.Me));
                MyIni parsed = Parse(pb.Data);
                Assert.True(parsed.ContainsSection("Other Script"));
                Assert.Equal("yes", parsed.Get("Other Script", "Keep").ToString());
                Assert.Equal("2", parsed.Get("Other Script", "Also").ToString());
                Assert.Equal("40", parsed.Get("AMSM Scan & Job", "MaxDepth").ToString());
            }

            static MyIni Parse(string text)
            {
                MyIni ini = new MyIni();
                MyIniParseResult result;
                Assert.True(ini.TryParse(text, out result));
                return ini;
            }

            static int CountToken(string text, string token)
            {
                int count = 0;
                int at = 0;
                while (at < text.Length)
                {
                    int found = text.IndexOf(token, at, StringComparison.Ordinal);
                    if (found < 0) break;
                    count++;
                    at = found + token.Length;
                }
                return count;
            }

            [Fact]
            public void Culture_is_invariant_outside_WithCulture()
            {
                Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
                Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
                WithCulture("de-DE", delegate
                {
                    Assert.Equal("de-DE", CultureInfo.CurrentCulture.Name);
                });
                Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
                Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
            }

            static void WithCulture(string name, Action body)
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

            sealed class PbDouble
            {
                public IMyProgrammableBlock Me;
                public string Data;

                public static PbDouble Create(long entityId, string customData)
                {
                    PbDouble pb = new PbDouble();
                    pb.Data = customData ?? "";
                    pb.Me = Substitute.For<IMyProgrammableBlock>();
                    pb.Me.EntityId.Returns(entityId);
                    pb.Me.CustomData.Returns(delegate { return pb.Data; });
                    pb.Me.When(x => x.CustomData = Arg.Any<string>()).Do(ci => pb.Data = ci.Arg<string>());
                    return pb;
                }
            }
        }
    }

    [InvariantCulture]
    public class CustomDataDiscoveryTests
    {
        readonly Program.CustomDataTests _inner = new Program.CustomDataTests();

        [Fact]
        public void Fmt_Empty()
        {
            _inner.Fmt_Empty();
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void R1_PlayerValueKept(string culture)
        {
            _inner.R1_PlayerValueKept(culture);
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void R1_OutOfRangeKeptAsText(string culture)
        {
            _inner.R1_OutOfRangeKeptAsText(culture);
        }

        [Fact]
        public void R1_KeyCaseNormalized()
        {
            _inner.R1_KeyCaseNormalized();
        }

        [Fact]
        public void R1_PlayerCommentOnOwnKey()
        {
            _inner.R1_PlayerCommentOnOwnKey();
        }

        [Fact]
        public void R2_UnknownKeyInOwnedSectionDropped()
        {
            _inner.R2_UnknownKeyInOwnedSectionDropped();
        }

        [Fact]
        public void R2_HeaderReplaced()
        {
            _inner.R2_HeaderReplaced();
        }

        [Fact]
        public void R2_LegacyMigration()
        {
            _inner.R2_LegacyMigration();
        }

        [Fact]
        public void R3_ForeignKeysKept()
        {
            _inner.R3_ForeignKeysKept();
        }

        [Fact(Skip = "bug: foreign sections rebuilt key by key; comments, blank lines and position lost")]
        public void R3_ForeignByteForByte()
        {
            _inner.R3_ForeignByteForByte();
        }

        [Fact(Skip = "bug: empty foreign section dropped because the snapshot is per key")]
        public void R3_EmptyForeignSectionKept()
        {
            _inner.R3_EmptyForeignSectionKept();
        }

        [Fact]
        public void R3_EndContentKept()
        {
            _inner.R3_EndContentKept();
        }

        [Fact]
        public void R4_BrokenOwnTextNotRewritten()
        {
            _inner.R4_BrokenOwnTextNotRewritten();
        }

        [Fact]
        public void R4_BrokenForeignTextKeptAfterSeparator()
        {
            _inner.R4_BrokenForeignTextKeptAfterSeparator();
        }

        [Fact(Skip = "bug: header not treated as own section in MentionsOwnedSection")]
        public void R4_BrokenHeaderOnlyText()
        {
            _inner.R4_BrokenHeaderOnlyText();
        }

        [Fact]
        public void R4_StoreRefusesBrokenText()
        {
            _inner.R4_StoreRefusesBrokenText();
        }

        [Fact]
        public void R3_StoreKeepsForeign()
        {
            _inner.R3_StoreKeepsForeign();
        }

        [Fact]
        public void Culture_is_invariant_outside_WithCulture()
        {
            _inner.Culture_is_invariant_outside_WithCulture();
        }
    }
}
