using System.Globalization;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class CultureTests
    {
        [Fact]
        public void Culture_is_invariant_outside_WithCulture()
        {
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
        }
    }
}
