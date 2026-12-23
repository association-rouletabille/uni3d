using System;

namespace Uni3D;

/// <summary>A value that a damped spring pulls towards a moving target: it lags, overshoots, then settles.</summary>
public sealed class Spring
{
    private const double _maxStep = 1 / 240.0;   // seconds; longer steps would make stiff springs explode

    private double _velocity;

    public double Value { get; private set; }

    /// <summary>Put the value there, at rest.</summary>
    public void Rest(double value)
    {
        Value = value;
        _velocity = 0;
    }

    /// <summary>Move for "delta" seconds. Frequency in Hz; damping: 0 = swings forever, 1 = no overshoot.</summary>
    public void Follow(double target, double frequency, double damping, double delta)
    {
        double stiffness = Math.Tau * frequency;
        int steps = (int)Math.Ceiling(delta / _maxStep);
        double step = steps > 0 ? delta / steps : 0;
        for (int i = 0; i < steps; i++)
        {
            _velocity += (stiffness * stiffness * (target - Value) - 2 * damping * stiffness * _velocity) * step;
            Value += _velocity * step;
        }
    }
}
