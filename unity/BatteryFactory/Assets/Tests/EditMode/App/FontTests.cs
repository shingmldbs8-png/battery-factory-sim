using System.Collections.Generic;
using System.IO;
using System.Linq;
using BatteryFactory.App;
using NUnit.Framework;
using UnityEngine.TextCore.Text;

namespace BatteryFactory.App.Tests
{
    /// <summary>실행 파일에서 글자가 깨지던 문제: 글자는 모두 미리 그려 둔 에셋에서 나와야 한다.</summary>
    public class FontTests
    {
        [Test]
        public void KoreanFont_IsPrebaked()
        {
            var f = UiKit.KoreanFont;
            Assert.IsNotNull(f, "Resources/Fonts/KoreanUI 없음");
            Assert.AreEqual(AtlasPopulationMode.Static, f.atlasPopulationMode);
            Assert.AreEqual(1, f.atlasTextures.Length);
            Assert.IsNotNull(f.atlasTexture);
            Assert.IsNotNull(f.material);
        }

        [Test]
        public void KoreanFont_HasEveryCharacterInUse()
        {
            var have = new HashSet<uint>(UiKit.KoreanFont.characterTable.Select(c => c.unicode));
            foreach (var c in "AZS 0123456789 ·()%") Assert.IsTrue(have.Contains(c), "영문·숫자·기호가 있어야 함: " + c);
            var missing = new SortedSet<char>();
            foreach (var (dir, ext) in new[] { ("Assets/Scripts", "*.cs"), ("Assets/UI", "*.uxml"), ("Assets/Resources", "*.json") })
                foreach (var file in Directory.GetFiles(dir, ext, SearchOption.AllDirectories))
                    foreach (var c in File.ReadAllText(file))
                        if (!char.IsControl(c) && c != '\uFEFF' && !have.Contains(c)) missing.Add(c);
            Assert.IsEmpty(missing, "글꼴에 없는 글자 (메뉴 BatteryFactory/한글 글꼴 만들기 실행): " + string.Concat(missing));
        }
    }
}
