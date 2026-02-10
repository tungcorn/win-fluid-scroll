using System.Diagnostics;
using static WinFluidScroll.Core.NativeMethods;

namespace WinFluidScroll.Core;

/// <summary>
/// High-performance scroll interpolation engine that transforms discrete scroll ticks 
/// into smooth, animated motion. Uses a dedicated worker thread with Stopwatch-based 
/// timing for precise deltaTime physics.
/// </summary>
public class ScrollEngine : IDisposable
{
    private readonly Models.Settings _settings;
    
    // Worker thread for animation loop
    private readonly Thread _workerThread;
    private readonly Stopwatch _stopwatch;
    private volatile bool _isRunning;
    private volatile bool _isDisposed;
    
    // Lock-free input state (written by hook thread, read by worker thread)
    private double _pendingVelocity;
    private volatile bool _pendingIsHorizontal;
    private volatile bool _hasPendingInput;
    
    // Animation state (owned exclusively by worker thread - no locking needed)
    private double _velocity;
    private double _remainder;
    private bool _isHorizontal;
    private long _lastTickTimestamp;
    
    // Acceleration tracking
    private DateTime _lastScrollTime;
    private int _consecutiveScrolls;
    private readonly object _accelerationLock = new();
    
    // Timing constants
    private const double TargetFrameTimeMs = 8.0;    // ~120 FPS target
    private const double MaxDeltaTimeMs = 50.0;      // Clamp to prevent huge jumps after pauses
    private const double VelocityThreshold = 0.3;    // Stop when velocity drops below this
    private const double BaseFriction = 0.92;        // Per-frame friction at reference frame time

