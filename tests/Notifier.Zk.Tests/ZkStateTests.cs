using Notifier.MockApi;

namespace Notifier.Zk.Tests;

public class ZkStateTests
{
    private DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.FromHours(1));

    private ZkState CreateState() => new(() => _now);

    [Fact]
    public void Start_HasThreeTasksForToday()
    {
        Assert.Equal(new long[] { 101, 102, 103 }, CreateState().Get().ItemIds);
    }

    [Fact]
    public void RemoveAndAdd_GivesSameCountButNewId()
    {
        var state = CreateState();

        state.Remove(101);
        state.AddTaskForToday();

        Assert.Equal(new long[] { 102, 103, 106 }, state.Get().ItemIds);
    }

    [Fact]
    public void NextDay_ShowsTomorrowsTasks()
    {
        var state = CreateState();

        state.NextDay();

        Assert.Equal(new long[] { 104, 105 }, state.Get().ItemIds);
    }

    [Fact]
    public void ClockPassesMidnight_ShowsTomorrowsTasks()
    {
        var state = CreateState();

        _now = _now.AddDays(1);

        Assert.Equal(new long[] { 104, 105 }, state.Get().ItemIds);
    }
}