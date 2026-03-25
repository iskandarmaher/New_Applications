using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MYTLNTConnectivityTester.Models
{
    public class ConnectionResult : INotifyPropertyChanged
    {
        private string _ipAddress = string.Empty;
        private int _port;
        private string _status = "Pending";
        private string _timestamp = string.Empty;

        public string IPAddress
        {
            get => _ipAddress;
            set { _ipAddress = value; OnPropertyChanged(); }
        }

        public int Port
        {
            get => _port;
            set { _port = value; OnPropertyChanged(); }
        }

        public string Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(); }
        }

        public string Timestamp
        {
            get => _timestamp;
            set { _timestamp = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
