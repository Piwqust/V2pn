namespace ServiceLib.Services;

public class ProcessService : IDisposable
{
    private readonly Process _process;
    private readonly Func<bool, string, Task>? _updateFunc;
    private bool _isDisposed;

    // V2pn: the last lines the process wrote. A core that will not start says why there (V2pnCoreError).
    private const int TailLines = 40;
    private readonly Queue<string> _tail = new();

    public IReadOnlyList<string> OutputTail
    {
        get
        {
            lock (_tail)
            {
                return _tail.ToList();
            }
        }
    }

    /// <summary>
    /// V2pn: waits, at most <paramref name="limit"/>, until what a process that exited had written has arrived: its
    /// last lines come after it is gone. A running process is not waited for.
    /// </summary>
    public async Task DrainOutputAsync(TimeSpan limit)
    {
        try
        {
            if (!_process.HasExited)
            {
                return;
            }
            using var cts = new CancellationTokenSource(limit);
            // Also waits for the redirected output to reach its end.
            await _process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Something still holds the pipe: what has come so far is all there is.
        }
        catch (InvalidOperationException)
        {
            // Disposed meanwhile.
        }
    }

    public int Id => _process.Id;
    public IntPtr Handle => _process.Handle;
    public bool HasExited => _process.HasExited;
    internal bool IsDisposed => _isDisposed;

    /// <summary>V2pn: a stop was asked for, so the exit that follows is not a crash.</summary>
    private readonly V2pnExitSignal _exit = new();
    public bool StopRequested => _exit.StopRequested;

    /// <summary>V2pn: the process exited on its own, not after StopAsync or Dispose. Carries the exit code.</summary>
    public event Action<int>? ExitedUnexpectedly
    {
        add => _exit.Exited += value;
        remove => _exit.Exited -= value;
    }

    public ProcessService(
        string fileName,
        string arguments,
        string workingDirectory,
        bool displayLog,
        bool redirectInput,
        Dictionary<string, string>? environmentVars,
        Func<bool, string, Task>? updateFunc)
    {
        _updateFunc = updateFunc;

        _process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardInput = redirectInput,
                RedirectStandardOutput = displayLog,
                RedirectStandardError = displayLog,
                CreateNoWindow = true,
                StandardOutputEncoding = displayLog ? Encoding.UTF8 : null,
                StandardErrorEncoding = displayLog ? Encoding.UTF8 : null,
            },
            EnableRaisingEvents = true
        };

        if (environmentVars != null)
        {
            foreach (var kv in environmentVars)
            {
                _process.StartInfo.Environment[kv.Key] = kv.Value;
            }
        }

        if (displayLog)
        {
            RegisterEventHandlers();
            // V2pn: never taken off on exit, unlike the log's handlers: a core's last lines arrive after it is gone.
            _process.OutputDataReceived += KeepTail;
            _process.ErrorDataReceived += KeepTail;
        }

        // V2pn
        _process.Exited += (s, e) =>
        {
            if (StopRequested)
            {
                return;
            }
            var code = -1;
            try
            {
                code = _process.ExitCode;
            }
            catch
            {
            }
            _exit.Report(code);
        };
    }

    public async Task StartAsync(string pwd = null)
    {
        _process.Start();

        if (_process.StartInfo.RedirectStandardOutput)
        {
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
        }

        if (_process.StartInfo.RedirectStandardInput)
        {
            using var input = _process.StandardInput;
            await input.WriteLineAsync(pwd);
        }
    }

    // V2pn: how long a process that was told to stop gets to be gone. Kill() only asks Windows to end it: the sockets it
    // listened on close when it has really gone, and a new core that starts on the same port before that finds it taken.
    private static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(3);

    /// <summary>
    /// V2pn: stops the process and waits (at most three seconds) until it is gone. True when it is; false when it was
    /// still running after the wait, so the caller does not take its port for free.
    /// </summary>
    public async Task<bool> StopAsync()
    {
        _exit.RequestStop();
        if (Exited())
        {
            return true;
        }

        try
        {
            if (_process.StartInfo.RedirectStandardOutput)
            {
                try
                {
                    _process.CancelOutputRead();
                }
                catch { }
                try
                {
                    _process.CancelErrorRead();
                }
                catch { }
            }

            try
            {
                if (Utils.IsNonWindows())
                {
                    _process.Kill(true);
                }
            }
            catch { }

            try
            {
                _process.Kill();
            }
            catch { }

            var waited = Stopwatch.StartNew();
            while (!Exited() && waited.Elapsed < ExitWait)
            {
                await Task.Delay(10);
            }
            return Exited();
        }
        catch (Exception ex)
        {
            await _updateFunc?.Invoke(true, ex.Message);
            return false;
        }
    }

    // A process that was disposed or never started counts as gone.
    private bool Exited()
    {
        try
        {
            return _process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private void KeepTail(object sender, DataReceivedEventArgs e)
    {
        if (e.Data.IsNullOrEmpty())
        {
            return;
        }
        lock (_tail)
        {
            _tail.Enqueue(e.Data!);
            while (_tail.Count > TailLines)
            {
                _tail.Dequeue();
            }
        }
    }

    private void RegisterEventHandlers()
    {
        void dataHandler(object sender, DataReceivedEventArgs e)
        {
            if (e.Data.IsNotEmpty())
            {
                _ = _updateFunc?.Invoke(false, e.Data + Environment.NewLine);
            }
        }

        _process.OutputDataReceived += dataHandler;
        _process.ErrorDataReceived += dataHandler;

        _process.Exited += (s, e) =>
        {
            try
            {
                _process.OutputDataReceived -= dataHandler;
                _process.ErrorDataReceived -= dataHandler;
            }
            catch
            {
            }
        };
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }
        _exit.RequestStop();

        try
        {
            if (!_process.HasExited)
            {
                try
                {
                    _process.CancelOutputRead();
                }
                catch { }
                try
                {
                    _process.CancelErrorRead();
                }
                catch { }

                _process.Kill();
            }

            _process.Dispose();
        }
        catch (Exception ex)
        {
            _updateFunc?.Invoke(true, ex.Message);
        }

        _isDisposed = true;
        GC.SuppressFinalize(this);
    }
}
