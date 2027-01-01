using System;
using VRageMath;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class Vector3DTests
    {
        [Fact]
        public void Dot_length_and_normalize_match_fixed_values()
        {
            Vector3D a = new Vector3D(3.0, 4.0, 0.0);
            Vector3D b = new Vector3D(1.0, 0.0, 0.0);

            Assert.Equal(3.0, Vector3D.Dot(a, b), 9);
            Assert.Equal(5.0, a.Length(), 9);

            Vector3D n = a;
            n.Normalize();
            Assert.Equal(0.6, n.X, 9);
            Assert.Equal(0.8, n.Y, 9);
            Assert.Equal(0.0, n.Z, 9);
            Assert.Equal(1.0, n.Length(), 9);
        }
    }
}
