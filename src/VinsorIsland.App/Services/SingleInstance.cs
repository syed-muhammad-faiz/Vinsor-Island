using System.IO;
using System.IO.Pipes;
using VinsorIsland.Core.Diagnostics;

namespace VinsorIsland.App.Services;

/// <summary>Named-mutex single instance, with a named pipe for commands from later launches.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = "VinsorIsland.SingleInstance.7F3C2A";
    private const string PipeName = "VinsorIsland.Commands.7F3C2A";

    private readonly Mutex _mutex;
    private CancellationTokenSource? _cts;

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsPrimary = createdNew;
    }

    public bool IsPrimary { get; }

    public static bool SendCommand(string command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(800);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine(command);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not signal the running island: {ex.Message}");
            return false;
        }
    }

    public void StartServer(Action<string> onCommand)
    {
        if (!IsPrimary) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                    using var reader = new StreamReader(server);
                    var line = await reader.ReadLineAsync().ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(line)) onCommand(line.Trim());
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Instance pipe error: {ex.Message}");
                    try { await Task.Delay(250, token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                }
            }
        }, token);
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = null;
        try
        {
            if (IsPrimary) _mutex.ReleaseMutex();
        }
        catch
        {
        }

        _mutex.Dispose();
    }
}
