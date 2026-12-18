using System.Text.Json.Nodes;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// schema 迁移链测试（DESIGN.md 3.5：当前仅版本 1，迁移接口为预留）。
/// </summary>
public sealed class SchemaMigratorChainTests
{
    [Fact]
    public void Empty_AcceptsCurrentVersionWithoutChanges()
    {
        var document = new JsonObject { ["schemaVersion"] = SchemaVersions.Current };

        bool ok = SchemaMigratorChain.Empty.TryUpgrade(document, SchemaVersions.Current, out JsonObject? upgraded, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Same(document, upgraded);
    }

    [Fact]
    public void TryUpgrade_AppliesStepsInOrderAndStampsVersion()
    {
        var chain = new SchemaMigratorChain(
            [new AppendMarkerMigrator(0, 1, "v1"), new AppendMarkerMigrator(1, 2, "v2")],
            currentVersion: 2);
        var document = new JsonObject { ["schemaVersion"] = 0 };

        bool ok = chain.TryUpgrade(document, 0, out JsonObject? upgraded, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(upgraded);
        Assert.Equal(2, upgraded!["schemaVersion"]!.GetValue<int>());
        Assert.Equal("v1", upgraded["marker1"]!.GetValue<string>());
        Assert.Equal("v2", upgraded["marker2"]!.GetValue<string>());
    }

    [Fact]
    public void TryUpgrade_MissingStep_FailsWithoutTouchingDocument()
    {
        var chain = new SchemaMigratorChain([new AppendMarkerMigrator(1, 2, "v2")], currentVersion: 2);
        var document = new JsonObject { ["schemaVersion"] = 0 };

        bool ok = chain.TryUpgrade(document, 0, out JsonObject? upgraded, out string? error);

        Assert.False(ok);
        Assert.Null(upgraded);
        Assert.NotNull(error);
        Assert.Equal(0, document["schemaVersion"]!.GetValue<int>());
    }

    [Fact]
    public void TryUpgrade_NewerVersion_Fails()
    {
        var document = new JsonObject { ["schemaVersion"] = 5 };

        bool ok = SchemaMigratorChain.Empty.TryUpgrade(document, 5, out JsonObject? upgraded, out string? error);

        Assert.False(ok);
        Assert.Null(upgraded);
        Assert.NotNull(error);
    }

    [Fact]
    public void TryUpgrade_MigratorThrows_ReturnsFailure()
    {
        var chain = new SchemaMigratorChain([new ThrowingMigrator(0, 1)]);
        var document = new JsonObject { ["schemaVersion"] = 0 };

        bool ok = chain.TryUpgrade(document, 0, out JsonObject? upgraded, out string? error);

        Assert.False(ok);
        Assert.Null(upgraded);
        Assert.NotNull(error);
    }

    [Fact]
    public void Constructor_RejectsNonIncreasingVersions()
    {
        Assert.Throws<ArgumentException>(() => new SchemaMigratorChain([new AppendMarkerMigrator(2, 2, "x")]));
    }

    [Fact]
    public void Constructor_RejectsDuplicateFromVersions()
    {
        Assert.Throws<ArgumentException>(() => new SchemaMigratorChain(
            [new AppendMarkerMigrator(0, 1, "a"), new AppendMarkerMigrator(0, 2, "b")]));
    }

    private sealed class AppendMarkerMigrator(int fromVersion, int toVersion, string marker) : ISchemaMigrator
    {
        public int FromVersion { get; } = fromVersion;

        public int ToVersion { get; } = toVersion;

        public JsonObject Migrate(JsonObject document)
        {
            document[$"marker{ToVersion}"] = marker;
            return document;
        }
    }

    private sealed class ThrowingMigrator(int fromVersion, int toVersion) : ISchemaMigrator
    {
        public int FromVersion { get; } = fromVersion;

        public int ToVersion { get; } = toVersion;

        public JsonObject Migrate(JsonObject document) => throw new InvalidOperationException("迁移器故意失败");
    }
}
