namespace MYTLNTConnectivityTester.Models
{
    public class TestSession
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string RawInput { get; set; } = string.Empty;
        public int TotalTests { get; set; }
        public int OpenCount { get; set; }
        public int ClosedCount { get; set; }
        public int TimedOutCount { get; set; }
        public List<ConnectionResultData> Results { get; set; } = new();

        /// <summary>
        /// Display-friendly summary for the history list.
        /// </summary>
        public string DisplaySummary =>
            $"{Timestamp:yyyy-MM-dd HH:mm:ss}  —  {TotalTests} tests  |  ✔ {OpenCount}  ✘ {ClosedCount}  ⏱ {TimedOutCount}";
    }

    /// <summary>
    /// Serializable version of ConnectionResult (no INotifyPropertyChanged needed for JSON).
    /// </summary>
    public class ConnectionResultData
    {
        public string IPAddress { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Timestamp { get; set; } = string.Empty;
    }

    public class TestHistory
    {
        public List<TestSession> Sessions { get; set; } = new();
    }
}
