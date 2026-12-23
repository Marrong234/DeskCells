namespace DeskCells.Tests;

public class HistoryTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void GoesBackAndForth()
    {
        var history = new History<int>(1);
        Assert.False(history.CanUndo);
        history.Record(2, null, Start);
        history.Record(3, null, Start);
        Assert.Equal(2, history.Undo());
        Assert.Equal(1, history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(2, history.Redo());
        Assert.Equal(3, history.Redo());
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void QuickChangesWithTheSameKeyAreOneStep()
    {
        var history = new History<int>(1);
        history.Record(2, "a", Start);
        history.Record(3, "a", Start.AddSeconds(0.9));
        history.Record(4, "a", Start.AddSeconds(1.8));
        history.Record(5, "b", Start.AddSeconds(1.9));
        history.Record(6, "b", Start.AddSeconds(3));
        Assert.Equal(5, history.Undo());
        Assert.Equal(4, history.Undo());
        Assert.Equal(1, history.Undo());
    }

    [Fact]
    public void ChangeAfterUndoStartsANewStepAndDropsRedo()
    {
        var history = new History<int>(1);
        history.Record(2, "a", Start);
        history.Record(3, null, Start);
        history.Undo();
        history.Record(4, "a", Start);
        Assert.False(history.CanRedo);
        Assert.Equal(2, history.Undo());
    }

    [Fact]
    public void ReplacingIsNoStep()
    {
        var history = new History<int>(1);
        history.Record(2, "a", Start);
        history.Replace(20);
        history.Record(3, "a", Start);
        Assert.Equal(20, history.Undo());
        Assert.Equal(1, history.Undo());
    }

    [Fact]
    public void ForgetsTheOldest()
    {
        var history = new History<int>(0);
        for (var i = 1; i <= 150; i++)
            history.Record(i, null, Start);
        var steps = 0;
        var last = 0;
        for (; history.CanUndo; steps++)
            last = history.Undo();
        Assert.Equal((100, 50), (steps, last));
    }
}
