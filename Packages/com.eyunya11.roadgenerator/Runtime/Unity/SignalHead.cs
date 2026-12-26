using System;
using System.Collections.Generic;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>
    /// 信号の灯器のモデルに付ける部品。灯りごとに、つけた材質と消した材質を替える。
    /// 粗い形や、光る背景と白い人の形のように、1つの灯りが分かれていれば、1つずつ欄を足す。
    /// </summary>
    [AddComponentMenu("Road Generator/信号の灯器")]
    public sealed class SignalHead : MonoBehaviour
    {
        // 材質の並びを取り出すたびに、配列を作らないように使い回す。
        private static readonly List<Material> Materials = new List<Material>();

        [SerializeField] private Lamp[] _green = Array.Empty<Lamp>();
        [SerializeField] private Lamp[] _yellow = Array.Empty<Lamp>();
        [SerializeField] private Lamp[] _red = Array.Empty<Lamp>();

        // 今の見た目。モデルのままなら null。
        [NonSerialized] private SignalLight? _shown;

        /// <summary>灯りを1つだけつけ、ほかを消す。前と同じなら何もしない。</summary>
        /// <param name="isLit">点滅で消えている間は false。</param>
        public void Show(SignalLight light, bool isLit)
        {
            SignalLight color = !isLit ? SignalLight.Off : light switch
            {
                SignalLight.FlashingGreen => SignalLight.Green,
                SignalLight.FlashingYellow => SignalLight.Yellow,
                SignalLight.FlashingRed => SignalLight.Red,
                _ => light,
            };
            if (color == _shown)
            {
                return;
            }

            _shown = color;
            Set(_green, color == SignalLight.Green);
            Set(_yellow, color == SignalLight.Yellow);
            Set(_red, color == SignalLight.Red);
        }

        private static void Set(Lamp[] lamps, bool isLit)
        {
            foreach (Lamp lamp in lamps)
            {
                if (lamp.Renderer == null)
                {
                    continue;
                }

                lamp.Renderer.GetSharedMaterials(Materials);
                if (lamp.Index >= 0 && lamp.Index < Materials.Count)
                {
                    Materials[lamp.Index] = isLit ? lamp.Lit : lamp.Unlit;
                    lamp.Renderer.SetSharedMaterials(Materials);
                }
            }

            Materials.Clear();
        }

        /// <summary>灯りの面の1つ。</summary>
        [Serializable]
        private struct Lamp
        {
            public Renderer Renderer;

            [Tooltip("Renderer の材質の、何番目か。0から数える。")]
            public int Index;

            public Material Lit;
            public Material Unlit;
        }
    }
}
