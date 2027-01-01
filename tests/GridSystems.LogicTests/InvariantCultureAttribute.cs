using System.Globalization;
using System.Reflection;
using Xunit.Sdk;

namespace GridSystems.LogicTests
{
    // D-36: every test runs under the invariant culture unless it opts into WithCulture.
    public sealed class InvariantCultureAttribute : BeforeAfterTestAttribute
    {
        CultureInfo _culture;
        CultureInfo _uiCulture;

        public override void Before(MethodInfo methodUnderTest)
        {
            _culture = CultureInfo.CurrentCulture;
            _uiCulture = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        }

        public override void After(MethodInfo methodUnderTest)
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
        }
    }
}
