using System.Text.RegularExpressions;

namespace GripTriggerOSC.Tests;

public class TextTests
{
    [Theory]
    [InlineData(0x0409, "English")]
    [InlineData(0x0404, "TraditionalChinese")]
    [InlineData(0x0C04, "TraditionalChinese")]
    [InlineData(0x1404, "TraditionalChinese")]
    [InlineData(0x0804, "SimplifiedChinese")]
    [InlineData(0x1004, "SimplifiedChinese")]
    [InlineData(0x0411, "Japanese")]
    [InlineData(0x0412, "Korean")]
    [InlineData(0x0407, "English")] // German is not supported
    public void DetectsWindowsLanguage(int id, string expected)
    {
        Assert.Equal(expected, Text.FromWindowsLanguage((ushort)id).ToString());
    }

    [Theory]
    [InlineData("en_US.UTF-8", "English")]
    [InlineData("zh_TW.UTF-8", "TraditionalChinese")]
    [InlineData("zh_HK", "TraditionalChinese")]
    [InlineData("zh-Hant", "TraditionalChinese")]
    [InlineData("zh_CN.UTF-8", "SimplifiedChinese")]
    [InlineData("ja_JP.UTF-8", "Japanese")]
    [InlineData("ko_KR@test", "Korean")]
    [InlineData("C.UTF-8", "English")]
    [InlineData("", "English")]
    [InlineData(null, "English")]
    public void DetectsPosixLocale(string? locale, string expected)
    {
        Assert.Equal(expected, Text.FromPosixLocale(locale).ToString());
    }

    [Fact]
    public void EveryMessageUsesTheSelectedLanguage()
    {
        var original = Text.Language;
        try
        {
            var messages = Enum.GetValues<Language>().ToDictionary(language => language, language =>
            {
                Text.Language = language;
                return AllMessages();
            });

            // Catches text pasted into the wrong language's place.
            Assert.All(messages[Language.English], m => Assert.DoesNotMatch(@"[\u3000-\u9fff\uac00-\ud7af\uff00-\uffef]", m));
            Assert.All(messages[Language.Korean], m => Assert.Matches(@"[\uac00-\ud7af]", m));
            Assert.All(messages[Language.Korean], m => Assert.DoesNotMatch(@"[\u3040-\u30ff\u4e00-\u9fff]", m));
            Assert.All(messages[Language.Japanese], m => Assert.Matches(@"[\u3040-\u30ff]", m));
            foreach (var chinese in new[] { Language.TraditionalChinese, Language.SimplifiedChinese })
                Assert.All(messages[chinese], m => Assert.True(Regex.IsMatch(m, @"[\u4e00-\u9fff]") && !Regex.IsMatch(m, @"[\u3040-\u30ff\uac00-\ud7af]"), m));
            Assert.All(messages[Language.TraditionalChinese], m => Assert.DoesNotMatch("[开关启动设绑页读进运执连无后软选项]", m.Replace("動", "")));
            Assert.All(messages[Language.SimplifiedChinese], m => Assert.DoesNotMatch("[開關啟動設綁頁讀進運執連無後選項機鍵]", m));

            // Every language must mention the same technical details.
            Assert.All(messages.Values, list => Assert.Equal(2, list.Count(m => m.Contains("--uninstall"))));
            Assert.All(messages.Values, list => Assert.Equal(DetailMessages, list.Count(m => m.Contains("DETAIL"))));
        }
        finally
        {
            Text.Language = original;
        }
    }

    const int DetailMessages = 14;

    static string[] AllMessages() =>
    [
        Text.Usage, Text.PressAnyKey, Text.AlreadyRunning, Text.HowToAdjust, Text.OtherDidNotExit, Text.Simulating,
        Text.DevelopmentBuild, Text.NotUninstalledYet, Text.Uninstalled, Text.SteamVrNotFound, Text.SteamVrTooOld,
        Text.WaitingForSteamVr, Text.Connected, Text.Keys, Text.QuitKey, Text.SteamVrClosed, Text.Registered,
        Text.AutoLaunchEnabled, Text.BindingPageOpened, Text.NoInput, Text.HowToCheckBinding,
        .. Enumerable.Range(0, Buttons.Count).SelectMany(i => new[] { Text.ButtonChanged(i, true), Text.ButtonChanged(i, false) }),
        Text.NoInputDetails(true, null, [0]),
        // Each of these must keep its argument.
        Text.NoInputDetails(false, "DETAIL", [2, 3]),
        Text.Error("DETAIL"), Text.CannotReceiveStop("DETAIL"), Text.Installed("DETAIL"), Text.NothingToUninstall("DETAIL"),
        Text.MayDeleteFolder("DETAIL"), Text.RetryingConnection("DETAIL"), Text.CannotConnect("DETAIL"),
        Text.SteamVrCallFailed("DETAIL", "x"), Text.CannotOpenBindingPage("DETAIL"), Text.ServiceConnected("DETAIL", "x"),
        Text.ServiceUnsubscribed("DETAIL"), Text.ServiceOffline("DETAIL"), Text.MdnsUnavailable("DETAIL", "x"),
    ];
}
