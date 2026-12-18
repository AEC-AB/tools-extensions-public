using System.Diagnostics;
using IdsValidator;
using Xunit;

namespace IdsValidatorTests;

[Collection("xBim validation")]
public sealed class EngineConcurrencyTests : IDisposable
{
    private readonly string directory = Path.Join(Path.GetTempPath(), "ids-concurrency-tests", Guid.NewGuid().ToString("N"));
    private readonly string ifc;
    private readonly string ids;

    public EngineConcurrencyTests()
    {
        Directory.CreateDirectory(directory);
        ifc = Path.Join(directory, "model.ifc");
        ids = Path.Join(directory, "rules.ids");
        File.WriteAllText(ifc, """
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');
            FILE_NAME('model.ifc','2026-12-11T00:00:00',(),(),'Unit tests','Unit tests','');
            FILE_SCHEMA(('IFC4'));
            ENDSEC;
            DATA;
            #1=IFCWALL('1hqIFTRjfV6AWq_bMtnZwI',$,'Test wall',$,$,$,$,$,$);
            ENDSEC;
            END-ISO-10303-21;
            """);
        File.WriteAllText(ids, """
            <ids xmlns="http://standards.buildingsmart.org/IDS" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                 xsi:schemaLocation="http://standards.buildingsmart.org/IDS http://standards.buildingsmart.org/IDS/1.0/ids.xsd">
              <info><title>Concurrent sessions</title></info>
              <specifications><specification name="Wall name" ifcVersion="IFC4">
                <applicability minOccurs="1" maxOccurs="unbounded"><entity><name><simpleValue>IFCWALL</simpleValue></name></entity></applicability>
                <requirements><attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Test wall</simpleValue></value></attribute></requirements>
              </specification></specifications>
            </ids>
            """);
    }

    [Fact]
    public async Task Cold_cache_parallel_sessions_all_complete()
    {
        const int count = 16;
        using var start = new Barrier(count);
        var tasks = Enumerable.Range(0, count).Select(_ => Task.Factory.StartNew(async () =>
        {
            await using var session = new EngineSession();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return await ValidationService.ValidateAsync(ifc, ids, session, CancellationToken.None);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap()).ToArray();
        var reports = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.All(reports, report =>
        {
            Assert.True(report.Status == "passed", string.Join("; ", report.Errors.Select(e => e.Code + ": " + e.Message)));
            Assert.True(report.Complete);
            Assert.Equal(1, report.PassedChecks);
            Assert.Equal(report.IfcSha256Before, report.IfcSha256After);
            Assert.Equal(report.IdsSha256Before, report.IdsSha256After);
        });
    }

    [Fact]
    public async Task Concurrent_sessions_are_verified_with_a_fresh_process_cache()
    {
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        info.ArgumentList.Add("vstest");
        info.ArgumentList.Add(typeof(EngineConcurrencyTests).Assembly.Location);
        info.ArgumentList.Add("/TestCaseFilter:FullyQualifiedName=IdsValidatorTests.EngineConcurrencyTests.Cold_cache_parallel_sessions_all_complete");
        info.ArgumentList.Add("/ResultsDirectory:" + directory);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start the isolated C# test process.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try { await process.WaitForExitAsync(deadline.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        var output = await stdout + await stderr;
        Assert.True(process.ExitCode == 0, output);
    }

    [Fact]
    public async Task Waiting_validation_cancels_without_releasing_another_operation_or_blocking_later_sessions()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = XbimExecutionGate.RunAsync(async () =>
        {
            entered.SetResult();
            await release.Task;
            return true;
        }, CancellationToken.None);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            await using var waitingSession = new EngineSession();
            using var cancel = new CancellationTokenSource();
            var waiting = ValidationService.ValidateAsync(ifc, ids, waitingSession, cancel.Token);
            Assert.False(waiting.IsCompleted);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.False(active.IsCompleted);
            await using var nextSession = new EngineSession();
            var next = ValidationService.ValidateAsync(ifc, ids, nextSession, CancellationToken.None);
            Assert.False(next.IsCompleted);
            release.SetResult();
            Assert.True(await active);
            var report = await next.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("passed", report.Status);
            Assert.Empty(report.Errors);
        }
        finally
        {
            release.TrySetResult();
            await active;
        }
    }

    [Fact]
    public async Task A_failed_engine_operation_releases_the_shared_gate()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => XbimExecutionGate.RunAsync<bool>(
            () => throw new InvalidDataException("Test engine failure"), CancellationToken.None));
        await using var session = new EngineSession();
        var report = await ValidationService.ValidateAsync(ifc, ids, session, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("passed", report.Status);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
