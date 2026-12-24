using NUnit.Framework;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class CoreReferenceTests
    {
        [Test]
        public void Core_IsCompiledAsItsOwnAssembly()
        {
            Assert.That(typeof(Vec3).Assembly.GetName().Name, Is.EqualTo("RoadGenerator.Core"));
        }
    }
}
