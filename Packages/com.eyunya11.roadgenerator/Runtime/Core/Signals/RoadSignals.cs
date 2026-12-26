using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 道路網1つ分の信号。色を読み、固定し、押しボタンを押す。口の番号は <see cref="Junction.Mouths"/> の順。
    /// </summary>
    public sealed class RoadSignals
    {
        private const double FullDay = 86400;
        private const double Noon = FullDay / 2;

        /// <summary>これより小さく戻った時刻は、計算の誤差とみなす（秒）。</summary>
        private const double Jitter = 0.001;

        private readonly Dictionary<int, Hold> _holds = new Dictionary<int, Hold>();
        private readonly Dictionary<int, PushButtonCycle> _pressed = new Dictionary<int, PushButtonCycle>();

        // 初めて読まれたときに計算して、道路が変わるまで覚えておく。
        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private int[] _junctionIds;
        private Dictionary<int, double> _buttons;

        private RoadIndex _index;
        private bool _hasTime;

        public RoadSignals(RoadIndex index)
        {
            _index = index;
        }

        /// <summary>今の時刻。0時からの秒数。</summary>
        public double Seconds { get; private set; } = Noon;

        /// <summary>信号のある交差点の番号。</summary>
        public IReadOnlyCollection<int> JunctionIds => _junctionIds ??= _index.Network.Roads
            .SelectMany(road => _index.JunctionsOf(road.Id)).Where(junction => SignalPlan.Create(junction) != null)
            .Select(junction => junction.Id).Distinct().OrderBy(id => id).ToArray();

        /// <summary>押しボタン式の信号のある、道路の途中の横断歩道の番号。</summary>
        public IReadOnlyCollection<int> ButtonIds => Buttons.Keys;

        /// <summary>押しボタンのある横断歩道の、番号と長さ。</summary>
        private Dictionary<int, double> Buttons => _buttons ??= FindButtons();

        /// <summary>道路を編集したあとに呼ぶ。固定と、押しボタンの動きの途中は残す。</summary>
        public void Refresh(RoadIndex index)
        {
            _index = index;
            _entries.Clear();
            _junctionIds = null;
            _buttons = null;
            KeyValuePair<int, Hold>[] holds = _holds.OrderBy(item => item.Key).ToArray();
            _holds.Clear();
            foreach (KeyValuePair<int, Hold> item in holds)
            {
                // まとまった交差点では、番号が変わる。
                Entry entry = Find(item.Key);
                if (entry != null && (item.Value.IsAllRed || entry.SecondOf(item.Value) != null))
                {
                    _holds[entry.Junction.Id] = item.Value;
                }
            }

            foreach (int id in _pressed.Keys.ToArray())
            {
                if (Buttons.TryGetValue(id, out double length))
                {
                    _pressed[id] = _pressed[id].WithLength(length);
                }
                else
                {
                    _pressed.Remove(id);
                }
            }
        }

        /// <summary>時刻を決める。一度呼ぶと、あとは渡された時刻だけで動く。</summary>
        /// <param name="seconds">0時からの秒数。</param>
        public void SetTimeOfDay(double seconds)
        {
            if (!Vec3.IsNumber(seconds))
            {
                return;
            }

            // 0時をまたいでも続くように、半日以内の近いほうの差に直す。
            double passed = Math.IEEERemainder(seconds - Seconds, FullDay);
            _hasTime = true;
            Seconds = seconds;
            if (passed < -Jitter)
            {
                _pressed.Clear();
            }
            else
            {
                AdvanceButtons(Math.Max(0, passed));
            }
        }

        /// <summary>時刻を渡さないときに、昼の12時から時刻を進める。渡したあとは、何もしない。</summary>
        public void Advance(double seconds)
        {
            if (!_hasTime && Vec3.IsNumber(seconds) && seconds > 0)
            {
                Seconds += seconds;
                AdvanceButtons(seconds);
            }
        }

        /// <summary>車用の信号の色。</summary>
        /// <returns>信号でない交差点と、入る車線のない口では <see cref="SignalLight.Off"/>。</returns>
        public SignalLight CarAt(int junctionId, int mouth) => LightAt(
            junctionId, (entry, second) => entry.Plan.CarAt(mouth, second),
            entry => entry.Day.CarAt(mouth, Seconds, _hasTime));

        /// <summary>歩行者用の信号の色。</summary>
        /// <returns>信号でない交差点と、横断歩道のない口では <see cref="SignalLight.Off"/>。</returns>
        public SignalLight WalkAt(int junctionId, int mouth) => LightAt(
            junctionId, (entry, second) => entry.Plan.WalkAt(mouth, second),
            entry => entry.Day.WalkAt(mouth, Seconds, _hasTime));

        /// <summary>その口と、一緒に青になる口だけを青にして、ほかを赤にしたまま止める。</summary>
        /// <returns>できたか。入る車線のない口ではできない。</returns>
        public bool HoldGreen(int junctionId, int mouth)
        {
            Entry entry = Find(junctionId);
            if (entry == null || !entry.Plan.Phases.Any(phase => phase.Mouths.Contains(mouth)))
            {
                return false;
            }

            JunctionMouth held = entry.Junction.Mouths[mouth];
            _holds[entry.Junction.Id] = new Hold(held.RoadId, held.LeavesForward);
            return true;
        }

        /// <summary>車も歩行者も、すべて赤にしたまま止める。</summary>
        /// <returns>できたか。</returns>
        public bool HoldRed(int junctionId)
        {
            Entry entry = Find(junctionId);
            if (entry != null)
            {
                _holds[entry.Junction.Id] = new Hold(0, false);
            }

            return entry != null;
        }

        /// <summary>固定をやめ、時刻どおりの色に戻す。</summary>
        public void Release(int junctionId) => _holds.Remove(Find(junctionId)?.Junction.Id ?? junctionId);

        /// <summary>押しボタン式の横断歩道の、車用の信号の色。</summary>
        /// <param name="crosswalkId">道路の途中の横断歩道の番号。</param>
        public SignalLight CarAtCrosswalk(int crosswalkId) =>
            !Buttons.ContainsKey(crosswalkId) ? SignalLight.Off
                : _pressed.TryGetValue(crosswalkId, out PushButtonCycle cycle) ? cycle.Car
                : SignalLight.Green;

        /// <summary>押しボタン式の横断歩道の、歩行者用の信号の色。</summary>
        public SignalLight WalkAtCrosswalk(int crosswalkId) =>
            !Buttons.ContainsKey(crosswalkId) ? SignalLight.Off
                : _pressed.TryGetValue(crosswalkId, out PushButtonCycle cycle) ? cycle.Walk
                : SignalLight.Red;

        /// <summary>押しボタンを押す。</summary>
        /// <returns>受け付けたか。</returns>
        public bool Press(int crosswalkId)
        {
            if (!Buttons.TryGetValue(crosswalkId, out double length))
            {
                return false;
            }

            if (!_pressed.TryGetValue(crosswalkId, out PushButtonCycle cycle))
            {
                _pressed[crosswalkId] = cycle = new PushButtonCycle(length);
            }

            return cycle.Press();
        }

        /// <summary>点滅も考えて、灯りがついているか。0.5秒つき、0.5秒消える。</summary>
        /// <param name="seconds">今の時刻。<see cref="Seconds"/> を渡す。</param>
        public static bool IsLit(SignalLight light, double seconds) =>
            light switch
            {
                SignalLight.Off => false,
                SignalLight.Green or SignalLight.Yellow or SignalLight.Red => true,
                _ => seconds - Math.Floor(seconds) < 0.5,
            };

        private SignalLight LightAt(
            int junctionId, Func<Entry, double, SignalLight> held, Func<Entry, SignalLight> automatic)
        {
            Entry entry = Find(junctionId);
            if (entry == null)
            {
                return SignalLight.Off;
            }

            // 1周を越えた秒数では、すべて赤になる。
            return _holds.TryGetValue(entry.Junction.Id, out Hold hold)
                ? held(entry, entry.SecondOf(hold) ?? double.PositiveInfinity)
                : automatic(entry);
        }

        private void AdvanceButtons(double seconds)
        {
            foreach (PushButtonCycle cycle in _pressed.Values)
            {
                cycle.Advance(seconds);
            }
        }

        /// <returns>信号のある交差点でなければ null。</returns>
        private Entry Find(int junctionId)
        {
            if (!_entries.TryGetValue(junctionId, out Entry entry))
            {
                Junction junction = _index.JunctionAt(junctionId);
                SignalPlan plan = junction == null ? null : SignalPlan.Create(junction);
                entry = plan == null
                    ? null
                    : new Entry(junction, plan, new SignalDay(plan, junction, SignalNeighbors.OffsetOf(_index, junction)));
                _entries[junctionId] = entry;
            }

            return entry;
        }

        private Dictionary<int, double> FindButtons()
        {
            var buttons = new Dictionary<int, double>();
            foreach (int roadId in _index.Network.Crosswalks.Where(crosswalk => crosswalk.HasButton)
                .Select(crosswalk => crosswalk.RoadId).Distinct())
            {
                JunctionRoad road = _index.JunctionCache.FindRoad(roadId);
                if (road == null)
                {
                    continue;
                }

                foreach (PlacedCrosswalk placed in PlacedCrosswalk.FindOn(
                    _index.Network, road, _index.GapsOf(roadId).ToArray()))
                {
                    if (placed.IsVisible && _index.Network.FindCrosswalk(placed.Id).HasButton)
                    {
                        buttons[placed.Id] = 2 * road.Half;
                    }
                }
            }

            return buttons;
        }

        private sealed class Entry
        {
            public Entry(Junction junction, SignalPlan plan, SignalDay day)
            {
                Junction = junction;
                Plan = plan;
                Day = day;
            }

            public Junction Junction { get; }

            public SignalPlan Plan { get; }

            public SignalDay Day { get; }

            /// <summary>固定した口が青になる、1周の中の秒数。</summary>
            /// <returns>すべて赤か、口がなくなっていれば null。</returns>
            public double? SecondOf(Hold hold)
            {
                for (int i = 0; i < Junction.Mouths.Count; i++)
                {
                    JunctionMouth mouth = Junction.Mouths[i];
                    if (mouth.RoadId == hold.RoadId && mouth.LeavesForward == hold.LeavesForward)
                    {
                        return Plan.StartOf(i);
                    }
                }

                return null;
            }
        }

        /// <summary>固定した口。編集で番号が変わっても分かるように、道路と向きで表す。</summary>
        private readonly struct Hold
        {
            /// <param name="roadId">すべて赤なら0。</param>
            public Hold(int roadId, bool leavesForward)
            {
                RoadId = roadId;
                LeavesForward = leavesForward;
            }

            public int RoadId { get; }

            public bool LeavesForward { get; }

            public bool IsAllRed => RoadId == 0;
        }
    }
}
