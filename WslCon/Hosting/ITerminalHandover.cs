namespace WslCon.Hosting;

/// <summary>Temporarily gives the real terminal to a child process (e.g. <c>wslc exec -it</c>).</summary>
public interface ITerminalHandover
{
    /// <summary>
    /// Releases the terminal (restoring its normal modes), prints <paramref name="banner"/>, runs
    /// <paramref name="action"/> and then takes the terminal back. Returns the action's exit code.
    /// </summary>
    Task<int> RunAsync(string banner, Func<Task<int>> action);
}
