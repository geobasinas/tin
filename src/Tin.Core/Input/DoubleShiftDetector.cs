namespace Tin.Core.Input;

public enum ShiftSide { Left, Right }

/// <summary>
/// Recognises "Shift pressed and released twice quickly" from a stream of key events.
/// It is told only whether a key is Shift or not; it never sees which other key was pressed.
/// The gesture is: Shift down, up, down, up, all within <see cref="Interval"/>, with no other
/// key in between and no Shift held at the end. Typing capitals or Shift+arrow never matches,
/// because another key arrives while Shift is down.
/// </summary>
public sealed class DoubleShiftDetector(TimeSpan interval)
{
    private enum State { Idle, FirstDown, FirstUp, SecondDown, Blocked }

    private State _state;
    private long _startedAt;
    private bool _leftDown, _rightDown;

    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(300);

    public DoubleShiftDetector() : this(DefaultInterval) { }

    public TimeSpan Interval { get; set; } = interval;

    /// <summary>Feed a Shift key press. <paramref name="timestampMs"/> is any monotonic millisecond clock.</summary>
    public void OnShiftDown(ShiftSide side, long timestampMs)
    {
        var wasDown = side == ShiftSide.Left ? _leftDown : _rightDown;
        var otherDown = side == ShiftSide.Left ? _rightDown : _leftDown;
        if (side == ShiftSide.Left) _leftDown = true; else _rightDown = true;

        if (wasDown) return; // keyboard auto-repeat while held
        if (otherDown) { _state = State.Blocked; return; }

        switch (_state)
        {
            case State.FirstUp when Within(timestampMs):
                _state = State.SecondDown;
                break;
            case State.Blocked:
                break;
            default:
                _state = State.FirstDown;
                _startedAt = timestampMs;
                break;
        }
    }

    /// <summary>Feed a Shift key release. Returns true when this release completes the gesture.</summary>
    public bool OnShiftUp(ShiftSide side, long timestampMs)
    {
        if (side == ShiftSide.Left) _leftDown = false; else _rightDown = false;
        var anyDown = _leftDown || _rightDown;

        switch (_state)
        {
            case State.FirstDown when !anyDown && Within(timestampMs):
                _state = State.FirstUp;
                return false;
            case State.SecondDown when !anyDown && Within(timestampMs):
                _state = State.Idle;
                return true;
            default:
                if (!anyDown) _state = State.Idle;
                return false;
        }
    }

    /// <summary>Feed any key event that is not Shift. It cancels a gesture in progress.</summary>
    public void OnOtherKey() => _state = _leftDown || _rightDown ? State.Blocked : State.Idle;

    public void Reset()
    {
        _state = State.Idle;
        _leftDown = _rightDown = false;
    }

    private bool Within(long timestampMs)
    {
        var elapsed = timestampMs - _startedAt;
        return elapsed >= 0 && elapsed <= Interval.TotalMilliseconds;
    }
}
