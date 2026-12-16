using System.Diagnostics;
using System.Threading.Channels;
using Nexer.Core;
using Nexer.Hosting;
using Nexer.Input;

namespace WslCon.Hosting;

/// <summary>
/// An <see cref="ITerminalHost"/> that can hand the console over to a child process. Nexer's
/// <see cref="ConsoleTerminalHost"/> has no suspend API and its input loop would steal the child's keystrokes, so
/// this host wraps one and, for a handover, disposes it (which restores the terminal), runs the child, then starts
/// a fresh <see cref="ConsoleTerminalHost"/>. The application keeps running against this wrapper throughout:
/// frames presented while suspended are dropped and input is forwarded from whichever inner host is current.
/// </summary>
public sealed class SuspendableTerminalHost : ITerminalHost, ITerminalHandover
{
    /// <summary>A failing child that exits this quickly most likely never started; pause so its error stays visible.</summary>
    private static readonly TimeSpan QuickExit = TimeSpan.FromSeconds(5);

    private readonly ConsoleTerminalHostOptions options;
    private readonly Channel<InputEvent> input = Channel.CreateUnbounded<InputEvent>();
    private readonly Lock gate = new();
    private readonly SemaphoreSlim handover = new(1, 1);
    private ConsoleTerminalHost? inner;
    private TerminalSize size;
    private int disposed;

    private SuspendableTerminalHost(ConsoleTerminalHostOptions options)
    {
        this.options = options;
    }

    /// <inheritdoc cref="ConsoleTerminalHost.StartAsync"/>
    public static async Task<SuspendableTerminalHost> StartAsync(ConsoleTerminalHostOptions options)
    {
        var host = new SuspendableTerminalHost(options);
        await host.AttachInnerAsync().ConfigureAwait(false);
        return host;
    }

    public TerminalSize Size
    {
        get
        {
            lock (gate) return inner?.Size ?? size;
        }
    }

    public ChannelReader<InputEvent> Input => input.Reader;

    public TimeProvider Time => options.TimeProvider ?? TimeProvider.System;

    public void Present(IReadOnlyCellSurface surface, CursorState cursor)
    {
        lock (gate) inner?.Present(surface, cursor);
    }

    public async Task<int> RunAsync(string banner, Func<Task<int>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        await handover.WaitAsync().ConfigureAwait(false);
        ConsoleCancelEventHandler ignoreCtrlC = (_, e) => e.Cancel = true;
        try
        {
            ConsoleTerminalHost? current;
            lock (gate)
            {
                current = inner;
                inner = null;
                if (current is not null) size = current.Size;
            }

            if (current is null) throw new InvalidOperationException("The terminal is not available.");
            await current.DisposeAsync().ConfigureAwait(false);

            // The console is back in its normal (cooked) mode; Ctrl+C must reach the child, not end WslCon.
            Console.CancelKeyPress += ignoreCtrlC;
            Console.WriteLine(banner);
            var elapsed = Stopwatch.StartNew();
            var exitCode = await action().ConfigureAwait(false);
            if (exitCode != 0 && elapsed.Elapsed < QuickExit)
            {
                Console.Write($"[exit code {exitCode}] Press any key to return to WslCon...");
                Console.ReadKey(intercept: true);
            }

            return exitCode;
        }
        finally
        {
            Console.CancelKeyPress -= ignoreCtrlC;
            try
            {
                if (Volatile.Read(ref disposed) == 0) await AttachInnerAsync().ConfigureAwait(false);
            }
            finally
            {
                handover.Release();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        ConsoleTerminalHost? current;
        lock (gate)
        {
            current = inner;
            inner = null;
        }

        if (current is not null) await current.DisposeAsync().ConfigureAwait(false);
        input.Writer.TryComplete();
    }

    private async Task AttachInnerAsync()
    {
        var host = await ConsoleTerminalHost.StartAsync(options).ConfigureAwait(false);
        TerminalSize previous;
        bool shuttingDown;
        lock (gate)
        {
            shuttingDown = Volatile.Read(ref disposed) != 0;
            previous = size;
            if (!shuttingDown)
            {
                inner = host;
                size = host.Size;
            }
        }

        if (shuttingDown)
        {
            await host.DisposeAsync().ConfigureAwait(false);
            return;
        }

        _ = PumpAsync(host);
        if (previous != default && previous != host.Size)
        {
            input.Writer.TryWrite(new ResizeEvent(host.Size.Columns, host.Size.Rows) { Timestamp = Time.GetTimestamp() });
        }
    }

    private async Task PumpAsync(ConsoleTerminalHost host)
    {
        Exception? error = null;
        try
        {
            await foreach (var e in host.Input.ReadAllAsync().ConfigureAwait(false)) input.Writer.TryWrite(e);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        bool current;
        lock (gate) current = ReferenceEquals(inner, host);

        // An inner host that ends while still current means the terminal went away; a replaced one is a handover.
        if (current) input.Writer.TryComplete(error);
    }
}
