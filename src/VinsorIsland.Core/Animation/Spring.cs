namespace VinsorIsland.Core.Animation;

/// <summary>
/// Semi-implicit Euler spring used for all island morphing.
/// Carries velocity across retargets so interrupted animations stay organic.
/// </summary>
public sealed class Spring
{
    private double _value;
    private double _velocity;
    private double _target;
    private double _stiffness;
    private double _damping;

    public Spring(double initialValue = 0, double stiffness = 260, double damping = 26)
    {
        _value = initialValue;
        _target = initialValue;
        _stiffness = stiffness;
        _damping = damping;
    }

    public double Value => _value;
    public double Velocity => _velocity;
    public double Target => _target;
    public double Stiffness => _stiffness;
    public double Damping => _damping;

    public bool IsSettled => Math.Abs(_velocity) < 0.35 && Math.Abs(_value - _target) < 0.10;

    public void Configure(double stiffness, double damping)
    {
        _stiffness = Math.Max(1, stiffness);
        _damping = Math.Max(0.5, damping);
    }

    /// <summary>Retargets the spring. Velocity is preserved for continuity.</summary>
    public void Retarget(double target)
    {
        _target = target;
        if (Math.Abs(_value - target) < 0.05 && Math.Abs(_velocity) < 0.05)
        {
            _value = target;
            _velocity = 0;
        }
    }

    public void SnapTo(double value)
    {
        _value = value;
        _target = value;
        _velocity = 0;
    }

    public void Impulse(double velocity) => _velocity += velocity;

    /// <summary>Advances the simulation. Returns true while still moving.</summary>
    public bool Step(double deltaSeconds)
    {
        if (IsSettled)
        {
            if (_value != _target) { _value = _target; _velocity = 0; }
            return false;
        }

        var dt = Math.Clamp(deltaSeconds, 0.0005, 0.05);
        var steps = dt > 0.017 ? 2 : 1;
        var h = dt / steps;
        for (var i = 0; i < steps; i++)
        {
            var displacement = _value - _target;
            var acceleration = (-_stiffness * displacement) - (_damping * _velocity);
            _velocity += acceleration * h;
            _value += _velocity * h;
        }

        return !IsSettled;
    }
}

/// <summary>Groups the springs that define the island geometry.</summary>
public sealed class IslandMorph
{
    public Spring Width { get; } = new(300, 260, 26);
    public Spring Height { get; } = new(42, 260, 26);
    public Spring CornerRadius { get; } = new(21, 300, 30);
    public Spring ContentOpacity { get; } = new(1, 300, 34);
    public Spring PopScale { get; } = new(1, 380, 26);

    public bool Step(double dt)
    {
        var moving = false;
        moving |= Width.Step(dt);
        moving |= Height.Step(dt);
        moving |= CornerRadius.Step(dt);
        moving |= ContentOpacity.Step(dt);
        moving |= PopScale.Step(dt);
        return moving;
    }

    public void SnapAll()
    {
        Width.SnapTo(Width.Target);
        Height.SnapTo(Height.Target);
        CornerRadius.SnapTo(CornerRadius.Target);
        ContentOpacity.SnapTo(ContentOpacity.Target);
        PopScale.SnapTo(PopScale.Target);
    }

    public void Retarget(double width, double height, double cornerRadius)
    {
        Width.Retarget(width);
        Height.Retarget(height);
        CornerRadius.Retarget(cornerRadius);
    }
}
