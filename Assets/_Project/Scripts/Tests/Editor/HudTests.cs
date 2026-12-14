using System.Linq;
using MakeSchool.UI;
using NUnit.Framework;

namespace MakeSchool.Tests
{
    /// <summary>32단계: 왼쪽 아래 조작키 안내가 실제로 쓰는 키를 모두 적는다(FirstPersonController·Interactor·ExplorationHUD).</summary>
    public class HudTests
    {
        [Test]
        public void ControlsListEveryKey()
        {
            string all = string.Join(" | ", ExplorationHUD.Controls.Select(c => c.key + " " + c.what));
            foreach (var k in new[] { "W A S D", "Shift", "마우스", "Space", "E", "M", "F", "Q", "Esc", "Alt+F4" })
                StringAssert.Contains(k, all, $"조작키 안내에 {k} 없음");
            StringAssert.Contains("비행", all);
        }
    }
}
