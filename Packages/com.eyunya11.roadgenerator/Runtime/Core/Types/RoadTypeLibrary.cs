using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の種類の一覧。</summary>
    public sealed class RoadTypeLibrary : IRoadTypeSource
    {
        private readonly IReadOnlyList<RoadType> _types;

        public RoadTypeLibrary(IReadOnlyList<RoadType> types)
        {
            _types = types;
        }

        public RoadType Find(string id) => _types.FirstOrDefault(type => type.Id == id);
    }
}
