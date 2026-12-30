namespace PersonalProductivityIsland.Motion;

/// <summary>
/// A damped spring. Retargeting keeps the current velocity, so an animation can be
/// interrupted at any point without a visible jump.
/// </summary>
public sealed class Spring(double value)
{
    private const double Step = 1.0 / 240;
    private double _velocity;
    private double _stiffness = 200;
    private double _damping = 24;

    public double Value { get; private set; } = value;
    public double Target { get; private set; } = value;
    public bool IsSettled => Value == Target && _velocity == 0;

    /// <param name="response">Approximate duration of one oscillation, in seconds.</param>
    /// <param name="dampingRatio">1 means no overshoot; lower values bounce more.</param>
    public void MoveTo(double target, double response, double dampingRatio)
    {
        Target = target;
        var omega = 2 * Math.PI / response;
        _stiffness = omega * omega;
        _damping = 2 * dampingRatio * omega;
    }

    /// <summary>Moves straight to a value, for example while it is being dragged.</summary>
    public void Set(double value)
    {
        Target = value;
        Snap();
    }

    public void Snap()
    {
        Value = Target;
        _velocity = 0;
    }

    public void Advance(double seconds, double restThreshold)
    {
        if (IsSettled)
            return;

        for (var left = seconds; left > 0; left -= Step)
        {
            var dt = Math.Min(left, Step);
            _velocity += (_stiffness * (Target - Value) - _damping * _velocity) * dt;
            Value += _velocity * dt;
        }

        if (Math.Abs(Target - Value) < restThreshold && Math.Abs(_velocity) < restThreshold * 10)
            Snap();
    }
}
