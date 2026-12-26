using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の柱、灯器、押しボタンの置き場所を決める。</summary>
    internal sealed class SignalPlacer
    {
        private const double PostDistance = JunctionObjects.PostDistance;

        /// <summary>横断歩道の外側の端から、柱の中心までの長さ（m）。</summary>
        private const double CrosswalkDistance = 0.3;

        /// <summary>車用を付ける向かいの口を探す、左右の角度。</summary>
        private const double WidestView = 60 * Math.PI / 180;

        /// <summary>柱どうしがこれより近ければ、1本にまとめる（m）。</summary>
        private const double SamePost = 1;

        /// <summary>進む向きと縁が向かい合っているとみなす、角度の余弦。</summary>
        private const double Crossing = 0.5;

        /// <summary>自動のとき、何か所に1か所を古い型にするか。</summary>
        private const int OldOneIn = 5;

        /// <summary><see cref="Scrambler.Choose"/> の、使い道の番号。</summary>
        private const uint AgePurpose = 3;

        private readonly IReadOnlyList<JunctionArm> _mouths;
        private readonly JunctionOutline _outline;
        private readonly JunctionParts _parts;
        private readonly JunctionGround _ground;
        private readonly SignalStyle _style;
        private readonly bool _isOld;

        // 口ごとの、入ってくる車から見て左と右の柱。
        private readonly SignalPost[] _left;
        private readonly SignalPost[] _right;
        private readonly List<SignalPost> _others = new List<SignalPost>();

        private SignalPlacer(Junction junction, MeshQuality quality, SignalAge ages)
        {
            _outline = junction.Outline;
            _mouths = _outline.Mouths;
            _parts = new JunctionParts(junction, quality);
            _ground = JunctionGround.OfWalks(_parts);
            _style = junction.Signal.Style;
            _isOld = IsOld(junction.Id, junction.Signal.Age == SignalAge.Auto ? ages : junction.Signal.Age);
            _left = _mouths.Select(mouth => PostBeside(mouth, true)).ToArray();
            _right = _mouths.Select(mouth => PostBeside(mouth, false)).ToArray();
        }

        /// <param name="ages">交差点で決めていないときの、灯器の新旧。</param>
        public static IReadOnlyList<JunctionObject> Place(Junction junction, MeshQuality quality, SignalAge ages) =>
            new SignalPlacer(junction, quality, ages).Place();

        /// <summary>押しボタン式の横断歩道。</summary>
        public static IReadOnlyList<JunctionObject> PlaceAt(
            PlacedCrosswalk crosswalk, RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges,
            MeshQuality quality, SignalAge ages)
        {
            var extras = new RoadExtras(
                Array.Empty<RoadGap>(), Array.Empty<RoadMark>(), Array.Empty<RoadMark>(), new[] { crosswalk },
                Array.Empty<(double Start, double End)>());
            var plan = new SectionPlan(type, ranges, quality, shape.Length, extras);
            SectionPiece middle = plan.PieceAt((crosswalk.Start + crosswalk.End) / 2);
            bool isOld = IsOld(crosswalk.Id, ages);

            // 始点から終点へ進む車は、終点側の左の柱を見る。反対向きの車は、始点側の右の柱を見る。
            SignalPost far = CreatePost(crosswalk.End + CrosswalkDistance, 1);
            SignalPost near = CreatePost(crosswalk.Start - CrosswalkDistance, -1);
            AddCar(far, crosswalk.ClearStart + MarkSizes.StopLine, true);
            AddCar(near, crosswalk.ClearEnd - MarkSizes.StopLine, false);
            far.AddWalk(near.Position.Plan, 0, isOld);
            near.AddWalk(far.Position.Plan, 0, isOld);
            far.AddButton(shape.PointAt(crosswalk.End).Direction * -1);
            near.AddButton(shape.PointAt(crosswalk.Start).Direction);
            return far.Create().Concat(near.Create()).ToArray();

            SignalPost CreatePost(double distance, int side)
            {
                SectionPiece piece = plan.PieceAt(distance);
                double offset = side * (piece.Middle.Layout.CarriagewayHalf + PostDistance);
                RoadPoint point = shape.PointAt(distance);
                double height = SectionLayout.HeightOn(plan.ProfileAt(piece, distance).Strips, offset);
                return new SignalPost(new Vec3(
                    point.Position.Plan + point.Direction.Left() * offset, point.Position.Y + height));
            }

            void AddCar(SignalPost post, double stopLine, bool isForward)
            {
                IReadOnlyList<(double Left, double Right)> lanes = MouthSection.FindLanes(
                    middle.Section.Bands, middle.Middle.Layout, isForward);
                if (lanes.Count > 0)
                {
                    RoadPoint point = shape.PointAt(stopLine);
                    post.AddCar(
                        point.Position.Plan + point.Direction.Left() * MiddleOf(lanes), 0, SignalStyle.Horizontal,
                        isOld);
                }
            }
        }

        internal static bool IsOld(int id, SignalAge age) => age == SignalAge.Old
            || (age == SignalAge.Auto && Scrambler.Choose(id, AgePurpose, OldOneIn) == 0);

        /// <summary>左から順に並ぶ車線の、全体の真ん中。</summary>
        private static double MiddleOf(IReadOnlyList<(double Left, double Right)> lanes) =>
            (lanes[0].Left + lanes[lanes.Count - 1].Right) / 2;

        private IReadOnlyList<JunctionObject> Place()
        {
            for (int i = 0; i < _mouths.Count; i++)
            {
                MouthLayout layout = LayoutOf(i);
                if (layout.Equipment.HasCrosswalk)
                {
                    _left[i].AddWalk(_right[i].Position.Plan, i, _isOld);
                    _right[i].AddWalk(_left[i].Position.Plan, i, _isOld);
                }
            }

            for (int i = 0; i < _mouths.Count; i++)
            {
                MouthLayout layout = LayoutOf(i);
                if (layout.EntryLanes.Count > 0)
                {
                    RoadPoint point = _mouths[i].Road.Shape.PointAt(layout.StopLineStart);
                    Vec2 stop = point.Position.Plan + point.Direction.Left() * MiddleOf(layout.EntryLanes);
                    FindPostFor(i).AddCar(stop, i, _style, _isOld);
                }
            }

            return _left.Zip(_right, (left, right) => new[] { left, right }).SelectMany(pair => pair)
                .Concat(_others).SelectMany(post => post.Create()).ToArray();
        }

        private MouthLayout LayoutOf(int mouth) => _outline.Equipment.LayoutOf(_mouths[mouth]);

        /// <summary>口から入る車が見る、車用を付ける柱。</summary>
        private SignalPost FindPostFor(int mouth)
        {
            int ahead = Enumerable.Range(0, _mouths.Count)
                .Where(other => other != mouth && MouthGroups.OffStraight(_mouths[mouth], _mouths[other]) <= WidestView)
                .OrderBy(other => MouthGroups.OffStraight(_mouths[mouth], _mouths[other]))
                .DefaultIfEmpty(-1).First();

            // 出ていく車の左は、入ってくる車の右。
            return ahead >= 0 ? _right[ahead] : FindAcross(mouth) ?? _left[mouth];
        }

        /// <summary>入る車線の左端を前へ延ばし、向こう側の縁と交わる所の柱。交わらなければ null。</summary>
        private SignalPost FindAcross(int mouth)
        {
            JunctionArm arm = _mouths[mouth];
            MouthLayout layout = LayoutOf(mouth);
            RoadPoint point = arm.Road.Shape.PointAt(layout.StopLineStart);
            Vec2 direction = point.Direction * -arm.Sign;
            double left = arm.Sign < 0
                ? layout.EntryLanes[0].Left : layout.EntryLanes[layout.EntryLanes.Count - 1].Right;
            Vec2 start = point.Position.Plan + point.Direction.Left() * left - _parts.Origin.Plan;
            double nearest = double.PositiveInfinity;
            Vec3 found = default;
            foreach (JunctionEdge edge in _parts.Edges)
            {
                Vec3[] points = edge.Points.ToArray();
                for (int i = 0; i + 1 < points.Length; i++)
                {
                    Vec2 line = (points[i + 1] - points[i]).Plan;
                    Vec2 outward = line.Left().Normalized();
                    double cross = Vec2.Cross(direction, line);
                    if (line.Length <= 0 || Vec2.Dot(outward, direction) < Crossing)
                    {
                        continue;
                    }

                    double along = Vec2.Cross(points[i].Plan - start, line) / cross;
                    double place = Vec2.Cross(points[i].Plan - start, direction) / cross;
                    if (along > 0 && along < nearest && place >= 0 && place <= 1)
                    {
                        nearest = along;
                        found = points[i] + (points[i + 1] - points[i]) * place + new Vec3(outward * PostDistance, 0);
                    }
                }
            }

            if (double.IsPositiveInfinity(nearest))
            {
                return null;
            }

            Vec3 position = ToGround(found);
            SignalPost post = PostsInUse().FirstOrDefault(other => (other.Position - position).Length < SamePost);
            if (post == null)
            {
                post = new SignalPost(position);
                _others.Add(post);
            }

            return post;

            IEnumerable<SignalPost> PostsInUse() => Enumerable.Range(0, _mouths.Count)
                .Where(i => LayoutOf(i).Equipment.HasCrosswalk).SelectMany(i => new[] { _left[i], _right[i] })
                .Concat(_others);
        }

        /// <summary>口の横断歩道のすぐ外に立つ柱。横断歩道がなければ、口の位置。</summary>
        private SignalPost PostBeside(JunctionArm mouth, bool isLeft)
        {
            // 入ってくる車の左の縁は、口から始まる。右の縁は、口で終わる。
            int side = Enumerable.Range(0, _outline.Sides.Count).First(
                i => (isLeft ? _outline.Sides[i].Start : _outline.Sides[i].End) == mouth);
            RoadFrame[] frames = _parts.Edges[side].Frames.ToArray();
            if (!isLeft)
            {
                Array.Reverse(frames);
            }

            RoadFrame frame = frames[0];
            (Vec3 position, Vec2 direction) = (frame.Position, frame.Direction);
            MouthLayout layout = _outline.Equipment.LayoutOf(mouth);
            if (layout.Equipment.HasCrosswalk)
            {
                JunctionStretch stretch = _parts.StretchOf(mouth);
                double before = BeyondOf(frames[0].Position);
                for (int i = 1; i < frames.Length && before > 0; i++)
                {
                    double after = BeyondOf(frames[i].Position);
                    if (after <= 0)
                    {
                        double t = before / (before - after);
                        position = frames[i - 1].Position + (frames[i].Position - frames[i - 1].Position) * t;
                        direction = frames[i - 1].Direction
                            + (frames[i].Direction - frames[i - 1].Direction) * t;
                    }

                    before = after;
                }

                // 柱を立てる所より、どれだけ外にあるか。
                double BeyondOf(Vec3 place)
                {
                    (double distance, double left) = stretch.Locate(place.Plan);
                    return (distance - layout.CrosswalkStartAt(left)) * layout.Sign - layout.CrosswalkWidth
                        - CrosswalkDistance;
                }
            }

            return new SignalPost(ToGround(position + new Vec3(direction.Left().Normalized() * PostDistance, 0)));
        }

        /// <summary>歩道の高さに合わせ、道路網から見た位置にする。</summary>
        /// <param name="place">交差点の位置から測った位置。</param>
        private Vec3 ToGround(Vec3 place) => _ground.Find(place + _parts.Origin) ?? place + _parts.Origin;
    }
}
