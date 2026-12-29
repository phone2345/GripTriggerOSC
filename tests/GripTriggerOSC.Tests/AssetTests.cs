using System.Text.Json;

namespace GripTriggerOSC.Tests;

/// <summary>SteamVR reports almost nothing about mistakes in these files, so check here that they are consistent.</summary>
public class AssetTests
{
    static JsonElement Load(string name)
    {
        using var stream = typeof(Installer).Assembly.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        return JsonDocument.Parse(stream).RootElement;
    }

    [Fact]
    public void ActionManifestHasExactlyFourBooleanActions()
    {
        var manifest = Load("actions.json");

        Assert.Equal(Buttons.Names.Select(n => "/actions/main/in/" + n),
            manifest.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("name").GetString()));
        Assert.All(manifest.GetProperty("actions").EnumerateArray(),
            a => Assert.Equal("boolean", a.GetProperty("type").GetString()));
        Assert.Equal(6, manifest.GetProperty("default_bindings").GetArrayLength());
        Assert.All(manifest.GetProperty("default_bindings").EnumerateArray(), b =>
            Assert.Equal(b.GetProperty("controller_type").GetString(),
                Load(b.GetProperty("binding_url").GetString()!).GetProperty("controller_type").GetString()));
    }

    [Fact]
    public void EveryLanguageTranslatesEveryName()
    {
        var files = Load("actions.json").GetProperty("localization_files").EnumerateObject().ToArray();
        string[] expected = ["language_tag", "/actions/main", .. Buttons.Names.Select(n => "/actions/main/in/" + n)];

        foreach (var file in files)
        {
            var texts = Load(file.Value.GetString()!);
            Assert.Equal(file.Name, texts.GetProperty("language_tag").GetString());
            Assert.Equal(expected, texts.EnumerateObject().Select(p => p.Name));
            Assert.All(texts.EnumerateObject(), p => Assert.NotEqual("", p.Value.GetString()));
        }

        Assert.All(Load("griptriggerosc.vrmanifest").GetProperty("applications").EnumerateArray(), app =>
            Assert.Equal(files.Select(f => f.Name.ToLowerInvariant()), app.GetProperty("strings").EnumerateObject().Select(p => p.Name)));
        Assert.Contains("en_US", files.Select(f => f.Name));
    }

    [Theory]
    [InlineData("knuckles", "force")]
    [InlineData("oculus_touch", "value")]
    [InlineData("hpmotioncontroller", "value")]
    [InlineData("vive_controller", null)]
    [InlineData("vive_cosmos_controller", null)]
    [InlineData("holographic_controller", null)]
    public void DefaultBindingsUseRequiredThresholds(string controller, string? gripInput)
    {
        var binding = Load($"bindings_{controller}.json");
        Assert.Equal(SteamVr.AppKey, binding.GetProperty("app_key").GetString());
        var sources = binding.GetProperty("bindings").GetProperty("/actions/main").GetProperty("sources")
            .EnumerateArray().ToDictionary(s => s.GetProperty("path").GetString()!);
        Assert.Equal(4, sources.Count);

        foreach (var (hand, prefix) in new[] { ("left", "Left"), ("right", "Right") })
        {
            Check(sources[$"/user/hand/{hand}/input/trigger"], prefix + "TriggerClick", "value");
            Check(sources[$"/user/hand/{hand}/input/grip"], prefix + "GripClick", gripInput);
        }
    }

    static void Check(JsonElement source, string action, string? forceInput)
    {
        Assert.Equal("button", source.GetProperty("mode").GetString());
        Assert.Equal("/actions/main/in/" + action,
            source.GetProperty("inputs").GetProperty("click").GetProperty("output").GetString());

        Assert.Equal(forceInput is not null, source.TryGetProperty("parameters", out var parameters));
        if (forceInput is null)
            return;
        Assert.Equal("0.5", parameters.GetProperty("click_activate_threshold").GetString());
        Assert.Equal("0.4", parameters.GetProperty("click_deactivate_threshold").GetString());
        Assert.Equal(forceInput, parameters.GetProperty("force_input").GetString());
    }

    [Fact]
    public void AppManifestHasRequiredFields()
    {
        var apps = Load("griptriggerosc.vrmanifest").GetProperty("applications").EnumerateArray().ToArray();

        Assert.Equal([SteamVr.AppKey, SteamVr.DebugAppKey], apps.Select(app => app.GetProperty("app_key").GetString()));
        Assert.All(apps, app =>
        {
            Assert.Equal("GripTriggerOSC-Reader.exe", app.GetProperty("binary_path_windows").GetString());
            Assert.Equal("GripTriggerOSC-Reader", app.GetProperty("binary_path_linux").GetString());
            Assert.True(app.GetProperty("is_dashboard_overlay").GetBoolean());
        });
        Assert.False(apps[0].TryGetProperty("arguments", out _));
        Assert.Equal("--debug-mode-switch", apps[1].GetProperty("arguments").GetString());
    }
}
