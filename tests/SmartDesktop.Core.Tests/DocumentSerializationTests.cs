using System.Text.Json;
using System.Text.Json.Nodes;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// 用 DESIGN.md 第 3 章给出的三份 JSON 样例校验模型与落盘格式（字段名、枚举、时间戳）。
/// </summary>
public sealed class DocumentSerializationTests
{
    private const string LinksSample = """
        {
          "schemaVersion": 1,
          "updatedAt": "2026-12-18T08:00:00Z",
          "items": [
            {
              "id": "a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e",
              "displayName": "Google Chrome",
              "fileName": "Google Chrome.lnk",
              "targetPath": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
              "normalizedTarget": "c:\\program files\\google\\chrome\\application\\chrome.exe",
              "arguments": "",
              "workingDirectory": "",
              "description": "",
              "isFolder": false,
              "iconPath": null,
              "removed": false,
              "isBroken": false,
              "addedAt": "2026-12-18T07:50:00Z",
              "lastSeenAt": "2026-12-18T08:00:00Z",
              "sourcePaths": [
                "C:\\Users\\Public\\Desktop\\Google Chrome.lnk",
                "D:\\SmartDesktop\\默认桌面\\Google Chrome.lnk"
              ]
            }
          ]
        }
        """;

    private const string DesktopsSample = """
        {
          "schemaVersion": 1,
          "currentDesktopId": "d-0001",
          "desktops": [
            {
              "id": "d-0001",
              "displayName": "默认桌面",
              "folderName": "默认桌面",
              "path": "D:\\SmartDesktop\\默认桌面",
              "kind": "Normal",
              "shortcutIds": ["a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e"],
              "createdAt": "2026-12-18T08:05:00Z"
            },
            {
              "id": "d-0002",
              "displayName": "文件仓库",
              "folderName": "files",
              "path": "D:\\SmartDesktop\\files",
              "kind": "Files",
              "shortcutIds": [],
              "createdAt": "2026-12-18T08:05:00Z"
            }
          ]
        }
        """;

    private const string SettingsSample = """
        {
          "schemaVersion": 1,
          "rootPath": "D:\\SmartDesktop",
          "currentDesktopId": "d-0001",
          "originalDesktopPath": "C:\\Users\\Administrator\\Desktop",
          "autoStartEnabled": true,
          "fallbackToOriginalDesktop": true,
          "floatingBall": {
            "position": "BottomRight",
            "offsetX": 24,
            "offsetY": 24,
            "autoHideOnIdle": false,
            "idleHideSeconds": 30
          },
          "legacyCleanupPrompted": false,
          "oneDriveConflictWarned": false
        }
        """;

