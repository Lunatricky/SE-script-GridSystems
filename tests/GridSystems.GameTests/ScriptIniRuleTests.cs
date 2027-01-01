using System;
using System.Globalization;
using IngameScript;
using VRage.Game.ModAPI.Ingame.Utilities;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class ScriptIniRuleTests
    {
        const long PbId = 111;
        const string Header = "[Test: 111 ]";

        [Fact]
        public void Fmt_UnchangedReturnsNull()
        {
            ScriptIni first = new ScriptIni("Test");
            first.Begin("");
            first.Str("Main", "Name", "alpha", null);
            first.Num("Main", "Speed", 2.5, 1.0, 10.0, null);
            first.Flag("Main", "On", true, null);
            string written = first.End(PbId, "");
            Assert.NotNull(written);
            Assert.StartsWith(Header + "\n\n", written);

            ScriptIni second = new ScriptIni("Test");
            second.Begin(written);
            second.Str("Main", "Name", "alpha", null);
            second.Num("Main", "Speed", 2.5, 1.0, 10.0, null);
            second.Flag("Main", "On", true, null);
            Assert.Null(second.End(PbId, written));
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void R1_StrKeepsPlayerString(string culture)
        {
            WithCulture(culture, delegate
            {
                string raw =
                    Header + "\n\n" +
                    "[Test Main]\n" +
                    "Name=player-name\n";
                ScriptIni ini = new ScriptIni("Test");
                ini.Begin(raw);
                string value = ini.Str("Main", "Name", "alpha", null);
                Assert.Equal("player-name", value);
                string written = ini.End(PbId, raw);
                if (written == null) written = raw;
                Assert.Contains("Name=player-name", written);
            });
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        public void R1_NumClampsAndRewritesText(string culture)
        {
            WithCulture(culture, delegate
            {
                string raw =
                    Header + "\n\n" +
                    "[Test Main]\n" +
                    "Speed=99\n";
                ScriptIni ini = new ScriptIni("Test");
                ini.Begin(raw);
                double value = ini.Num("Main", "Speed", 2.5, 1.0, 10.0, null);
                Assert.Equal(10.0, value);
                string written = ini.End(PbId, raw);
                Assert.NotNull(written);
                // Today's Num clamps, then writes v.ToString(), so the out-of-range text is rewritten.
                Assert.DoesNotContain("Speed=99", written);
                Assert.Contains("Speed=10", written);
                Assert.Equal("10", Parse(written).Get("Test Main", "Speed").ToString());
            });
        }

        [Fact]
        public void R2_OnlyOwnedSectionsRewritten()
        {
            string raw =
                Header + "\n\n" +
                "[Test Main]\n" +
                "Name=player-name\n" +
                "Unknown=drop-me\n" +
                "[Other Script]\n" +
                "Keep=yes\n";
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            Assert.NotNull(written);
            Assert.Contains("[Test Main]", written);
            Assert.Contains("Name=player-name", written);
            Assert.DoesNotContain("Unknown=drop-me", written);
            MyIni parsed = Parse(written);
            Assert.True(parsed.ContainsSection("Other Script"));
            Assert.Equal("yes", parsed.Get("Other Script", "Keep").ToString());
        }

        [Fact]
        public void R3_ForeignKeysKept()
        {
            string raw =
                Header + "\n\n" +
                "[Test Main]\n" +
                "Name=player-name\n" +
                "[Other Script]\n" +
                "Keep=yes\n" +
                "Also=2\n";
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            Assert.NotNull(written);
            MyIni parsed = Parse(written);
            Assert.Equal("yes", parsed.Get("Other Script", "Keep").ToString());
            Assert.Equal("2", parsed.Get("Other Script", "Also").ToString());
        }

        [Fact]
        public void R3_EmptyForeignSectionKept()
        {
            string raw =
                Header + "\n\n" +
                "[Test Main]\n" +
                "Name=player-name\n" +
                "[EmptyForeign]\n";
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            Assert.NotNull(written);
            Assert.Contains("[EmptyForeign]", written);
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
                "[Test Main]\n" +
                "Name=player-name\n" +
                foreign;
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            Assert.NotNull(written);
            Assert.Contains(foreign, written);
        }

        [Fact]
        public void R3_EndContentKept()
        {
            string end = "plain end content\nsecond line\n";
            string raw =
                Header + "\n\n" +
                "[Test Main]\n" +
                "Name=player-name\n" +
                "---\n" +
                end;
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            if (written == null) written = raw;
            Assert.Contains(end, written);
            Assert.Equal(1, CountToken(written, end));
            Assert.EndsWith(end, written);
            MyIni parsed = Parse(written);
            Assert.Equal(end, parsed.EndContent);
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

        [Fact]
        public void Invariant_culture_parses_and_formats_dot_decimal()
        {
            double value;
            Assert.True(double.TryParse("4.9", out value));
            Assert.Equal(4.9, value);
            Assert.Equal("4.9", value.ToString());
        }

        [Fact]
        public void R4_BrokenOwnTextNotRewritten()
        {
            string raw = "[Test Main]\nName=player-name\n[broken";
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            Assert.True(ini.Bad);
            Assert.Null(ini.End(PbId, raw));
        }

        [Fact]
        public void R4_BrokenForeignTextKeptAfterSeparator()
        {
            string raw = "not ini from another script\nsecond line";
            ScriptIni ini = new ScriptIni("Test");
            ini.Begin(raw);
            Assert.False(ini.Bad);
            ini.Str("Main", "Name", "alpha", null);
            string written = ini.End(PbId, raw);
            Assert.NotNull(written);
            Assert.Contains("---", written);
            Assert.Contains(raw, written);

            ScriptIni again = new ScriptIni("Test");
            again.Begin(written);
            again.Str("Main", "Name", "alpha", null);
            string second = again.End(PbId, written);
            if (second == null) second = written;
            Assert.Equal(1, CountToken(second, "---"));
            Assert.Contains(raw, second);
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
    }
}
