using System;
using VRage.Game.ModAPI.Ingame.Utilities;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class MyIniTests
    {
        [Fact]
        public void TryParse_get_set_tostring_keeps_other_section_and_end_content()
        {
            string text =
                "; keep this comment\n" +
                "[First]\n" +
                "Key=one\n" +
                "\n" +
                "[Second]\n" +
                "Keep=yes\n" +
                "---\n" +
                "end content\n";

            MyIni ini = new MyIni();
            MyIniParseResult result;
            Assert.True(ini.TryParse(text, out result));
            Assert.Equal("one", ini.Get("First", "Key").ToString());

            ini.Set("First", "Key", "two");
            string output = ini.ToString();

            Assert.Contains("[Second]", output);
            Assert.Contains("Keep=yes", output);
            Assert.Contains("end content", output);
            Assert.Contains("Key=two", output);
        }

        [Fact]
        public void TryParse_returns_false_for_unclosed_section()
        {
            MyIni ini = new MyIni();
            MyIniParseResult result;
            Assert.False(ini.TryParse("[section", out result));
        }
    }
}
