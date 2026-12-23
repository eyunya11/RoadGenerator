using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class CoreProbeTests
    {
        [Test]
        public void AssemblyName_IsCore()
        {
            Assert.That(CoreProbe.AssemblyName, Is.EqualTo("RoadGenerator.Core"));
        }
    }
}
