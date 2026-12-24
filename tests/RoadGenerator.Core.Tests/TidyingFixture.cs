using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>区間を選んで整えるテストの共通部分。</summary>
    public abstract class TidyingFixture : NetworkFixture
    {
        /// <summary>この道路だけでできた区間。</summary>
        protected RoadPath Whole(params int[] roads)
        {
            var selection = new RoadSelection();
            roads.ToList().ForEach(id => selection.ToggleRoad(Network, id));
            return Find(selection);
        }

        protected RoadPath Between(RoadPointId first, RoadPointId second)
        {
            var selection = new RoadSelection();
            selection.Toggle(Network, first);
            selection.Toggle(Network, second);
            return Find(selection);
        }

        private RoadPath Find(RoadSelection selection)
        {
            Assert.That(
                RoadPath.TryFind(new RoadIndex(Network, Types), selection, out RoadPath path),
                Is.EqualTo(EditError.None));
            return path;
        }
    }
}