    [Fact]
    public void LinksSample_DeserializesAsDocumented()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", LinksSample);

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
        Assert.Equal(1, result.Value.SchemaVersion);
        Assert.Equal(new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc), result.Value.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, result.Value.UpdatedAt.Kind);

        LibraryItem item = Assert.Single(result.Value.Items);
        Assert.Equal("a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e", item.Id);
        Assert.Equal("Google Chrome", item.DisplayName);
        Assert.Equal("Google Chrome.lnk", item.FileName);
        Assert.Equal(@"C:\Program Files\Google\Chrome\Application\chrome.exe", item.TargetPath);
        Assert.Equal("c:\\program files\\google\\chrome\\application\\chrome.exe", item.NormalizedTarget);
        Assert.Equal(string.Empty, item.Arguments);
        Assert.False(item.IsFolder);
        Assert.Null(item.IconPath);
        Assert.False(item.Removed);
        Assert.False(item.IsBroken);
        Assert.Equal(new DateTime(2026, 12, 18, 7, 50, 0, DateTimeKind.Utc), item.AddedAt);
        Assert.Equal(2, item.SourcePaths.Count);
    }

    [Fact]
    public void LinksSample_RoundTripsWithDocumentedKeys()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", LinksSample);

        LinkLibraryDocument document = store.Load<LinkLibraryDocument>(path).Value;
        string output = dir.Combine("links-out.json");
        store.Save(output, document);

        string text = File.ReadAllText(output);
        Assert.Contains("\"schemaVersion\": 1", text);
        Assert.Contains("\"updatedAt\": \"2026-12-18T08:00:00Z\"", text);
        Assert.Contains("\"addedAt\": \"2026-12-18T07:50:00Z\"", text);
        Assert.Contains("\"iconPath\": null", text);
        Assert.Contains("\"normalizedTarget\"", text);
        Assert.Contains("\"sourcePaths\"", text);
        AssertUsesCamelCaseKeys(text);
    }

    [Fact]
    public void DesktopsSample_DeserializesKindsAsStrings()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("desktops.json", DesktopsSample);

        DesktopCatalogDocument document = store.Load<DesktopCatalogDocument>(path).Value;

        Assert.Equal("d-0001", document.CurrentDesktopId);
        Assert.Equal(2, document.Desktops.Count);
        Assert.Equal(DesktopKind.Normal, document.Desktops[0].Kind);
        Assert.Equal(DesktopKind.Files, document.Desktops[1].Kind);
        Assert.Equal("files", document.Desktops[1].FolderName);
        Assert.Equal(@"D:\SmartDesktop\files", document.Desktops[1].Path);
        Assert.Single(document.Desktops[0].ShortcutIds);
        Assert.Empty(document.Desktops[1].ShortcutIds);
        Assert.Equal(new DateTime(2026, 12, 18, 8, 5, 0, DateTimeKind.Utc), document.Desktops[0].CreatedAt);

        string output = dir.Combine("desktops-out.json");
        store.Save(output, document);
        string text = File.ReadAllText(output);
        Assert.Contains("\"kind\": \"Normal\"", text);
        Assert.Contains("\"kind\": \"Files\"", text);
        Assert.Contains("\"createdAt\": \"2026-12-18T08:05:00Z\"", text);
        AssertUsesCamelCaseKeys(text);
    }

    [Fact]
    public void SettingsSample_DeserializesAndRoundTrips()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("settings.json", SettingsSample);

        AppSettings settings = store.Load<AppSettings>(path).Value;

        Assert.Equal(@"D:\SmartDesktop", settings.RootPath);
        Assert.Equal("d-0001", settings.CurrentDesktopId);
        Assert.Equal(@"C:\Users\Administrator\Desktop", settings.OriginalDesktopPath);
        Assert.True(settings.AutoStartEnabled);
        Assert.True(settings.FallbackToOriginalDesktop);
        Assert.Equal(FloatingBallPosition.BottomRight, settings.FloatingBall.Position);
        Assert.Equal(24, settings.FloatingBall.OffsetX);
        Assert.Equal(24, settings.FloatingBall.OffsetY);
        Assert.False(settings.FloatingBall.AutoHideOnIdle);
        Assert.Equal(30, settings.FloatingBall.IdleHideSeconds);
        Assert.False(settings.LegacyCleanupPrompted);
        Assert.False(settings.OneDriveConflictWarned);

        string output = dir.Combine("settings-out.json");
        store.Save(output, settings);
        string text = File.ReadAllText(output);
        Assert.Contains("\"position\": \"BottomRight\"", text);
        Assert.Contains("\"floatingBall\"", text);
        AssertUsesCamelCaseKeys(text);
    }

    [Fact]
    public void AppSettings_DefaultsMatchDocumentedValues()
    {
        var settings = new AppSettings();

        Assert.Equal(SchemaVersions.Current, settings.SchemaVersion);
        Assert.True(settings.AutoStartEnabled);
        Assert.True(settings.FallbackToOriginalDesktop);
        Assert.False(settings.LegacyCleanupPrompted);
        Assert.False(settings.OneDriveConflictWarned);
        Assert.Equal(FloatingBallPosition.BottomRight, settings.FloatingBall.Position);
        Assert.Equal(24, settings.FloatingBall.OffsetX);
        Assert.Equal(24, settings.FloatingBall.OffsetY);
        Assert.False(settings.FloatingBall.AutoHideOnIdle);
        Assert.Equal(30, settings.FloatingBall.IdleHideSeconds);
    }

    [Fact]
    public void Save_WritesUtcTimestampsForLocalAndUnspecifiedKinds()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        var document = new LinkLibraryDocument
        {
            UpdatedAt = new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Unspecified)
        };
        store.Save(path, document);

        Assert.Contains("\"updatedAt\": \"2026-12-18T08:00:00Z\"", File.ReadAllText(path));
        Assert.Equal(DateTimeKind.Utc, store.Load<LinkLibraryDocument>(path).Value.UpdatedAt.Kind);
    }

    private static void AssertUsesCamelCaseKeys(string json)
    {
        JsonNode? node = JsonNode.Parse(json);
        Assert.NotNull(node);
        AssertCamelCase(node!);
    }

    private static void AssertCamelCase(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (KeyValuePair<string, JsonNode?> property in obj)
                {
                    Assert.True(
                        property.Key.Length > 0 && char.IsLower(property.Key[0]),
                        $"落盘键名应为 camelCase，实际为 {property.Key}");
                    if (property.Value is not null)
                    {
                        AssertCamelCase(property.Value);
                    }
                }

                break;

            case JsonArray array:
                foreach (JsonNode? child in array)
                {
                    if (child is not null)
                    {
                        AssertCamelCase(child);
                    }
                }

                break;
        }
    }
}
