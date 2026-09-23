using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Meowdoku.Generation.Parity;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class StandaloneTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FarmDokuTests-" + Guid.NewGuid().ToString("N"));
    private DocumentRepository Repo(Action<WriteBoundary>? fault = null) => new(folder, fault);
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    private static LevelDocument Generate(int index = 1, int size = 6, DifficultyRank tier = DifficultyRank.R1, int seed = 20260907)
    {
        var input = new ProductionGenerationInput(size, tier, seed, index, 0);
        var search = input.CreateSearch(out var state);
        while (!search.IsFinished) search.Step(2);
        Assert.True(search.Result.Success, search.Result.FailureDetail);
        var d = LevelDocument.Create(seed, [new(0, index, size, tier, seed)], input, search.Result, state);
        // Compare every public field/property, array order and f32/f64 bits to the core.
        Assert.Equal(StableSnapshot.Serialize(search.Result), StableSnapshot.Serialize(d.Result));
        Assert.Equal(StableSnapshot.Serialize(input), StableSnapshot.Serialize(d.Input));
        Assert.Equal(StableSnapshot.Serialize(state), StableSnapshot.Serialize(d.StateAfterSearch));
        return d;
    }

    [Theory]
    [InlineData(6, 1)] [InlineData(7, 2)] [InlineData(8, 3)] [InlineData(9, 4)]
    [InlineData(10, 1)] [InlineData(11, 3)] [InlineData(12, 4)]
    public void FullEvidenceRoundTrip(int size, int tier)
    {
        var d = Generate(size: size, tier: (DifficultyRank)tier);
        var json = DocumentCodec.Encode(d);
        var decoded = DocumentCodec.Decode(json);
        Assert.Equal(StableSnapshot.Serialize(d.Result), StableSnapshot.Serialize(decoded.Result));
        Assert.Equal(Enumerable.Range(0, size).Select(LevelDocument.DefaultRegionColor), d.AutoRegionDisplayColors);
        Assert.Equal(d.AutoRegionDisplayColors, decoded.AutoRegionDisplayColors);
        Assert.Equal(StableSnapshot.Serialize(d.Input), StableSnapshot.Serialize(decoded.Input));
        Assert.Equal(StableSnapshot.Serialize(d.StateAfterSearch), StableSnapshot.Serialize(decoded.StateAfterSearch));
        Assert.Equal(json, DocumentCodec.Encode(DocumentCodec.Decode(json)));
        Assert.NotEmpty(d.Result.HumanSolve.Trace);
    }

    [Fact]
    public void AutoColorsPersistAcrossRepositoryReopen()
    {
        var repo = Repo(); var saved = repo.Commit(Generate(), false);
        var reopened = Assert.Single(repo.ReadAll());

        Assert.Equal(saved.AutoRegionDisplayColors, reopened.AutoRegionDisplayColors);
        Assert.Equal(saved.AutoRegionDisplayColors, reopened.GetRegionDisplayColors());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("malformed")]
    [InlineData("lowercase")]
    public void CompletedAutoRequiresCanonicalColorForEveryRegion(string fault)
    {
        var node = JsonNode.Parse(DocumentCodec.Encode(Generate()))!.AsObject();
        if (fault == "missing") node[nameof(LevelDocument.AutoRegionDisplayColors)] = null;
        else
        {
            var colors = node[nameof(LevelDocument.AutoRegionDisplayColors)]!.AsArray();
            switch (fault)
            {
                case "short": colors.RemoveAt(colors.Count - 1); break;
                case "long": colors.Add("#010203FF"); break;
                case "malformed": colors[0] = "red"; break;
                case "lowercase": colors[0] = "#e57373ff"; break;
            }
        }

        Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
    }

    [Fact]
    public void LegacyAutoWithoutColorsMigratesToExplicitDefaultColors()
    {
        var node = JsonNode.Parse(DocumentCodec.Encode(Generate()))!.AsObject();
        node[nameof(LevelDocument.SchemaVersion)] = 4;
        node.Remove(nameof(LevelDocument.AutoRegionDisplayColors));

        var migrated = DocumentCodec.Decode(node.ToJsonString());
        Assert.Equal(LevelDocument.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.Equal(Enumerable.Range(0, migrated.GetData().BoardSize.x).Select(LevelDocument.DefaultRegionColor), migrated.AutoRegionDisplayColors);
        Assert.NotNull(JsonNode.Parse(DocumentCodec.Encode(migrated))![nameof(LevelDocument.AutoRegionDisplayColors)]);
    }

    [Fact]
    public void V3ManualJsonWithoutCompletionFieldsMigratesToComplete()
    {
        var node = JsonNode.Parse(DocumentCodec.Encode(Generate()))!.AsObject();
        node[nameof(LevelDocument.AuthoringSource)] = (int)AuthoringSource.Manual;
        node[nameof(LevelDocument.ManualEvidence)] = null;
        node[nameof(LevelDocument.SchemaVersion)] = 3;

        var decoded = DocumentCodec.Decode(node.ToJsonString());
        var migrated = JsonNode.Parse(DocumentCodec.Encode(decoded))!.AsObject();

        Assert.Equal(1, migrated["ManualCompletionStatus"]!.GetValue<int>());
        Assert.Null(migrated["ManualDraft"]);
    }

    [Fact]
    public void IncompleteManualDraftRoundTripsWithoutManualEvidence()
    {
        var decoded = DocumentCodec.Decode(IncompleteManualJson());
        var roundTrip = JsonNode.Parse(DocumentCodec.Encode(decoded))!.AsObject();

        Assert.Equal(0, roundTrip["ManualCompletionStatus"]!.GetValue<int>());
        Assert.NotNull(roundTrip["ManualDraft"]);
        Assert.Null(roundTrip[nameof(LevelDocument.ManualEvidence)]);
    }

    [Fact]
    public void IncompleteManualDraftCannotProvideProductionData()
    {
        var decoded = DocumentCodec.Decode(IncompleteManualJson());

        Assert.Throws<InvalidOperationException>(decoded.GetData);
        Assert.Throws<InvalidOperationException>(decoded.GetEvaluation);
        Assert.Throws<InvalidOperationException>(decoded.GetHumanSolve);
        Assert.Throws<InvalidOperationException>(decoded.GetDuplicateSignature);
        Assert.Throws<InvalidOperationException>(decoded.GetBlueprintId);
        Assert.Throws<InvalidOperationException>(decoded.GetBlueprintFamily);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MalformedIncompleteManualDraftIsRejected(bool wrongRegionCount)
    {
        var node = JsonNode.Parse(IncompleteManualJson())!.AsObject();
        var draft = node["ManualDraft"]!.AsObject();
        if (wrongRegionCount) draft["RegionIds"]!.AsArray().RemoveAt(0);
        else draft["ClueX"] = new JsonArray(new JsonObject { ["Row"] = 4, ["Col"] = 4 });

        var error = Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
        Assert.Contains("manual draft", error.Message.ToLowerInvariant());
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(5)]
    public void IncompleteManualDraftRejectsRegionIdsOutsideItsAuthoringRange(int invalidRegionId)
    {
        var node = JsonNode.Parse(IncompleteManualJson())!.AsObject();
        node["ManualDraft"]!["RegionIds"]![0] = invalidRegionId;

        var error = Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
        Assert.Contains("Region IDs must use only -1 or the range 0..4", error.Message);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("lowercase")]
    public void IncompleteManualDraftRequiresCanonicalColorsForEveryRegion(string fault)
    {
        var node = JsonNode.Parse(IncompleteManualJson())!.AsObject();
        var colors = node["ManualDraft"]!["RegionDisplayColors"]!.AsArray();
        if (fault == "short") colors.RemoveAt(colors.Count - 1);
        else colors[0] = "#e57373ff";

        var error = Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
        Assert.Contains("Region display colors must contain exactly 5 canonical #RRGGBBAA entries.", error.Message);
    }

    private static string IncompleteManualJson()
    {
        var node = JsonNode.Parse(DocumentCodec.Encode(Generate()))!.AsObject();
        node[nameof(LevelDocument.SchemaVersion)] = 4;
        node[nameof(LevelDocument.AuthoringSource)] = (int)AuthoringSource.Manual;
        node[nameof(LevelDocument.Plan)] = new JsonArray();
        node[nameof(LevelDocument.Input)] = null;
        node[nameof(LevelDocument.Result)] = null;
        node[nameof(LevelDocument.StateAfterSearch)] = null;
        node[nameof(LevelDocument.ManualEvidence)] = null;
        node["ManualCompletionStatus"] = 0;
        node["ManualDraft"] = new JsonObject
        {
            ["BoardSize"] = 5,
            ["RegionIds"] = new JsonArray(Enumerable.Range(0, 25).Select(_ => (JsonNode?)JsonValue.Create(0)).ToArray()),
            ["XAnswers"] = new JsonArray(new JsonObject { ["Row"] = 0, ["Col"] = 0 }),
            ["ClueX"] = new JsonArray(new JsonObject { ["Row"] = 0, ["Col"] = 0 }),
            ["RegionDisplayColors"] = new JsonArray(Enumerable.Range(0, 5)
                .Select(index => (JsonNode?)LevelDocument.DefaultRegionColor(index)).ToArray()),
            ["OriginLevelId"] = null
        };
        return node.ToJsonString();
    }

    [Fact]
    public void NumericBitsIncludeSignedZeroSubnormalAndNanPayload()
    {
        foreach (var bits in new uint[] { 0, 0x80000000, 1, 0x3eaaaaab, 0x7f800000, 0x7fc00001, 0xff800000 })
        {
            var value = BitConverter.Int32BitsToSingle((int)bits);
            var actual = JsonSerializer.Deserialize<float>(JsonSerializer.Serialize(value, DocumentCodec.Options), DocumentCodec.Options);
            Assert.Equal(bits, (uint)BitConverter.SingleToInt32Bits(actual));
        }
        foreach (var bits in new ulong[] { 0, 0x8000000000000000, 1, 0x3fd5555555555555, 0x7ff0000000000000, 0x7ff8000000000001 })
        {
            var value = BitConverter.Int64BitsToDouble((long)bits);
            var actual = JsonSerializer.Deserialize<double>(JsonSerializer.Serialize(value, DocumentCodec.Options), DocumentCodec.Options);
            Assert.Equal(bits, (ulong)BitConverter.DoubleToInt64Bits(actual));
        }
    }
    [Theory]
    [InlineData("schema")] [InlineData("missing")] [InlineData("board")] [InlineData("signature")] [InlineData("identity")]
    [InlineData("nullstate")] [InlineData("nulltrace")] [InlineData("nullplan")]
    public void CorruptionNeverDisappearsFromIndex(string fault)
    {
        var repo = Repo(); var d = repo.Commit(Generate(), false);
        var node = JsonNode.Parse(DocumentCodec.Encode(d))!;
        switch (fault)
        {
            case "schema": node["SchemaVersion"] = 99; break;
            case "missing": node["Result"]!["HumanSolve"]!.AsObject().Remove("Trace"); break;
            case "board": node["Result"]!["Data"]!["RegionIds"]![0] = -99; break;
            case "signature": node["Result"]!["Signature"] = "wrong"; break;
            case "identity": node["LevelId"] = "wrong"; break;
            case "nullstate": node["Input"]!["FamilyState"]!["DuplicatePressure"] = null; break;
            case "nulltrace": node["Result"]!["HumanSolve"]!["Trace"] = null; break;
            case "nullplan": node["Plan"]![0] = null; break;
        }
        File.WriteAllText(Path.Combine(repo.LevelsFolder, LevelDocument.FileName(1)), node.ToJsonString());
        Assert.Contains(LevelDocument.FileName(1), Assert.Throws<InvalidDataException>(() => Repo().ReadAll()).Message);
    }
    [Theory]
    [InlineData(WriteBoundary.BeforeWrite)] [InlineData(WriteBoundary.AfterFlush)] [InlineData(WriteBoundary.BeforeReplace)]
    public void AtomicOverwriteFailureRetainsOldBytes(WriteBoundary boundary)
    {
        var repo = Repo(); repo.Commit(Generate(), false);
        var path = Path.Combine(repo.LevelsFolder, LevelDocument.FileName(1)); var before = File.ReadAllBytes(path);
        var broken = Repo(point => { if (point == boundary) throw new IOException("Injected " + point); });
        Assert.Throws<IOException>(() => broken.Commit(Generate(seed: 7788), true));
        Assert.Equal(before, File.ReadAllBytes(path)); Assert.Single(Repo().ReadAll());
        Assert.Empty(Directory.GetFiles(repo.LevelsFolder, "*.tmp"));
    }
    [Fact]
    public void ReopenDuplicateIdentityRenameOverwriteDelete()
    {
        var repo = Repo(); var original = repo.Commit(Generate(), false);
        Assert.Throws<IOException>(() => Repo().Commit(Generate(), false));
        Assert.Throws<InvalidDataException>(() => Repo().Commit(Generate(2), false));
        var renamed = Repo().Rename(1, "Morning cats");
        Assert.Equal(original.Result.Signature, renamed.Result.Signature);
        var replaced = Repo().Commit(Generate(seed: 7788), true);
        Assert.Equal("Morning cats", replaced.DisplayName); Assert.Equal(3, replaced.Revision);
        Assert.Equal(original.CreatedUtc, replaced.CreatedUtc);
        Assert.Equal(LevelDocument.DefaultName(1), Repo().Rename(1, LevelDocument.DefaultName(1)).DisplayName);
        Repo().Delete([1]); Assert.Empty(Repo().ReadAll());
    }
    [Fact]
    public void LockedReadOnlyAndInvalidPathsAreExplicit()
    {
        var repo = Repo(); repo.Commit(Generate(), false);
        var path = Path.Combine(repo.LevelsFolder, LevelDocument.FileName(1));
        using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<InvalidDataException>(() => Repo().ReadAll());
        using (var held = new FileStream(Path.Combine(folder, ".generator.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<IOException>(() => Repo().ReadAll());
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try { Assert.Throws<UnauthorizedAccessException>(() => repo.Commit(Generate(seed: 7788), true)); }
        finally { File.SetAttributes(path, FileAttributes.Normal); }
        Assert.Single(repo.ReadAll());
        Assert.Throws<ArgumentException>(() => new DocumentRepository(""));
        Assert.Throws<ArgumentException>(() => new DocumentRepository(Path.Combine(folder, "Assets")));
        var obstruction = Path.Combine(folder, "file"); File.WriteAllText(obstruction, "x");
        Assert.Throws<IOException>(() => new DocumentRepository(obstruction));
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void LargePlanMatchesCoreAndOverridesDoNotConsumeState(bool weighted)
    {
        var settings = new GeneratorSettings { LevelCount = 1000, SizeMode = weighted ? ProductionDistributionMode.Weighted : ProductionDistributionMode.Fixed,
            DifficultyMode = weighted ? ProductionDistributionMode.Weighted : ProductionDistributionMode.Fixed };
        var plan = new ProductionPlan(settings, []); var core = PortableProductionPlanner.Build(settings.ToCore());
        Assert.Equal(StableSnapshot.Serialize(core), StableSnapshot.Serialize(plan.Rows));
        var before = plan.Rows[4]; plan.Override(4, 12, DifficultyRank.R4);
        Assert.Equal(before.Seed, plan.Rows[4].Seed); Assert.Equal(12, plan.Rows[4].BoardSize);
        Assert.Equal(StableSnapshot.Serialize(core), StableSnapshot.Serialize(new ProductionPlan(settings, []).Rows));
        settings.BaseSeed++; Assert.NotEqual(settings.Fingerprint(), plan.SettingsFingerprint);
    }
    [Fact]
    public void InvalidWeightsAndIndicesRejected()
    {
        Assert.Throws<ArgumentException>(() => new GeneratorSettings { SizeMode = ProductionDistributionMode.Weighted, SizeWeights = [1, 2, 3, 4, 5, 6, 7] }.ToCore());
        Assert.Throws<ArgumentException>(() => new GeneratorSettings { LevelCount = 2, StartLevelIndex = int.MaxValue }.ToCore());
    }

    [Fact]
    public async Task SaveFailureKeepsFamilyButNotSignatureAndNotificationCannotUndoCommit()
    {
        var factory = new RecordingFactory(); var repo = new FailingRepository(Repo());
        var updates = new List<BatchProgress>();
        await using var session = new ProductionBatchSession(factory);
        session.Progress += p => { if (p.Update?.Status == RowStatus.Generated) throw new Exception("UI observer failed"); };
        session.Progress += updates.Add;
        await session.StartAsync(new(new GeneratorSettings { LevelCount = 3 }, []), repo);
        Assert.Equal(3, factory.Inputs.Count);
        Assert.Empty(factory.Inputs[1].ExistingSignatures);
        Assert.Equal(StableSnapshot.Serialize(factory.Outputs[0]), StableSnapshot.Serialize(factory.Inputs[1].FamilyState));
        Assert.Single(factory.Inputs[2].ExistingSignatures);
        var failed = Assert.Single(updates, p => p.Update?.Status == RowStatus.SaveFailed);
        Assert.NotNull(failed.Update!.Document);
        Assert.Equal(2, updates[^1].Success); Assert.Equal(1, updates[^1].Failure); Assert.Equal(3, updates[^1].Processed);
        Assert.Equal(2, Repo().ReadAll().Count);
        var reset = new RecordingFactory(); await using var second = new ProductionBatchSession(reset);
        await second.StartAsync(new(new GeneratorSettings { StartLevelIndex = 10 }, []), Repo());
        Assert.Equal(StableSnapshot.Serialize(new LogicBlueprintFamilyUsageState()), StableSnapshot.Serialize(reset.Inputs[0].FamilyState));
        Assert.Equal(2, reset.Inputs[0].ExistingSignatures.Count);
    }
    [Fact]
    public async Task DuplicateIsRejectedAcrossBatchAndRestart()
    {
        await using (var first = new ProductionBatchSession()) await first.StartAsync(new(new GeneratorSettings(), []), Repo());
        var old = Assert.Single(Repo().ReadAll()); var factory = new RecordingFactory();
        await using (var second = new ProductionBatchSession(factory))
            await second.StartAsync(new(new GeneratorSettings { StartLevelIndex = 2 }, Repo().ReadAll()), Repo());
        Assert.Contains(old.Result.Signature, factory.Inputs[0].ExistingSignatures);
        var docs = Repo().ReadAll(); Assert.Equal(docs.Count, docs.Select(d => d.Result.Signature).Distinct().Count());
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task PauseResumesSameSearchOrCancelsWithoutSaving(bool cancel)
    {
        var factory = new ControlledFactory(); await using var session = new ProductionBatchSession(factory);
        var paused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Progress += p => { if (p.State == BatchState.Paused) paused.TrySetResult(); };
        var task = session.StartAsync(new(new GeneratorSettings(), []), Repo());
        await factory.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        session.Pause(); factory.Release.Set();
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var steps = factory.Operation!.Steps; await Task.Delay(40); Assert.Equal(steps, factory.Operation.Steps);
        Assert.False(task.IsCompleted);
        if (cancel) session.Cancel(); else session.Resume();
        await task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, factory.Creates); Assert.True(factory.Operation.Resumes > 0);
        Assert.Equal(cancel, factory.Operation.Cancelled);
        Assert.Empty(Repo().ReadAll()); // Controlled operation finishes with a deliberate generation failure.
        await session.DisposeAsync(); // Closing concurrently with Generate's finally is safe.
    }
    [Fact]
    public async Task GenerationExceptionIsCountedAndBatchContinues()
    {
        var events = new List<BatchProgress>(); await using var session = new ProductionBatchSession(new ThrowingFactory());
        session.Progress += events.Add;
        await session.StartAsync(new(new GeneratorSettings { LevelCount = 2 }, []), Repo());
        Assert.Equal(2, events[^1].Failure); Assert.Equal(2, events[^1].Processed); Assert.Equal(BatchState.Failed, events[^1].State);
        Assert.Empty(Repo().ReadAll());
    }
    private sealed class FailingRepository(DocumentRepository inner) : ILevelRepository
    {
        private int count;
        public IReadOnlyList<LevelDocument> ReadAll() => inner.ReadAll();
        public LevelDocument Commit(LevelDocument d, bool overwrite, IReadOnlySet<int>? batch = null)
        { if (++count == 1) throw new IOException("Injected save failure"); return inner.Commit(d, overwrite, batch); }
    }
    private sealed class RecordingFactory : ISearchFactory
    {
        public List<ProductionGenerationInput> Inputs = []; public List<LogicBlueprintFamilyUsageState> Outputs = [];
        public ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state)
        { Inputs.Add(input); var op = new CoreSearchFactory().Create(input, out state); Outputs.Add(state); return op; }
    }
    private sealed class ThrowingFactory : ISearchFactory
    {
        public ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state) => throw new IOException("Injected search failure");
    }
    private sealed class ControlledFactory : ISearchFactory
    {
        public TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim Release = new(); public ControlledOperation? Operation; public int Creates;
        public ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state)
        { Creates++; state = input.FamilyState; return Operation = new(this); }
    }
    private sealed class ControlledOperation(ControlledFactory factory) : ISearchOperation
    {
        public int Steps, Resumes; public bool Cancelled;
        public bool IsFinished => Steps >= 2;
        public LogicFirstGenerationResult Result => new(false, null!, null!, null!, (LogicFirstFailureCode)1, "Controlled failure", "", "", new());
        public string Stage => "Controlled";
        public void Step() { if (++Steps == 1) { factory.Entered.TrySetResult(); if (!factory.Release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException(); } }
        public void Pause() { } public void Resume() => Resumes++; public void Cancel() => Cancelled = true;
    }
}
