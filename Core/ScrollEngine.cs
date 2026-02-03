using System.Windows.Threading;
using static WinFluidScroll.Core.NativeMethods;

namespace WinFluidScroll.Core;

/// <summary>
/// Scroll interpolation engine that transforms discrete scroll ticks into smooth, animated motion.
/// Uses physics-based approach with velocity and friction for natural feel.
/// </summary>
public class ScrollEngine
{
    private readonly Models.Settings _settings;
    private readonly DispatcherTimer _timer;
    private readonly object _lock = new();

    // Physics-based animation state
    private double _velocity;           // Current scroll velocity (pixels per frame)
    private double _remainder;          // Accumulated fractional scroll amount
    private bool _isHorizontal;
    private DateTime _lastScrollTime;
    private int _consecutiveScrolls;

    // Tuned constants for smooth feel
    private const int TimerIntervalMs = 10;     // ~100 FPS, balance between smoothness and CPU
    private const double BaseFriction = 0.92;   // Per-frame velocity decay (higher = longer scroll)
    private const double VelocityThreshold = 0.5; // Stop when velocity drops below this

    public ScrollEngine(Models.Settings settings)
    {
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Send)
        {
            Interval = TimeSpan.FromMilliseconds(TimerIntervalMs)
        };
        _timer.Tick += OnTimerTick;
    }

    public void UpdateSettings(Models.Settings settings)
    {
        lock (_lock)
        {
            _settings.StepSize = settings.StepSize;
            _settings.AnimationTime = settings.AnimationTime;
            _settings.AccelerationDelta = settings.AccelerationDelta;
            _settings.AccelerationMax = settings.AccelerationMax;
            _settings.UseEasing = settings.UseEasing;
            _settings.SmoothHorizontal = settings.SmoothHorizontal;
            _settings.ReverseDirection = settings.ReverseDirection;
        }
    }

    public void QueueScroll(int delta, bool isHorizontal)
    {
        // Skip horizontal smoothing if disabled
        if (isHorizontal && !_settings.SmoothHorizontal)
        {
            SendMouseWheel(delta, true);
            return;
        }

        lock (_lock)
        {
            var now = DateTime.UtcNow;
            var timeSinceLastScroll = (now - _lastScrollTime).TotalMilliseconds;
            _lastScrollTime = now;

            // Acceleration: faster scrolling = more velocity added
            double acceleration = 1.0;
            if (timeSinceLastScroll < _settings.AccelerationDelta)
            {
                _consecutiveScrolls = Math.Min(_consecutiveScrolls + 1, _settings.AccelerationMax * 2);
                acceleration = 1.0 + (_consecutiveScrolls * 0.3);
                acceleration = Math.Min(acceleration, _settings.AccelerationMax);
            }
            else
            {
                _consecutiveScrolls = 1;
            }

            // Calculate velocity to add based on input
            // delta is typically ±120 (WHEEL_DELTA)
            // Convert to velocity units (scroll amount per frame)
            int direction = _settings.ReverseDirection ? -1 : 1;
            double scrollPerTick = _settings.StepSize;
            
            // Calculate target total scroll for this wheel tick
            double scrollAmount = (delta / (double)WHEEL_DELTA) * scrollPerTick * direction * acceleration;
            
            // Calculate how much velocity to add to achieve this scroll over animation time
            // Using friction: total_distance = v0 / (1 - friction)
            // So v0 = total_distance * (1 - friction)
            double friction = CalculateFriction();
            double velocityToAdd = scrollAmount * (1 - friction);
            
            // Add to current velocity (allows for momentum stacking)
            _velocity += velocityToAdd;
            _isHorizontal = isHorizontal;

            // Start animation if not running
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }
    }

    private double CalculateFriction()
    {
        // Map animation time to friction
        // Longer animation = higher friction (slower decay)
        // AnimationTime 100ms -> friction ~0.85
        // AnimationTime 300ms -> friction ~0.92
        // AnimationTime 600ms -> friction ~0.96
        double normalizedTime = Math.Clamp(_settings.AnimationTime / 300.0, 0.3, 2.0);
        double friction = 1.0 - (1.0 - BaseFriction) / normalizedTime;
        return Math.Clamp(friction, 0.8, 0.97);
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        lock (_lock)
        {
            // Check if animation should stop
            if (Math.Abs(_velocity) < VelocityThreshold)
            {
                // Send any remaining fractional amount
                if (Math.Abs(_remainder) >= 1)
                {
                    int final = (int)Math.Round(_remainder);
                    if (final != 0)
                    {
                        SendMouseWheel(final, _isHorizontal);
                    }
                }
                
                _velocity = 0;
                _remainder = 0;
                _timer.Stop();
                return;
            }

            // Apply easing if enabled
            double currentVelocity = _velocity;
            if (_settings.UseEasing)
            {
                // Apply friction for ease-out effect
                double friction = CalculateFriction();
                _velocity *= friction;
            }
            else
            {
                // Linear: reduce velocity in equal steps
                double decayPerFrame = Math.Abs(_velocity) / (_settings.AnimationTime / TimerIntervalMs);
                decayPerFrame = Math.Max(decayPerFrame, 1.0);
                
                if (_velocity > 0)
                    _velocity = Math.Max(0, _velocity - decayPerFrame);
                else
                    _velocity = Math.Min(0, _velocity + decayPerFrame);
            }

            // Accumulate scroll amount
            _remainder += currentVelocity;

            // Send integer portion as scroll events
            int scrollToSend = (int)_remainder;
            if (scrollToSend != 0)
            {
                SendMouseWheel(scrollToSend, _isHorizontal);
                _remainder -= scrollToSend;
            }
        }
    }
}
