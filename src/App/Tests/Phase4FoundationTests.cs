using System.Text.Json.Nodes;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class Phase4FoundationTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FarmDokuPhase4-" + Guid.NewGuid().ToString("N"));
    private DocumentRepository Repo() => new(folder);
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    [Fact]
    public void ResizePreservesTopLeftReportsShrinkImpactAndIsOneUndoRedoAction()
    {
        var draft = new ManualLevelDraft(6, "Resize");
        draft.PaintStroke([0, 1, 6, 7], 0);
        draft.PaintStroke([5, 11, 17, 23, 29, 35], 5);
        draft.ToggleXAnswer(35);
        draft.ToggleClueX(35);
        draft.MarkSaved();

        var grow = draft.PreviewResize(7);
        Assert.Equal(0, grow.CellsRemoved);
        draft.Resize(7);
        Assert.Equal(7, draft.BoardSize);
        Assert.Equal(0, draft.RegionAt(0));
        Assert.Equal(0, draft.RegionAt(8));
        Assert.Equal(-1, draft.RegionAt(48));
        Assert.True(draft.IsDirty);
        Assert.True(draft.Undo());
        Assert.Equal(6, draft.BoardSize);
        Assert.False(draft.IsDirty);
        Assert.True(draft.Redo());
        Assert.Equal(7, draft.BoardSize);

        draft.Undo();
        var shrink = draft.PreviewResize(5);
        Assert.Equal(11, shrink.CellsRemoved);
        Assert.Equal(6, shrink.AssignedCellsRemoved);
        Assert.Equal([5], shrink.AffectedRegions);
        Assert.Equal([5], shrink.RemovedRegions);
        Assert.Equal(1, shrink.XAnswersRemoved);
        Assert.Equal(1, shrink.ClueXRemoved);

        draft.Resize(5);
        Assert.Equal(5, draft.BoardSize);
        Assert.Equal(25, draft.Snapshot().RegionIds.Length);
        Assert.Equal(0, draft.XAnswerCount);
        Assert.Equal(0, draft.ClueXCount);
        Assert.True(draft.Undo());
        Assert.Equal(6, draft.BoardSize);
        Assert.True(draft.HasXAnswer(35));
        Assert.True(draft.HasClueX(35));
    }

    [Fact]
    public void NewDraftStartsUnassignedAndSaveReopenPreservesSelectedDifficulty()
    {
        var draft = new ManualLevelDraft(5, "Difficulty");
        Assert.Equal(ManualSelectedDifficulty.Unassigned, draft.SelectedDifficulty);

        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R3);
        Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(draft.Snapshot()));

        var reopened = ManualLevelDraft.FromDocument(Assert.Single(Repo().ReadAll()));
        Assert.Equal(ManualSelectedDifficulty.R3, reopened.SelectedDifficulty);
    }

    [Fact]
    public void UnassignedDifficultyCannotCreateCompletedManualEvidence()
    {
        var draft = ValidDraft("U cannot finalize");
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.Unassigned);
        var check = ManualLevelChecker.Check(draft.Snapshot(), []);

        Assert.True(check.CanSave);
        var error = Assert.Throws<InvalidOperationException>(() => ManualLevelDocumentMapper.CreateCandidate(check));
        Assert.Equal("Select Difficulty R1–R4 before finalizing this level.", error.Message);
    }

    [Fact]
    public void SaveCandidateAlwaysRemainsDraftEvenAfterAValidFullCheck()
    {
        var draft = ValidDraft("Save draft");
        var candidate = ManualLevelDocumentMapper.CreateSaveCandidate(ManualLevelChecker.Check(draft.Snapshot(), []));

        Assert.Equal(ManualCompletionStatus.Incomplete, candidate.ManualCompletionStatus);
        Assert.NotNull(candidate.ManualDraft);
        Assert.Null(candidate.ManualEvidence);
    }

    [Fact]
    public void FinalizationUsesDesignerSelectedDifficultyRatherThanSuggestion()
    {
        var draft = ValidDraft("Selected R3");
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R3);
        var completed = ManualLevelDocumentMapper.CreateCandidate(ManualLevelChecker.Check(draft.Snapshot(), []));

        Assert.Equal(DifficultyRank.R3, completed.ManualEvidence!.Data.ActualDifficulty);
        Assert.Equal(DifficultyRank.R3, completed.ManualEvidence.Data.TargetDifficulty);
    }

    [Fact]
    public void ManualBoardSizeAcceptsFiveAndTenAndRejectsFourAndEleven()
    {
        Assert.Equal(5, new ManualLevelDraft(5, "Minimum").BoardSize);
        Assert.Equal(10, new ManualLevelDraft(10, "Maximum").BoardSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManualLevelDraft(4, "Below minimum"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManualLevelDraft(11, "Above maximum"));
    }

    [Fact]
    public void LiveValidationReportsRegionAndXUnderOverCountsAndClueSubset()
    {
        var under = new ManualLevelDraft(5, "Under").Snapshot();
        var issues = ManualLevelValidator.ValidateLive(under);
        Assert.Contains(issues, issue => issue.Code == "Region.Count" && issue.Message == "Missing 5 Regions.");
        Assert.Contains(issues, issue => issue.Code == "X.Count" && issue.Message == "Missing 5 X.");

        var over = under with
        {
            RegionIds = Enumerable.Range(0, 25).Select(index => index % 6).ToArray(),
            XAnswers = Enumerable.Range(0, 6).ToArray(), ClueX = [24]
        };
        issues = ManualLevelValidator.ValidateLive(over);
        Assert.Contains(issues, issue => issue.Code == "Region.Count" && issue.Message == "1 Region exceeds required count.");
        Assert.Contains(issues, issue => issue.Code == "X.Count" && issue.Message == "1 X exceeds required count.");
        Assert.Contains(issues, issue => issue.Code == "Clue.NotSubset");
    }

    [Fact]
    public void LiveValidationAcceptanceMatrixReportsBlockingMessagesAndAffectedLocations()
    {
        const int n = 5;
        var horizontal = Enumerable.Range(0, n * n).Select(cell => cell / n).ToArray();
        var vertical = Enumerable.Range(0, n * n).Select(cell => cell % n).ToArray();

        AssertBlocking(Snapshot(Enumerable.Repeat(-1, 25).ToArray(), []), "Region.Unassigned",
            "Every cell must belong to a Region.", Enumerable.Range(0, 25).ToArray());
        AssertBlocking(Snapshot(Enumerable.Repeat(0, 25).ToArray(), [0, 6, 12, 18, 24]), "Region.Count",
            "Missing 4 Regions.");
        AssertBlocking(Snapshot(Enumerable.Range(0, 25).Select(cell => cell % 6).ToArray(), [0, 6, 12, 18, 24]), "Region.Count",
            "1 Region exceeds required count.");
        AssertBlocking(Snapshot(horizontal, [0, 6, 12, 18]), "X.Count", "Missing 1 X.");
        AssertBlocking(Snapshot(horizontal, [0, 1, 6, 12, 18, 24]), "X.Count", "1 X exceeds required count.");
        AssertBlocking(Snapshot(horizontal, [0, 1, 7, 13, 24]), "X.RowDuplicate",
            "Row 1 contains 2 X Answers.", [0, 1]);
        AssertBlocking(Snapshot(vertical, [0, 5, 11, 17, 23]), "X.ColumnDuplicate",
            "Column A contains 2 X Answers.", [0, 5]);

        var valid = ValidDraft("Region duplicate").Snapshot();
        var permutation = FindPermutationWithDuplicateRegion(valid.RegionIds, n);
        var duplicateRegion = permutation.Select((column, row) => row * n + column).ToArray();
        var duplicateRegionId = duplicateRegion.GroupBy(cell => valid.RegionIds[cell]).First(group => group.Count() > 1).Key;
        var duplicateRegionCells = duplicateRegion.Where(cell => valid.RegionIds[cell] == duplicateRegionId).ToArray();
        AssertBlocking(valid with { XAnswers = duplicateRegion, ClueX = [] }, "X.RegionDuplicate",
            $"Region {duplicateRegionId + 1} contains {duplicateRegionCells.Length} X Answers.", duplicateRegionCells);

        var disconnected = new[]
        {
            0,1,1,1,1,
            2,2,2,2,1,
            2,3,3,3,3,
            4,4,4,4,3,
            0,4,4,4,3
        };
        AssertBlocking(Snapshot(disconnected, []), "Region.Disconnected", "Region 1 is disconnected.", [0, 20]);
        AssertBlocking(Snapshot(horizontal, [0, 6, 12, 18, 24], [1]), "Clue.NotSubset",
            "Clue X requires an X Answer in the same cell.", [1]);
    }

    [Fact]
    public void FullCheckAcceptanceMatrixReportsNoUniqueMultipleAndAuthoredMismatchStates()
    {
        const int n = 5;
        var multiple = Snapshot(Enumerable.Range(0, 25).Select(cell => cell % n).ToArray(), [0, 6, 12, 18, 24]);
        AssertFullCheckBlocked(multiple, "Exact.Multiple", "Level has multiple valid solutions.");

        var noSolutionRegions = new[]
        {
            0,0,1,1,1,
            2,2,2,2,1,
            2,3,3,3,3,
            4,4,4,4,3,
            4,4,4,4,3
        };
        AssertFullCheckBlocked(Snapshot(noSolutionRegions, [0, 6, 12, 18, 24]),
            "Exact.NoSolution", "Level has no valid solution.");

        var valid = ValidDraft("Unique solution");
        var validCheck = ManualLevelChecker.Check(valid.Snapshot(), []);
        Assert.True(validCheck.CanSave, string.Join("; ", validCheck.Issues.Select(issue => issue.Message)));
        Assert.Equal(SolutionCountStatus.Unique, validCheck.Exact!.Status);
        Assert.DoesNotContain(validCheck.Issues, issue => issue.Severity == ManualIssueSeverity.Error);

        var snapshot = valid.Snapshot();
        var shifted = snapshot.XAnswers.Select(cell => cell / n * n + (cell % n + 1) % n).Order().ToArray();
        var mismatch = ManualLevelChecker.Check(snapshot with { XAnswers = shifted, ClueX = [] }, []);
        var mismatchIssue = Assert.Single(mismatch.Issues, issue => issue.Code == "X.NotUniqueSolution");
        Assert.Equal(ManualIssueSeverity.Error, mismatchIssue.Severity);
        Assert.Equal("Authored X Answers do not match the valid solution.", mismatchIssue.Message);
        Assert.False(mismatch.CanSave);
        Assert.NotEmpty(mismatchIssue.AffectedCells!);
    }

    [Fact]
    public void StrokeRectangleUndoRedoFillEraserReplaceAndClearAreAtomicCommands()
    {
        var draft = new ManualLevelDraft(5, "Tools");
        draft.PaintStroke([0, 1, 2], 0);
        Assert.All(new[] { 0, 1, 2 }, cell => Assert.Equal(0, draft.RegionAt(cell)));
        Assert.True(draft.Undo()); Assert.All(new[] { 0, 1, 2 }, cell => Assert.Equal(-1, draft.RegionAt(cell)));
        Assert.True(draft.Redo()); Assert.All(new[] { 0, 1, 2 }, cell => Assert.Equal(0, draft.RegionAt(cell)));

        draft.RectanglePaint(6, 12, 1);
        Assert.All(new[] { 6, 7, 11, 12 }, cell => Assert.Equal(1, draft.RegionAt(cell)));
        draft.Fill(24, 2); Assert.Equal(2, draft.RegionAt(23));
        draft.EraseRegions([23, 24]); Assert.Equal(-1, draft.RegionAt(23));
        draft.ReplaceRegion(1, 3); Assert.Equal(3, draft.RegionAt(6));
        draft.ClearLayer(ManualLayer.Regions); Assert.Equal(0, draft.RegionCount);
    }

    [Fact]
    public void XAndClueRemainSynchronizedThroughUndoRedoAndClear()
    {
        var draft = new ManualLevelDraft(5, "X tools");
        Assert.Throws<InvalidOperationException>(() => draft.ToggleClueX(7));
        Assert.False(draft.HasXAnswer(7)); Assert.False(draft.HasClueX(7));
        draft.ToggleXAnswer(7); draft.ToggleClueX(7); Assert.True(draft.HasXAnswer(7)); Assert.True(draft.HasClueX(7));
        draft.ToggleXAnswer(7); Assert.False(draft.HasXAnswer(7)); Assert.False(draft.HasClueX(7));
        Assert.True(draft.Undo()); Assert.True(draft.HasXAnswer(7)); Assert.True(draft.HasClueX(7));
        Assert.True(draft.Redo()); Assert.False(draft.HasClueX(7));
        draft.ToggleXAnswer(8); draft.ToggleClueX(8); draft.ClearLayer(ManualLayer.XAnswers);
        Assert.Equal(0, draft.XAnswerCount); Assert.Equal(0, draft.ClueXCount);
    }

    [Fact]
    public void FullCheckMapsSchemaThreeManualDocumentAndRoundTripsFiveByFive()
    {
        var draft = ValidDraft("Five by five"); var check = ManualLevelChecker.Check(draft.Snapshot(), []);
        Assert.True(check.CanSave, string.Join("; ", check.Issues.Select(issue => issue.Message)));
        var candidate = ManualLevelDocumentMapper.CreateCandidate(check);
        var saved = Repo().CommitManual(candidate);
        var reopened = Assert.Single(Repo().ReadAll());
        Assert.Equal(AuthoringSource.Manual, reopened.AuthoringSource);
        Assert.Equal(5, reopened.GetData().BoardSize.x); Assert.Equal(5, reopened.ManualEvidence!.RegionDisplayColors.Count);
        Assert.Equal(Enumerable.Range(0, 5), reopened.GetData().RegionIds.Distinct().Order());
        Assert.All(reopened.ManualEvidence.RegionDisplayColors, color => Assert.Matches("^#[0-9A-F]{8}$", color));
        Assert.Equal(SolutionCountStatus.Unique, reopened.ManualEvidence.Exact.Status);
        Assert.Equal(reopened.GetDuplicateSignature(), reopened.ManualEvidence.Signature);
        Assert.Equal(DocumentCodec.Encode(saved), DocumentCodec.Encode(reopened));

        var index = new LibraryRepositoryIndex(folder).Load(); var entry = Assert.Single(index.Entries);
        Assert.Equal("Manual", entry.BlueprintFamily); Assert.Equal(5, entry.Width);
        Assert.Equal(AuthoringSource.Manual, entry.AuthoringSource);
        Assert.NotEmpty(entry.TopologySignature); Assert.NotEmpty(entry.CatSignature); Assert.Empty(entry.LogicSignature);
        _ = LibraryAnalytics.Analyze(index);
    }

    [Theory]
    [InlineData("shifted")]
    [InlineData("missing-zero")]
    [InlineData("out-of-range")]
    [InlineData("negative")]
    public void PersistedManualRegionIdsMustUseTheContiguousBoardRange(string fault)
    {
        var check = ManualLevelChecker.Check(ValidDraft("Boundary").Snapshot(), []);
        var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check));
        var node = JsonNode.Parse(DocumentCodec.Encode(saved))!.AsObject();
        var ids = node["ManualEvidence"]!["Data"]!["RegionIds"]!.AsArray();
        var n = 5;

        switch (fault)
        {
            case "shifted": for (var i = 0; i < ids.Count; i++) ids[i] = ids[i]!.GetValue<int>() + 1; break;
            case "missing-zero": for (var i = 0; i < ids.Count; i++) if (ids[i]!.GetValue<int>() == 0) ids[i] = 1; break;
            case "out-of-range": ids[0] = n; break;
            case "negative": ids[0] = -1; break;
        }

        var error = Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
        Assert.Contains("Region IDs must use the contiguous range 0..4", error.Message);
    }

    [Fact]
    public void PersistedAutoRegionIdsMustUseTheContiguousBoardRange()
    {
        var auto = GenerateAuto(1);
        var node = JsonNode.Parse(DocumentCodec.Encode(auto))!.AsObject();
        var ids = node["Result"]!["Data"]!["RegionIds"]!.AsArray();
        for (var i = 0; i < ids.Count; i++) ids[i] = ids[i]!.GetValue<int>() + 1;

        var error = Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
        Assert.Contains("Region IDs must use the contiguous range 0..5", error.Message);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("malformed")]
    [InlineData("lowercase")]
    public void PersistedManualRegionColorsMustHaveOneCanonicalEntryPerRegion(string fault)
    {
        var check = ManualLevelChecker.Check(ValidDraft("Colors boundary").Snapshot(), []);
        var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check));
        var node = JsonNode.Parse(DocumentCodec.Encode(saved))!.AsObject();
        var colors = node["ManualEvidence"]!["RegionDisplayColors"]!.AsArray();
        switch (fault)
        {
            case "short": colors.RemoveAt(colors.Count - 1); break;
            case "long": colors.Add("#010203FF"); break;
            case "malformed": colors[0] = "red"; break;
            case "lowercase": colors[0] = "#e57373ff"; break;
        }

        Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
    }

    [Fact]
    public void InvalidManualDraftCommitsReopensAndPreservesRawAuthoringState()
    {
        var source = new ManualLevelDraft(5, "Unfinished");
        source.PaintCell(0, 0); source.ToggleXAnswer(0); source.ToggleClueX(0); source.SetRegionColor(0, "#010203");
        var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(source.Snapshot()));
        var reopened = Assert.Single(Repo().ReadAll());
        var resumed = ManualLevelDraft.FromDocument(reopened).Snapshot();

        Assert.Equal(ManualCompletionStatus.Incomplete, saved.ManualCompletionStatus);
        Assert.Null(saved.ManualEvidence); Assert.NotNull(saved.ManualDraft);
        Assert.Equal(source.Snapshot().RegionIds, resumed.RegionIds);
        Assert.Equal(source.Snapshot().XAnswers, resumed.XAnswers);
        Assert.Equal(source.Snapshot().ClueX, resumed.ClueX);
        Assert.Equal(source.Snapshot().RegionDisplayColors, resumed.RegionDisplayColors);
        var renamed = Repo().RenameFile(LevelDocument.FileName(saved.LevelIndex), "Puzzle A");
        Assert.Equal(saved.LevelId, renamed.LevelId);
        Assert.Equal("Puzzle A", renamed.DisplayName);
    }

    [Fact]
    public void DraftWithXAnswerOutsideFirstRowSavesAndReopens()
    {
        var draft = new ManualLevelDraft(5, "Draft X coordinates");
        draft.ToggleXAnswer(6);
        draft.ToggleClueX(6);

        Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(draft.Snapshot()));
        var reopened = ManualLevelDraft.FromDocument(Assert.Single(Repo().ReadAll()));

        Assert.True(reopened.HasXAnswer(6));
        Assert.True(reopened.HasClueX(6));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(5, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 5)]
    public void PersistedDraftRejectsOutOfBoardXCoordinates(int row, int col)
    {
        var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Coordinates").Snapshot()));
        var node = JsonNode.Parse(DocumentCodec.Encode(saved))!.AsObject();
        node["ManualDraft"]!["XAnswers"]!.AsArray().Add(new JsonObject { ["Row"] = row, ["Col"] = col });

        Assert.Throws<InvalidDataException>(() => DocumentCodec.Decode(node.ToJsonString()));
    }

    [Fact]
    public void ValidSavePromotesIncompleteDraftToComplete()
    {
        var incomplete = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Promote").Snapshot()));
        var check = ManualLevelChecker.Check(ValidDraft("Promote").Snapshot(), Repo().ReadAll(), incomplete.LevelIndex);
        var promoted = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check), incomplete.LevelIndex);

        Assert.Equal(ManualCompletionStatus.Complete, promoted.ManualCompletionStatus);
        Assert.NotNull(promoted.ManualEvidence); Assert.Null(promoted.ManualDraft);
        Assert.Equal(incomplete.LevelId, promoted.LevelId);
        var renamed = Repo().RenameFile(LevelDocument.FileName(promoted.LevelIndex), "Finished puzzle");
        Assert.Equal(promoted.LevelId, renamed.LevelId);
        Assert.Equal("Finished puzzle", renamed.DisplayName);
    }

    [Fact]
    public void FailedFullCheckSelectsAnIncompleteSaveCandidate()
    {
        var check = ManualLevelChecker.Check(new ManualLevelDraft(5, "Still editing").Snapshot(), []);
        var candidate = ManualLevelDocumentMapper.CreateSaveCandidate(check);

        Assert.Equal(ManualCompletionStatus.Incomplete, candidate.ManualCompletionStatus);
        Assert.NotNull(candidate.ManualDraft); Assert.Null(candidate.ManualEvidence);
    }

    [Fact]
    public void LibraryIndexesIncompleteDraftButExcludesItFromProductionAnalytics()
    {
        var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Library draft").Snapshot()));
        var snapshot = new LibraryRepositoryIndex(folder).Rebuild();
        var entry = Assert.Single(snapshot.Entries);

        Assert.Equal(saved.LevelIndex, entry.LevelIndex);
        Assert.Equal(ManualCompletionStatus.Incomplete, entry.ManualCompletionStatus);
        Assert.Equal(5, entry.Width); Assert.Empty(entry.DuplicateSignature);
        Assert.Equal(0, LibraryAnalytics.Analyze(snapshot).TotalLevels);
    }

    [Fact]
    public async Task ProductionBatchSkipsIncompleteDraftSignatures()
    {
        Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Draft").Snapshot()));
        var factory = new RecordingFailureFactory();
        await using var session = new ProductionBatchSession(factory);

        await session.StartAsync(new ProductionPlan(new GeneratorSettings { StartLevelIndex = 2 }, Repo().ReadAll()), Repo());

        Assert.Equal(1, factory.Created);
    }

    [Fact]
    public void IncompleteDraftReopensPromotesAndDoesNotEnterDuplicateGroups()
    {
        var invalid = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Resume").Snapshot()));
        Assert.Empty(new LibraryRepositoryIndex(folder).Rebuild().DuplicateGroups);

        var reopened = ManualLevelDraft.FromDocument(Assert.Single(Repo().ReadAll()));
        var check = ManualLevelChecker.Check(ValidDraft(reopened.DisplayName).Snapshot(), Repo().ReadAll(), invalid.LevelIndex);
        var complete = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check), invalid.LevelIndex);

        Assert.Equal(ManualCompletionStatus.Complete, complete.ManualCompletionStatus);
        Assert.Empty(new LibraryRepositoryIndex(folder).Rebuild().DuplicateGroups);
    }

    [Fact]
    public void AutoNonR4IndexKeepsExistingR4OnlyDiversitySignatureSemantics()
    {
        Repo().Commit(GenerateAuto(1), false);
        var entry = Assert.Single(new LibraryRepositoryIndex(folder).Load().Entries);
        Assert.Empty(entry.LogicSignature); Assert.Empty(entry.TopologySignature);
        Assert.Empty(entry.CatSignature); Assert.Empty(entry.BreakthroughPattern);
    }

    [Fact]
    public void ManualSaveEnforcesNameAndContentUniquenessAndPreservesOrganizationOnEdit()
    {
        var firstDraft = ValidDraft(" Morning Board "); var firstCheck = ManualLevelChecker.Check(firstDraft.Snapshot(), []);
        var first = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(firstCheck));
        Assert.Equal("Morning Board", first.DisplayName);
        Repo().SetReviewStatus([first.LevelIndex], ReviewStatus.Approved); Repo().AddTag([first.LevelIndex], "release");

        var duplicateNameDraft = ValidDraft("morning board");
        var nameIssues = ManualLevelValidator.ValidateLive(duplicateNameDraft.Snapshot(), Repo().ReadAll());
        Assert.Contains(nameIssues, issue => issue.Code == "Name.Duplicate");

        var sameContent = ManualLevelChecker.Check(ValidDraft("Different name").Snapshot(), Repo().ReadAll());
        Assert.Contains(sameContent.Issues, issue => issue.Code == "Duplicate.Exact");
        Assert.False(sameContent.CanSave);

        var editDraft = ManualLevelDraft.FromDocument(Assert.Single(Repo().ReadAll()));
        editDraft.SetDisplayName("Edited board");
        var editCheck = ManualLevelChecker.Check(editDraft.Snapshot(), Repo().ReadAll(), editDraft.EditingLevelIndex);
        var edited = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(editCheck), editDraft.EditingLevelIndex);
        Assert.Equal(4, edited.Revision); Assert.Equal(ReviewStatus.Approved, edited.ReviewStatus);
        Assert.Equal(["release"], edited.Tags); Assert.Equal(first.CreatedUtc, edited.CreatedUtc);
    }

    [Fact]
    public void AutoDocumentCanBecomeIndependentManualCopyWithoutChangingOriginal()
    {
        var auto = GenerateAuto(9);
        var copyDraft = ManualLevelDraft.FromDocument(auto, true);
        copyDraft.SetDisplayName("Manual copy");
        var check = ManualLevelChecker.Check(copyDraft.Snapshot(), []);
        Assert.True(check.CanSave, string.Join("; ", check.Issues.Select(issue => issue.Message)));
        var copy = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check, copyDraft.OriginLevelId));
        Assert.Equal(1, copy.LevelIndex); Assert.Equal(AuthoringSource.Manual, copy.AuthoringSource);
        Assert.Equal(auto.LevelId, copy.ManualEvidence!.OriginLevelId);
        Assert.Equal(AuthoringSource.Auto, auto.AuthoringSource);
    }

    [Fact]
    public void SchemaTwoManualMarkerMigratesToRealManualEvidence()
    {
        var auto = GenerateAuto(1); var node = JsonNode.Parse(DocumentCodec.Encode(auto))!.AsObject();
        node[nameof(LevelDocument.SchemaVersion)] = 2; node.Remove(nameof(LevelDocument.ManualEvidence));
        node[nameof(LevelDocument.AuthoringSource)] = (int)AuthoringSource.Manual;
        var migrated = DocumentCodec.Decode(node.ToJsonString());
        Assert.Equal(LevelDocument.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.Equal(AuthoringSource.Manual, migrated.AuthoringSource); Assert.NotNull(migrated.ManualEvidence);
        Assert.Null(migrated.Result); Assert.Empty(migrated.Plan);
        Assert.Equal(6, migrated.ManualEvidence!.RegionDisplayColors.Count);
    }

    [Fact]
    public void ColorNormalizationAndDirtyCheckpointAreDeterministic()
    {
        Assert.Equal("#AABBCCFF", RegionColor.Normalize(" #aabbcc "));
        Assert.Equal("#AABBCC80", RegionColor.Normalize("#aabbcc80"));
        Assert.Throws<ArgumentException>(() => RegionColor.Normalize("red"));
        var draft = new ManualLevelDraft(5, "Colors"); Assert.False(draft.IsDirty);
        draft.SetRegionColor(0, "#010203"); Assert.True(draft.IsDirty);
        draft.MarkSaved(); Assert.False(draft.IsDirty);
        draft.SetDisplayName("Colors 2"); Assert.True(draft.IsDirty);
        Assert.True(draft.Undo()); Assert.False(draft.IsDirty);
    }

    [Fact]
    public void RepositoryRechecksCaseInsensitiveDisplayNameUnderItsWriteLock()
    {
        var first = Repo().Commit(GenerateAuto(1, 20260907), false);
        Repo().Commit(GenerateAuto(2, 7788, 7), false);
        Assert.Throws<InvalidDataException>(() => Repo().Rename(2, " " + first.DisplayName.ToUpperInvariant() + " "));
        Assert.Equal(LevelDocument.DefaultName(2), Repo().ReadAll().Single(document => document.LevelIndex == 2).DisplayName);
    }

    [Fact]
    public void RebuildableIndexReportsPreexistingDuplicateDisplayNames()
    {
        Directory.CreateDirectory(Path.Combine(folder, "Levels"));
        var first = GenerateAuto(1, 20260907); var second = GenerateAuto(2, 7788, 7);
        second.DisplayName = " " + first.DisplayName.ToUpperInvariant() + " ";
        File.WriteAllText(Path.Combine(folder, "Levels", LevelDocument.FileName(1)), DocumentCodec.Encode(first));
        File.WriteAllText(Path.Combine(folder, "Levels", LevelDocument.FileName(2)), DocumentCodec.Encode(second));
        var snapshot = new LibraryRepositoryIndex(folder).Rebuild();
        Assert.Contains(snapshot.Issues, issue => issue.Message.Contains("Duplicate display name", StringComparison.Ordinal));
    }

    private static ManualLevelDraft ValidDraft(string name)
    {
        const int size = 5; var limits = new SolverLimits(4_000_000, size);
        var solution = CatSolutionGenerator.Generate(size, 2, limits);
        var regions = SeededRegionGenerator.Generate(size, solution.SolutionCats, RegionStrategy.Irregular, 2, 10_000);
        Assert.Equal(SolutionGenerationStatus.Success, solution.Status); Assert.Equal(RegionGenerationStatus.Success, regions.Status);
        var draft = new ManualLevelDraft(size, name);
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R1);
        for (var region = 0; region < size; region++)
            draft.PaintStroke(Enumerable.Range(0, size * size).Where(cell => regions.RegionIds[cell] == region), region);
        foreach (var answer in solution.SolutionCats) draft.ToggleXAnswer(answer.Row * size + answer.Col);
        draft.ToggleClueX(solution.SolutionCats[0].Row * size + solution.SolutionCats[0].Col);
        return draft;
    }

    private static ManualLevelDraftSnapshot Snapshot(int[] regions, int[] answers, int[]? clues = null) =>
        new("Matrix", 5, regions, answers, clues ?? [], Enumerable.Range(0, 5).Select(LevelDocument.DefaultRegionColor).ToArray(), 0);

    private static void AssertBlocking(ManualLevelDraftSnapshot snapshot, string code, string message, int[]? affected = null)
    {
        var issue = Assert.Single(ManualLevelValidator.ValidateLive(snapshot), candidate => candidate.Code == code);
        Assert.Equal(ManualIssueSeverity.Error, issue.Severity);
        Assert.Equal(message, issue.Message);
        if (affected != null) Assert.Equal(affected.Order(), issue.AffectedCells!.Order());
        Assert.False(ManualLevelChecker.Check(snapshot, []).CanSave);
    }

    private static void AssertFullCheckBlocked(ManualLevelDraftSnapshot snapshot, string code, string message)
    {
        var check = ManualLevelChecker.Check(snapshot, []);
        var issue = Assert.Single(check.Issues, candidate => candidate.Code == code);
        Assert.Equal(ManualIssueSeverity.Error, issue.Severity);
        Assert.Equal(message, issue.Message);
        Assert.False(check.CanSave);
    }

    private static int[] FindPermutationWithDuplicateRegion(int[] regions, int n)
    {
        foreach (var permutation in Permutations(Enumerable.Range(0, n).ToArray(), 0))
            if (permutation.Select((column, row) => regions[row * n + column]).GroupBy(region => region).Count(group => group.Count() > 1) == 1)
                return permutation;
        throw new InvalidOperationException("Expected an alternate X permutation with a duplicate Region.");

        static IEnumerable<int[]> Permutations(int[] values, int start)
        {
            if (start == values.Length) { yield return values.ToArray(); yield break; }
            for (var index = start; index < values.Length; index++)
            {
                (values[start], values[index]) = (values[index], values[start]);
                foreach (var permutation in Permutations(values, start + 1)) yield return permutation;
                (values[start], values[index]) = (values[index], values[start]);
            }
        }
    }

    private static LevelDocument GenerateAuto(int index, int seed = 20260907, int size = 6)
    {
        var input = new ProductionGenerationInput(size, DifficultyRank.R1, seed, index, 0);
        var search = input.CreateSearch(out var state); while (!search.IsFinished) search.Step(2);
        Assert.True(search.Result.Success, search.Result.FailureDetail);
        return LevelDocument.Create(input.Seed, [new(0, index, size, DifficultyRank.R1, input.Seed)], input, search.Result, state);
    }

    private sealed class RecordingFailureFactory : ISearchFactory
    {
        public int Created { get; private set; }
        public ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state)
        {
            Created++; state = input.FamilyState;
            throw new InvalidOperationException("Expected test generation failure.");
        }
    }
}
