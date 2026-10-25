using System.Collections.Concurrent;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;

namespace FarmDoku.Generator.Application;

public interface ISearchOperation
{
    bool IsFinished { get; }
    LogicFirstGenerationResult Result { get; }
    string Stage { get; }
    void Step(); void Pause(); void Resume(); void Cancel();
}
public interface ISearchFactory
{
    ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state);
}
public sealed class CoreSearchFactory : ISearchFactory
{
    public ISearchOperation Create(ProductionGenerationInput input, out LogicBlueprintFamilyUsageState state) =>
        new CoreOperation(input.CreateSearch(out state));
    private sealed class CoreOperation(LogicFirstGenerationSearch search) : ISearchOperation
    {
        public bool IsFinished => search.IsFinished;
        public LogicFirstGenerationResult Result => search.Result;
        public string Stage => search.Progress.Stage.ToString();
        public void Step() => search.Step(2);
        public void Pause() => search.Pause();
        public void Resume() => search.Resume();
        public void Cancel() => search.Cancel();
    }
}

public sealed class ProductionBatchSession : IAsyncDisposable
{
    private enum Command { Pause, Resume, Cancel }
    private readonly ConcurrentQueue<Command> commands = new();
    private readonly SemaphoreSlim wake = new(0);
    private readonly ISearchFactory factory;
    private Task? running;
    private int active, disposed;
    public event Action<BatchProgress>? Progress;
    public event Action<Exception>? NotificationError;
    public bool IsActive => Volatile.Read(ref active) == 1;
    public ProductionBatchSession(ISearchFactory? searchFactory = null) => factory = searchFactory ?? new CoreSearchFactory();

    public Task StartAsync(ProductionPlan plan, ILevelRepository repository)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.CompareExchange(ref active, 1, 0) != 0) throw new InvalidOperationException("A batch is already active.");
        var rows = plan.Rows.ToArray(); var conflicts = plan.Conflicts.ToHashSet();
        while (commands.TryDequeue(out _)) { }
        running = Task.Run(() => Run(rows, conflicts, plan.BaseSeed, plan.Overwrite, repository));
        return running;
    }
    public void Pause() => Post(Command.Pause);
    public void Resume() => Post(Command.Resume);
    public void Cancel() => Post(Command.Cancel);
    private void Post(Command command) { if (!IsActive) return; commands.Enqueue(command); wake.Release(); }
    private void Notify(BatchProgress value)
    {
        foreach (var callback in Progress?.GetInvocationList() ?? [])
        {
            try { ((Action<BatchProgress>)callback)(value); }
            catch (Exception ex) { try { NotificationError?.Invoke(ex); } catch { /* Notifications cannot change committed state. */ } }
        }
    }
    private async Task Run(PlannedRequest[] rows, HashSet<int> conflicts, int baseSeed, bool overwrite, ILevelRepository repository)
    {
        var processed = 0; var success = 0; var failure = 0; var conflictCount = 0; var cursor = -1;
        var state = BatchState.Running; var paused = false; var cancelled = false;
        ISearchOperation? search = null;
        void Emit(string stage, RowUpdate? update = null) => Notify(new(state, processed, success, failure, conflictCount, rows.Length, cursor, stage, update));
        async Task Commands()
        {
            do
            {
                while (commands.TryDequeue(out var command))
                {
                    if (command == Command.Cancel)
                    {
                        cancelled = true; paused = false; search?.Resume(); search?.Cancel(); state = BatchState.Cancelling; Emit("Cancelling");
                    }
                    else if (!cancelled)
                    {
                        paused = command == Command.Pause;
                        if (paused) search?.Pause(); else search?.Resume();
                        state = paused ? BatchState.Paused : BatchState.Running; Emit(paused ? "Paused" : "Running");
                    }
                }
                if (paused && !cancelled) await wake.WaitAsync().ConfigureAwait(false);
            } while (paused && !cancelled);
        }
        try
        {
            var existing = repository.ReadAll();
            var overwritten = overwrite ? rows.Select(r => r.LevelIndex).ToHashSet() : [];
            var signatures = existing.Where(d => !d.IsIncompleteManual && !overwritten.Contains(d.LevelIndex)).Select(d => d.GetDuplicateSignature()).ToHashSet(StringComparer.Ordinal);
            var usage = new LogicBlueprintFamilyUsageState();
            Emit("Starting");
            for (cursor = 0; cursor < rows.Length; cursor++)
            {
                await Commands(); if (cancelled) break;
                var row = rows[cursor];
                if (conflicts.Contains(row.Ordinal))
                {
                    processed++; conflictCount++; Emit("Conflict", new(row.Ordinal, RowStatus.Conflict, "Local level identity already exists.", null)); continue;
                }
                Emit("Starting request", new(row.Ordinal, RowStatus.Running, "", null));
                var input = new ProductionGenerationInput(row.BoardSize, row.TargetDifficulty, row.Seed, row.LevelIndex, row.Ordinal, signatures, usage);
                LevelDocument? document = null;
                try
                {
                    search = factory.Create(input, out usage);
                    do
                    {
                        await Commands();
                        if (cancelled) { search.Resume(); search.Cancel(); search.Step(); break; }
                        search.Step(); Emit(search.Stage);
                    } while (!search.IsFinished);
                    if (cancelled) { Emit("Cancelled", new(row.Ordinal, RowStatus.Cancelled, "Cancelled at an operation boundary.", null)); break; }
                    if (!search.Result.Success)
                    {
                        failure++; processed++;
                        Emit("Generation failed", new(row.Ordinal, RowStatus.GenerationFailed, search.Result.Failure + ": " + search.Result.FailureDetail, null,
                            DocumentCodec.Project<LogicFirstGenerationResultSnapshot>(search.Result))); continue;
                    }
                    document = LevelDocument.Create(baseSeed, rows, input, search.Result, usage);
                }
                catch (Exception ex)
                {
                    failure++; processed++; Emit("Generation failed", new(row.Ordinal, RowStatus.GenerationFailed, ex.Message, document)); continue;
                }
                finally { search = null; }
                try
                {
                    document = repository.Commit(document, overwrite, overwritten);
                }
                catch (Exception ex)
                {
                    failure++; processed++; Emit("Save failed", new(row.Ordinal, RowStatus.SaveFailed, ex.Message, document)); continue;
                }
                signatures.Add(document.GetDuplicateSignature()); success++; processed++;
                Emit("Saved", new(row.Ordinal, RowStatus.Generated, "Saved JSON and TXT in Levels", document));
            }
            state = !cancelled && failure > 0 && success == 0 ? BatchState.Failed : BatchState.Completed;
            Emit(cancelled ? "Cancelled — saved levels retained" : "Finished");
        }
        catch (Exception ex) { state = BatchState.Failed; Emit(ex.Message); }
        finally { Volatile.Write(ref active, 0); }
    }
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) { if (running != null) await running.ConfigureAwait(false); return; }
        Cancel(); if (running != null) await running.ConfigureAwait(false); wake.Dispose();
    }
}
