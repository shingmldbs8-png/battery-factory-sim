// 밝은 화면 색과 고르는 버튼의 규칙 (Assets/UI/Common.uss를 글자로 읽어 확인한다).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    public class UiThemeTests
    {
        static string Uss => Regex.Replace(File.ReadAllText("Assets/UI/Common.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);

        static Dictionary<string, Color> Vars()
        {
            var d = new Dictionary<string, Color>();
            foreach (Match m in Regex.Matches(Uss, @"(--[\w-]+):\s*rgb\((\d+), (\d+), (\d+)\);"))
                d[m.Groups[1].Value] = new Color(int.Parse(m.Groups[2].Value) / 255f, int.Parse(m.Groups[3].Value) / 255f, int.Parse(m.Groups[4].Value) / 255f);
            return d;
        }

        static float Luminance(Color c) => 0.2126f * c.linear.r + 0.7152f * c.linear.g + 0.0722f * c.linear.b;

        static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        [Test]
        public void Theme_TextIsReadable()
        {
            var v = Vars();
            foreach (var ground in new[] { "--page", "--bg", "--bg2" })
                foreach (var ink in new[] { "--text", "--text2", "--muted", "--accent", "--good", "--bad", "--warn" })
                    Assert.GreaterOrEqual(Contrast(v[ink], v[ground]), 4.5f, ink + " / " + ground);
            foreach (var ground in new[] { "--bg3", "--accent-soft" })
                foreach (var ink in new[] { "--text", "--text2", "--muted" })
                    Assert.GreaterOrEqual(Contrast(v[ink], v[ground]), 4.5f, ink + " / " + ground);
            foreach (var ground in new[] { "--accent", "--accent-hover" })
                Assert.GreaterOrEqual(Contrast(v["--on-accent"], v[ground]), 4.2f, ground);
        }

        /// <summary>고른 버튼만 굵어지면 폭이 늘어 옆 버튼이 밀린다. 고른 표시는 색으로만 한다 (자리가 고정된 설비 이름표는 제외).</summary>
        [Test]
        public void SelectedButton_KeepsItsWidth()
        {
            var bad = Regex.Matches(Uss, @"([^{}]+)\{([^{}]*)\}").Cast<Match>()
                .Where(m => m.Groups[1].Value.Contains(".selected") && !m.Groups[1].Value.Contains(".node-label"))
                .Where(m => Regex.IsMatch(m.Groups[2].Value, "font-style|font-size|padding|margin|width: [1-9]") && !m.Groups[1].Value.Contains(".tab"))
                .Select(m => m.Groups[1].Value.Trim()).ToList();
            Assert.IsEmpty(bad, string.Join(", ", bad));
        }
    }
}
