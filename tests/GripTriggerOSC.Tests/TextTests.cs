using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GripTriggerOSC.Tests;

public class TextTests
{
    static readonly string[] Languages = ["en", "zh-TW", "zh-CN", "ja", "ko"];

    static Dictionary<string, string> Load(string language)
    {
        using var stream = typeof(Text).Assembly.GetManifestResourceStream($"{Text.ResourceFolder}{language}.json");
        Assert.NotNull(stream);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    [Theory]
    [InlineData(0x0409, "en")]
    [InlineData(0x0404, "zh-TW")]
    [InlineData(0x0C04, "zh-TW")]
    [InlineData(0x1404, "zh-TW")]
    [InlineData(0x0804, "zh-CN")]
    [InlineData(0x1004, "zh-CN")]
    [InlineData(0x0411, "ja")]
    [InlineData(0x0412, "ko")]
    [InlineData(0x0407, "en")] // German is not supported
    public void DetectsWindowsLanguage(int id, string expected)
    {
        Assert.Equal(expected, Text.FromWindowsLanguage((ushort)id));
    }

    [Theory]
    [InlineData("en_US.UTF-8", "en")]
    [InlineData("zh_TW.UTF-8", "zh-TW")]
    [InlineData("zh_HK", "zh-TW")]
    [InlineData("zh-Hant", "zh-TW")]
    [InlineData("zh_CN.UTF-8", "zh-CN")]
    [InlineData("ja_JP.UTF-8", "ja")]
    [InlineData("ko_KR@test", "ko")]
    [InlineData("C.UTF-8", "en")]
    [InlineData("", "en")]
    [InlineData(null, "en")]
    public void DetectsPosixLocale(string? locale, string expected)
    {
        Assert.Equal(expected, Text.FromPosixLocale(locale));
    }

    [Fact]
    public void EveryLanguageHasTheSameKeysAndPlaceholders()
    {
        static string[] Placeholders(string text) => Regex.Matches(text, @"\{\d\}|--[a-z]+").Select(m => m.Value).Order().ToArray();
        var english = Load("en");

        foreach (var language in Languages)
        {
            var texts = Load(language);
            Assert.Equal(english.Keys, texts.Keys);
            Assert.All(texts, t => Assert.Equal(Placeholders(english[t.Key]), Placeholders(t.Value)));
        }
    }

    [Fact]
    public void EveryFileIsWrittenInItsOwnLanguage()
    {
        Assert.All(Load("en").Values, t => Assert.DoesNotMatch(@"[\u3000-\u9fff\uac00-\ud7af\uff00-\uffef]", t));
        Assert.All(Load("ko").Values, t => Assert.DoesNotMatch(@"[\u3040-\u30ff\u4e00-\u9fff]", t));
        Assert.Contains(Load("ko").Values, t => Regex.IsMatch(t, @"[\uac00-\ud7af]"));
        Assert.Contains(Load("ja").Values, t => Regex.IsMatch(t, @"[\u3040-\u30ff]"));

        // Big5 has only traditional characters and GB2312 only simplified ones, so mixed-up text cannot be encoded.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        foreach (var (language, codePage) in new[] { ("zh-TW", 950), ("zh-CN", 20936) })
        {
            var encoding = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            Assert.All(Load(language).Values, t => encoding.GetBytes(t));
        }
    }

    [Fact]
    public void EveryMessageExistsInEveryLanguage()
    {
        try
        {
            foreach (var language in Languages)
            {
                Text.UseLanguage(language);
                Assert.All(AllMessages(), message => Assert.NotEmpty(message));
                Assert.Equal($"{Load(language)["LeftGripClick"]} {Load(language)["Released"]}", Text.ButtonChanged(1, false));
            }
        }
        finally
        {
            Text.UseLanguage("en");
        }
    }

    static string[] AllMessages() =>
    [
        Text.Usage, Text.PressAnyKey, Text.AlreadyRunning, Text.HowToAdjust, Text.OtherDidNotExit, Text.Simulating,
        Text.DevelopmentBuild, Text.NotUninstalledYet, Text.Uninstalled, Text.SteamVrNotFound, Text.SteamVrTooOld,
        Text.StartedInBackground, Text.SteamVrNotRunning, Text.DebugMode, Text.CannotOpenWindow, Text.AutoLaunchOff,
        Text.Connected, Text.Keys, Text.SteamVrClosed, Text.Registered, Text.AutoLaunchEnabled, Text.BindingPageOpened, Text.NoInput, Text.HowToCheckBinding,
        .. Enumerable.Range(0, Buttons.Count).SelectMany(i => new[] { Text.ButtonChanged(i, true), Text.ButtonChanged(i, false) }),
        Text.NoInputDetails(true, null, [0]), Text.NoInputDetails(false, "x", [2, 3]),
        Text.Error("x"), Text.CannotReceiveStop("x"), Text.Installed("x"), Text.NothingToUninstall("x"),
        Text.ReaderDidNotStart("x"), Text.Extracted("x"), Text.NotRegistered("x"),
        Text.MayDeleteFolder("x"), Text.RetryingConnection("x"), Text.CannotConnect("x"), Text.SteamVrCallFailed("x", "y"),
        Text.CannotOpenBindingPage("x"), Text.ServiceConnected("x", "y"), Text.ServiceUnsubscribed("x"),
        Text.ServiceOffline("x"), Text.MdnsUnavailable("x", "y"),
    ];
}
