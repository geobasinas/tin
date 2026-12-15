using Tin.Core.Input;

namespace Tin.Tests;

public class DoubleShiftDetectorTests
{
    private const ShiftSide L = ShiftSide.Left, R = ShiftSide.Right;
    private readonly DoubleShiftDetector _d = new(TimeSpan.FromMilliseconds(300));

    private bool Tap(ShiftSide side, long down, long up)
    {
        _d.OnShiftDown(side, down);
        return _d.OnShiftUp(side, up);
    }

    [Fact]
    public void Two_quick_taps_fire_on_the_second_release()
    {
        Assert.False(Tap(L, 0, 60));
        _d.OnShiftDown(L, 150);
        Assert.True(_d.OnShiftUp(L, 220));
    }

    [Fact]
    public void Either_shift_key_counts()
    {
        Assert.False(Tap(L, 0, 50));
        Assert.True(Tap(R, 120, 180));
    }

    [Fact]
    public void A_single_tap_does_not_fire()
    {
        Assert.False(Tap(L, 0, 60));
    }

    [Fact]
    public void Taps_slower_than_the_interval_do_not_fire()
    {
        Assert.False(Tap(L, 0, 60));
        Assert.False(Tap(L, 400, 460));
    }

    [Fact]
    public void The_whole_gesture_must_finish_inside_the_interval()
    {
        Assert.False(Tap(L, 0, 60));
        Assert.False(Tap(L, 200, 301));
    }

    [Fact]
    public void A_slow_second_tap_starts_a_new_gesture()
    {
        Assert.False(Tap(L, 0, 60));
        Assert.False(Tap(L, 500, 560));
        Assert.True(Tap(L, 620, 680));
    }

    [Fact]
    public void Typing_a_capital_letter_does_not_fire()
    {
        _d.OnShiftDown(L, 0);
        _d.OnOtherKey(); // letter down
        _d.OnOtherKey(); // letter up
        Assert.False(_d.OnShiftUp(L, 80));
        _d.OnShiftDown(L, 120);
        _d.OnOtherKey();
        _d.OnOtherKey();
        Assert.False(_d.OnShiftUp(L, 200));
    }

    [Fact]
    public void Two_capitals_typed_with_separate_shift_presses_do_not_fire()
    {
        _d.OnShiftDown(L, 0);
        _d.OnOtherKey();
        Assert.False(_d.OnShiftUp(L, 50));
        Assert.False(Tap(L, 100, 150));
    }

    [Fact]
    public void Shift_arrow_selection_does_not_fire()
    {
        _d.OnShiftDown(L, 0);
        for (var i = 0; i < 5; i++) _d.OnOtherKey();
        Assert.False(_d.OnShiftUp(L, 250));
        Assert.False(Tap(L, 260, 290));
    }

    [Fact]
    public void A_key_between_the_taps_cancels()
    {
        Assert.False(Tap(L, 0, 50));
        _d.OnOtherKey();
        Assert.False(Tap(L, 100, 150));
    }

    [Fact]
    public void A_key_during_the_second_tap_cancels()
    {
        Assert.False(Tap(L, 0, 50));
        _d.OnShiftDown(L, 100);
        _d.OnOtherKey();
        Assert.False(_d.OnShiftUp(L, 150));
    }

    [Fact]
    public void Holding_shift_does_not_fire()
    {
        Assert.False(Tap(L, 0, 50));
        _d.OnShiftDown(L, 100);
        _d.OnShiftDown(L, 600); // auto-repeat
        Assert.False(_d.OnShiftUp(L, 900));
    }

    [Fact]
    public void Auto_repeat_inside_the_interval_is_ignored()
    {
        _d.OnShiftDown(L, 0);
        _d.OnShiftDown(L, 30);
        Assert.False(_d.OnShiftUp(L, 60));
        _d.OnShiftDown(L, 120);
        _d.OnShiftDown(L, 150);
        Assert.True(_d.OnShiftUp(L, 180));
    }

    [Fact]
    public void Both_shifts_held_together_do_not_fire()
    {
        _d.OnShiftDown(L, 0);
        _d.OnShiftDown(R, 20);
        Assert.False(_d.OnShiftUp(L, 60));
        Assert.False(_d.OnShiftUp(R, 80));
        Assert.False(Tap(L, 100, 140));
    }

    [Fact]
    public void Fires_only_when_no_shift_is_still_held()
    {
        Assert.False(Tap(L, 0, 40));
        _d.OnShiftDown(L, 80);
        _d.OnShiftDown(R, 100);
        Assert.False(_d.OnShiftUp(L, 120));
        Assert.False(_d.OnShiftUp(R, 140));
    }

    [Fact]
    public void Works_again_after_firing_and_three_taps_fire_once()
    {
        Assert.False(Tap(L, 0, 40));
        Assert.True(Tap(L, 80, 120));
        Assert.False(Tap(L, 160, 200));
        Assert.True(Tap(L, 240, 280));
    }

    [Fact]
    public void Interval_is_configurable()
    {
        _d.Interval = TimeSpan.FromMilliseconds(600);
        Assert.False(Tap(L, 0, 100));
        Assert.True(Tap(L, 400, 550));
    }

    [Fact]
    public void Clock_going_backwards_does_not_fire()
    {
        Assert.False(Tap(L, 1000, 1050));
        Assert.False(Tap(L, 10, 20));
    }
}
