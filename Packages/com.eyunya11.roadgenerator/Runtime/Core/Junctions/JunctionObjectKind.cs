namespace RoadGenerator.Core
{
    /// <summary>交差点と、押しボタン式の横断歩道に置く物の種類。</summary>
    public enum JunctionObjectKind
    {
        /// <summary>「止まれ」の標識。</summary>
        StopSign,

        /// <summary>「止まれ」の下に「STOP」が入った標識。</summary>
        StopSignEnglish,

        /// <summary>車用の信号が付く、高い柱。</summary>
        TallPost,

        /// <summary>歩行者用の信号だけが付く、低い柱。</summary>
        ShortPost,

        /// <summary>歩行者の押しボタン。</summary>
        PushButton,

        CarSignal,
        CarSignalVertical,
        WalkSignal,

        /// <summary>箱が厚く、ひさしの長い、古い型。</summary>
        OldCarSignal,
        OldCarSignalVertical,
        OldWalkSignal,
    }
}
