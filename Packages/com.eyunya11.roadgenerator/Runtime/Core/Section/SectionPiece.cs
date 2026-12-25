using System;

namespace RoadGenerator.Core
{
    /// <summary>道路のうち、断面の決め方が変わらない1区間。縁石の高さだけは、区間の中で変わることがある。</summary>
    internal sealed class SectionPiece
    {
        private const double Tolerance = 1e-9;

        private readonly RoadSection _section;
        private readonly SectionOptions _options;
        private readonly KerbDrops _left;
        private readonly KerbDrops _right;
        private readonly bool _isConstant;

        public SectionPiece(
            double start, double end, RoadSection section, SectionOptions options, KerbDrops left, KerbDrops right)
        {
            End = end;
            _section = section;
            _options = options;
            _left = left;
            _right = right;

            double middle = (start + end) / 2;
            double inset = (end - start) / 1000;
            _isConstant = IsLevel(left) && IsLevel(right);
            options.Left.IsKerbGone = IsGone(left);
            options.Right.IsKerbGone = IsGone(right);
            Middle = Build(middle);

            bool IsGone(KerbDrops drops) => IsLevel(drops) && drops.At(middle) >= 1 - Tolerance;

            bool IsLevel(KerbDrops drops) => Math.Abs(drops.At(start + inset) - drops.At(end - inset)) < Tolerance;
        }

        public double End { get; }

        public RoadSection Section => _section;

        /// <summary>区間の真ん中の断面。</summary>
        public SectionProfile Middle { get; }

        public SectionProfile At(double distance) => _isConstant ? Middle : Build(distance);

        private SectionProfile Build(double distance)
        {
            _options.Left.KerbDrop = _left.At(distance);
            _options.Right.KerbDrop = _right.At(distance);
            return new SectionProfile(SectionLayout.Build(_section, _options));
        }
    }
}
