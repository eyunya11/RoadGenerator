using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>つかんで動かす操作。離すまでは、仮の表示だけを変える。</summary>
    internal interface IGrabber
    {
        bool IsGrabbing { get; }

        /// <summary>離したときのできあがり。まだ動いていなければ null。</summary>
        EditPreview Preview { get; }

        /// <summary>動かす先を決める。このあと <see cref="Refresh"/> を呼ぶまで、できあがりは変わらない。</summary>
        /// <param name="isFree">吸い付きと、数字の丸めを止めるか。</param>
        /// <param name="isSlow">ゆっくり動かすか。吸い付きと丸めも止める。</param>
        void Move(Vector2 mouse, bool isFree, bool isSlow);

        /// <summary>マウスを動かさずに、Shiftか Ctrlだけが変わったとき。</summary>
        void Move(bool isFree, bool isSlow);

        /// <summary>できあがりを作り直して見せる。</summary>
        void Refresh();

        /// <summary>離す。見えているとおりに道路網を変える。</summary>
        void Drop();

        /// <summary>つかむ前に戻す。</summary>
        void Cancel();
    }
}
