using NUnit.Framework;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class CoreReferenceTests
    {
        [Test]
        public void Core_IsCompiledAsItsOwnAssembly()
        {
            Assert.That(CoreProbe.AssemblyName, Is.EqualTo("RoadGenerator.Core"));
        }
    }
}