    public ScrollEngine(Models.Settings settings)
    {
        _settings = settings;
        _stopwatch = new Stopwatch();
        
        _workerThread = new Thread(AnimationLoop)
        {
            Name = "ScrollEngine Worker",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        
        _isRunning = true;
        _workerThread.Start();
    }

    public void UpdateSettings(Models.Settings settings)
    {
        // Settings are read atomically, no lock needed for primitive types
        _settings.StepSize = settings.StepSize;
        _settings.AnimationTime = settings.AnimationTime;
        _settings.AccelerationDelta = settings.AccelerationDelta;
        _settings.AccelerationMax = settings.AccelerationMax;
        _settings.UseEasing = settings.UseEasing;
        _settings.SmoothHorizontal = settings.SmoothHorizontal;
        _settings.ReverseDirection = settings.ReverseDirection;
    }

    public void QueueScroll(int delta, bool isHorizontal)
    {
        // Skip horizontal smoothing if disabled
        if (isHorizontal && !_settings.SmoothHorizontal)
        {
            SendMouseWheel(delta, isHorizontal: true);
            return;
        }

        // Calculate acceleration factor
        double acceleration;
        lock (_accelerationLock)
        {
            var now = DateTime.UtcNow;
            var timeSinceLastScroll = (now - _lastScrollTime).TotalMilliseconds;
            _lastScrollTime = now;

            if (timeSinceLastScroll < _settings.AccelerationDelta)
            {
                _consecutiveScrolls = Math.Min(_consecutiveScrolls + 1, _settings.AccelerationMax * 2);
                acceleration = 1.0 + (_consecutiveScrolls * 0.3);
                acceleration = Math.Min(acceleration, _settings.AccelerationMax);
            }
            else
            {
                _consecutiveScrolls = 1;
                acceleration = 1.0;
            }
        }

        // Calculate velocity to add
        int direction = _settings.ReverseDirection ? -1 : 1;
        double scrollPerTick = _settings.StepSize;
        
        // delta is typically ±120 (WHEEL_DELTA)
        double scrollAmount = (delta / (double)WHEEL_DELTA) * scrollPerTick * direction * acceleration;
        
        // Calculate velocity for physics engine
        // Using friction: total_distance = v0 / (1 - friction)
        // So v0 = total_distance * (1 - friction)
        double friction = CalculateFriction();
        double velocityToAdd = scrollAmount * (1 - friction);
        
        // Thread-safe velocity accumulation using atomic operations
        double currentPending, newPending;
        do
        {
            currentPending = Volatile.Read(ref _pendingVelocity);
            newPending = currentPending + velocityToAdd;
        } while (Interlocked.CompareExchange(ref _pendingVelocity, newPending, currentPending) != currentPending);
        
        _pendingIsHorizontal = isHorizontal;
        _hasPendingInput = true;
    }

    private double CalculateFriction()
    {
        // Map animation time to friction
        // Longer animation = higher friction (slower decay)
        double normalizedTime = Math.Clamp(_settings.AnimationTime / 300.0, 0.3, 2.0);
        double friction = 1.0 - (1.0 - BaseFriction) / normalizedTime;
        return Math.Clamp(friction, 0.8, 0.97);
    }

    private void AnimationLoop()
    {
        _stopwatch.Start();
        _lastTickTimestamp = _stopwatch.ElapsedTicks;
        
        // Reference frame time for friction calculation (10ms = original timer interval)
        const double ReferenceFrameTimeMs = 10.0;
        
        while (_isRunning)
        {
            long currentTicks = _stopwatch.ElapsedTicks;
            double deltaTimeMs = (currentTicks - _lastTickTimestamp) * 1000.0 / Stopwatch.Frequency;
            _lastTickTimestamp = currentTicks;
            
            // Clamp deltaTime to prevent huge jumps
            deltaTimeMs = Math.Min(deltaTimeMs, MaxDeltaTimeMs);
            
            // Consume pending input (lock-free read)
            if (_hasPendingInput)
            {
                _hasPendingInput = false;
                double pendingVel = Interlocked.Exchange(ref _pendingVelocity, 0);
                _velocity += pendingVel;
                _isHorizontal = _pendingIsHorizontal;
            }
            
            // Process animation if we have velocity
            if (Math.Abs(_velocity) >= VelocityThreshold)
            {
                ProcessFrame(deltaTimeMs, ReferenceFrameTimeMs);
            }
            else if (Math.Abs(_remainder) >= 0.5)
            {
                // Send any remaining fractional amount
                int final = (int)Math.Round(_remainder);
                if (final != 0)
                {
                    SendMouseWheel(final, _isHorizontal);
                }
                _remainder = 0;
                _velocity = 0;
            }
            
            // Sleep to maintain target frame rate
            double elapsedThisFrame = (_stopwatch.ElapsedTicks - currentTicks) * 1000.0 / Stopwatch.Frequency;
            double sleepTime = TargetFrameTimeMs - elapsedThisFrame;
            
            if (sleepTime > 1.5)
            {
                Thread.Sleep((int)(sleepTime - 0.5));
            }
            else if (Math.Abs(_velocity) < VelocityThreshold && !_hasPendingInput)
            {
                // No active animation, sleep longer to save CPU
                Thread.Sleep(1);
            }
            else
            {
                // Yield to prevent busy-waiting but stay responsive
                Thread.Sleep(0);
            }
        }
    }

    private void ProcessFrame(double deltaTimeMs, double referenceFrameTimeMs)
    {
        // Store current velocity for scroll calculation
        double currentVelocity = _velocity;
        
        // Scale friction to actual frame time
        // If friction is 0.92 per 10ms, then per deltaTime it's friction^(deltaTime/10)
        double friction = CalculateFriction();
        double scaledFriction = Math.Pow(friction, deltaTimeMs / referenceFrameTimeMs);
        
        if (_settings.UseEasing)
        {
            // Exponential decay (ease-out) - scaled to deltaTime
            _velocity *= scaledFriction;
        }
        else
        {
            // Linear decay - scaled to deltaTime
            double totalFrames = _settings.AnimationTime / referenceFrameTimeMs;
            double decayPerFrame = Math.Abs(currentVelocity) / Math.Max(totalFrames, 1.0);
            double decayThisFrame = decayPerFrame * (deltaTimeMs / referenceFrameTimeMs);
            
            if (_velocity > 0)
                _velocity = Math.Max(0, _velocity - decayThisFrame);
            else
                _velocity = Math.Min(0, _velocity + decayThisFrame);
        }
        
        // Calculate scroll for this frame using trapezoidal integration
        // (more accurate than just using current or previous velocity)
        double avgVelocity = (currentVelocity + _velocity) / 2.0;
        double scrollThisFrame = avgVelocity * (deltaTimeMs / referenceFrameTimeMs);
        
        // Accumulate scroll amount
        _remainder += scrollThisFrame;
        
        // Send integer portion as scroll events
        int scrollToSend = (int)Math.Truncate(_remainder);
        if (scrollToSend != 0)
        {
            SendMouseWheel(scrollToSend, _isHorizontal);
            _remainder -= scrollToSend;
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        
        _isRunning = false;
        
        // Wait for worker thread to finish
        if (_workerThread.IsAlive)
        {
            _workerThread.Join(timeout: TimeSpan.FromMilliseconds(500));
        }
        
        _stopwatch.Stop();
        
        GC.SuppressFinalize(this);
    }
}
