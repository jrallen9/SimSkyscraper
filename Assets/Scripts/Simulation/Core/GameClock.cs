namespace Game.Simulation.Core
{
    public enum DayType
    {
        WorkDay = 0,
        RestDay = 1,
    }

    /// <summary>
    /// Pure functions from a tick count to calendar values. One tick is one game minute (OD-17).
    /// Tick 0 is 00:00 on day 0.
    /// </summary>
    public static class GameClock
    {
        public const int TicksPerHour = 60;
        public const int HoursPerDay = 24;
        public const int TicksPerDay = TicksPerHour * HoursPerDay;

        public static int Minute(long tick) { return (int)(tick % TicksPerHour); }
        public static int Hour(long tick) { return (int)(tick / TicksPerHour % HoursPerDay); }
        public static int Day(long tick) { return (int)(tick / TicksPerDay); }
        public static int TickOfDay(long tick) { return (int)(tick % TicksPerDay); }

        public static DayType DayTypeOf(int day, int daysPerWeek, int workDaysPerWeek)
        {
            return day % daysPerWeek < workDaysPerWeek ? DayType.WorkDay : DayType.RestDay;
        }
    }
}
