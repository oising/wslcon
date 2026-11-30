# WslCon

A text-mode UI for the `wslc` (WSL container) CLI, built with [Nexer](https://github.com/oising/Nexer).

- **Containers**: list (running or all), start, stop, restart, kill, remove, logs (with follow), inspect
  - Live CPU % and memory usage for running containers (`wslc stats`, refreshed with the list; `-` when stopped or
    when stats are unavailable), plus published ports
  - The table is responsive: columns re-flow when the window is resized/zoomed, spare width goes to NAME, IMAGE and
    PORTS, and on narrow windows CONTAINER ID, PORTS, STATUS, MEM and CPU % are dropped in that order
- **Images**: list, pull, remove, inspect
- **Networks**: list, create, remove (built-ins protected), inspect, prune
- **Volumes**: list, create (named or generated), remove, inspect, prune
- **System info**: `wslc info` + `wslc version`
- Auto-refresh every 3s (toggle per window); `Ctrl+R` refreshes the active window

```powershell
dotnet run --project WslCon                      # interactive (needs a real VT terminal)
dotnet run --project WslCon -- --session <name>  # use a specific wslc session
dotnet run --project WslCon -- --smoke --dump    # headless render check
dotnet test                                      # headless UI tests (fake wslc)
```

<img width="1852" height="1077" alt="image" src="https://github.com/user-attachments/assets/4b1613a6-616f-4636-9ea1-2b173fabcc5d" />

Keys: `F10` menu, `Ctrl+K` containers, `Ctrl+I` images, `Ctrl+N` networks, `Ctrl+U` volumes, `F6` next window, `Ctrl+W` close, `Alt+X` exit.
In the containers list, `Enter` opens logs; in images, networks and volumes, `Enter` opens inspect.
