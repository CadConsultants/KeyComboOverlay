namespace KeyComboOverlay.Tests;

/// <summary>Queueing while a combination is on screen, repeat collapsing and the queue limit.</summary>
public class DisplayQueueTests
{
    private static readonly string[] CtrlC = ["Ctrl", "C"], CtrlV = ["Ctrl", "V"], AltTab = ["Alt", "Tab"];

    private static string Names(DisplayQueue q) => string.Join(" | ", q.Pending);

    [Fact]
    public void First_combination_is_queued_and_taken_for_display()
    {
        var q = new DisplayQueue();
        Assert.Equal(DisplayQueue.EnqueueResult.Queued, q.Enqueue(CtrlC, true, 20));
        Assert.Null(q.Current);

        var item = q.TakeNext();
        Assert.NotNull(item);
        Assert.Same(item, q.Current);
        Assert.Equal(CtrlC, item!.Keys);
        Assert.Equal(0, q.PendingCount);
    }

    [Fact]
    public void Combinations_are_shown_in_the_order_they_were_pressed()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.Enqueue(CtrlV, true, 20);
        q.Enqueue(AltTab, true, 20);

        Assert.Equal("Ctrl+C", q.TakeNext()!.ToString());
        Assert.Equal("Ctrl+V", q.TakeNext()!.ToString());
        Assert.Equal("Alt+Tab", q.TakeNext()!.ToString());
        Assert.Null(q.TakeNext());
    }

    [Fact]
    public void Combinations_wait_while_one_is_on_screen()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();                       // Ctrl+C on screen
        q.Enqueue(CtrlV, true, 20);
        q.Enqueue(AltTab, true, 20);

        Assert.Equal("Ctrl+C", q.Current!.ToString());
        Assert.Equal("Ctrl+V | Alt+Tab", Names(q));
    }

    [Fact]
    public void Repeat_of_the_last_waiting_combination_increments_its_counter()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();
        q.Enqueue(CtrlV, true, 20);
        Assert.Equal(DisplayQueue.EnqueueResult.CollapsedIntoPending, q.Enqueue(CtrlV, true, 20));
        Assert.Equal(DisplayQueue.EnqueueResult.CollapsedIntoPending, q.Enqueue(CtrlV, true, 20));

        Assert.Equal("Ctrl+V x3", Names(q));
    }

    [Fact]
    public void Repeat_of_the_combination_on_screen_increments_its_counter_when_nothing_waits()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();

        Assert.Equal(DisplayQueue.EnqueueResult.CollapsedIntoCurrent, q.Enqueue(CtrlC, true, 20));
        Assert.Equal(2, q.Current!.Count);
        Assert.Equal(0, q.PendingCount);
    }

    [Fact]
    public void Repeat_of_the_combination_on_screen_is_queued_if_others_are_waiting()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();
        q.Enqueue(CtrlV, true, 20);

        Assert.Equal(DisplayQueue.EnqueueResult.Queued, q.Enqueue(CtrlC, true, 20));
        Assert.Equal("Ctrl+V | Ctrl+C", Names(q));
        Assert.Equal(1, q.Current!.Count);
    }

    [Fact]
    public void Non_adjacent_repeats_are_not_collapsed()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.Enqueue(CtrlV, true, 20);
        q.Enqueue(CtrlC, true, 20);
        Assert.Equal("Ctrl+C | Ctrl+V | Ctrl+C", Names(q));
    }

    [Fact]
    public void With_collapsing_off_every_press_is_queued()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, false, 20);
        q.TakeNext();
        Assert.Equal(DisplayQueue.EnqueueResult.Queued, q.Enqueue(CtrlC, false, 20));
        Assert.Equal(DisplayQueue.EnqueueResult.Queued, q.Enqueue(CtrlC, false, 20));
        Assert.Equal("Ctrl+C | Ctrl+C", Names(q));
    }

    [Fact]
    public void When_the_queue_is_full_the_oldest_waiting_combination_is_dropped()
    {
        var q = new DisplayQueue();
        for (int i = 1; i <= 5; i++) q.Enqueue(["Ctrl", "F" + i], true, 3);
        Assert.Equal("Ctrl+F3 | Ctrl+F4 | Ctrl+F5", Names(q));
    }

    [Fact]
    public void Lowering_the_limit_trims_the_waiting_list_but_keeps_the_one_on_screen()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();
        for (int i = 1; i <= 5; i++) q.Enqueue(["Alt", "F" + i], true, 20);

        q.Trim(2);
        Assert.Equal("Alt+F4 | Alt+F5", Names(q));
        Assert.Equal("Ctrl+C", q.Current!.ToString());
    }

    [Fact]
    public void Limit_below_one_is_treated_as_one()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 0);
        q.Enqueue(CtrlV, true, 0);
        Assert.Equal("Ctrl+V", Names(q));
    }

    [Fact]
    public void Clear_removes_everything()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();
        q.Enqueue(CtrlV, true, 20);
        q.Clear();
        Assert.Null(q.Current);
        Assert.Equal(0, q.PendingCount);
    }

    [Fact]
    public void After_the_combination_on_screen_goes_a_repeat_starts_a_new_entry()
    {
        var q = new DisplayQueue();
        q.Enqueue(CtrlC, true, 20);
        q.TakeNext();
        q.ClearCurrent();
        Assert.Equal(DisplayQueue.EnqueueResult.Queued, q.Enqueue(CtrlC, true, 20));
        Assert.Equal(1, q.TakeNext()!.Count);
    }
}
