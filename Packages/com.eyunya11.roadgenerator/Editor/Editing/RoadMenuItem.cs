using System;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>右クリックで出すメニューの1行。</summary>
    public sealed class RoadMenuItem
    {
        internal RoadMenuItem(string path, Action run, bool isChecked = false, bool isEnabled = true)
        {
            Path = path;
            Run = run;
            IsChecked = isChecked;
            IsEnabled = isEnabled;
        }

        /// <summary>出す文字。「/」の前は、段の名前。</summary>
        public string Path { get; }

        public bool IsChecked { get; }

        public bool IsEnabled { get; }

        public Action Run { get; }
    }
}
