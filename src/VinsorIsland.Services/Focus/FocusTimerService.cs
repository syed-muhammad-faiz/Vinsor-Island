using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;

namespace VinsorIsland.Services.Focus;

/// <summary>Pomodoro-style focus timer with work/break cycling, driven by wall-clock deadlines.</summary>
public sealed class FocusTimerService : IFocusTimerService
{
    private readonly object _gate = new();
    private System.Threading.Timer? _timer;
    private int _workMinutes = 25;
    private int _breakMinutes = 5;
    private FocusPhase _phase = FocusPhase.Idle;
    private bool _running;
    private DateTime _deadlineUtc;
    private TimeSpan _phaseDuration;
    private TimeSpan _remaining;
    private int _completed;
    private bool _disposed;

    public FocusSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                var remaining = _running
                    ? Max(TimeSpan.Zero, _deadlineUtc - DateTime.UtcNow)
                    : _remaining;
                return new FocusSnapshot
                {
                    Phase = _phase,
                    IsRunning = _running,
                    Remaining = remaining,
                    PhaseDuration = _phaseDuration,
                    CompletedWorkSessions = _completed
                };
            }
        }
    }

    public bool IsActive
    {
        get { lock (_gate) return _phase != FocusPhase.Idle || _running; }
    }

    public event EventHandler<FocusSnapshot>? Updated;
    public event EventHandler<FocusSnapshot>? PhaseCompleted;

    public void ApplyDurations(int workMinutes, int breakMinutes)
    {
        lock (_gate)
        {
            _workMinutes = Math.Clamp(workMinutes, 1, 180);
            _breakMinutes = Math.Clamp(breakMinutes, 1, 60);
            if (_phase == FocusPhase.Idle && !_running)
            {
                _phaseDuration = TimeSpan.FromMinutes(_workMinutes);
                _remaining = _phaseDuration;
            }
        }
        EmitUpdated();
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_running) return;
            if (_phase == FocusPhase.Idle || _remaining <= TimeSpan.Zero)
            {
                _phase = FocusPhase.Work;
                _phaseDuration = TimeSpan.FromMinutes(_workMinutes);
                _remaining = _phaseDuration;
            }
            _deadlineUtc = DateTime.UtcNow + _remaining;
            _running = true;
        }
        EnsureTimer();
        EmitUpdated();
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (!_running) return;
            _remaining = Max(TimeSpan.Zero, _deadlineUtc - DateTime.UtcNow);
            _running = false;
        }
        EmitUpdated();
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (_running || _phase == FocusPhase.Idle) return;
            _deadlineUtc = DateTime.UtcNow + _remaining;
            _running = true;
        }
        EnsureTimer();
        EmitUpdated();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _phase = FocusPhase.Idle;
            _running = false;
            _phaseDuration = TimeSpan.FromMinutes(_workMinutes);
            _remaining = _phaseDuration;
        }
        EmitUpdated();
    }

    private void EnsureTimer()
    {
        if (_disposed) return;
        _timer ??= new System.Threading.Timer(_ => Tick(), null, 300, 300);
    }

    private void Tick()
    {
        FocusSnapshot? completed = null;
        try
        {
            lock (_gate)
            {
                if (!_running || _disposed) return;
                if (DateTime.UtcNow >= _deadlineUtc)
                {
                    // Phase finished; snapshot of the finished phase.
                    var finishedPhase = _phase;
                    if (finishedPhase == FocusPhase.Work) _completed++;
                    completed = new FocusSnapshot
                    {
                        Phase = finishedPhase,
                        IsRunning = false,
                        Remaining = TimeSpan.Zero,
                        PhaseDuration = _phaseDuration,
                        CompletedWorkSessions = _completed
                    };

                    _phase = finishedPhase == FocusPhase.Work ? FocusPhase.Break : FocusPhase.Work;
                    _phaseDuration = TimeSpan.FromMinutes(_phase == FocusPhase.Work ? _workMinutes : _breakMinutes);
                    _deadlineUtc = DateTime.UtcNow + _phaseDuration;
                    _remaining = _phaseDuration;
                    _running = true;
                }
            }

            if (completed != null) PhaseCompleted?.Invoke(this, completed);
            EmitUpdated();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Focus tick failed: {ex.Message}");
        }
    }

    private void EmitUpdated()
    {
        Updated?.Invoke(this, Current);
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
    }
}
