using System.Collections.ObjectModel;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using ClosedXML.Excel;
using Microsoft.Win32;
using MYTLNTConnectivityTester.Models;

namespace MYTLNTConnectivityTester
{
    public partial class MainWindow : Window
    {
        private ObservableCollection<ConnectionResult> _results = new();
        private CancellationTokenSource? _cts;
        private bool _isRunning = false;
        private const int TimeoutMs = 3000;
        private const int MaxConcurrency = 50;
        private readonly string _historyFilePath;
        private TestHistory _testHistory = new();

        public MainWindow()
        {
            InitializeComponent();
            ResultsDataGrid.ItemsSource = _results;

            // History file next to the executable
            var appDir = AppDomain.CurrentDomain.BaseDirectory;
            _historyFilePath = Path.Combine(appDir, "test_history.json");
            LoadHistory();

            // Generate the sample firewall template requested by user
            GenerateSampleTemplate(appDir);

            // Set placeholder text
            InputTextBox.Text = "192.168.1.1:80\n10.0.0.1, 443\n172.16.0.1:22-25";
            InputTextBox.GotFocus += (s, e) =>
            {
                if (InputTextBox.Text.StartsWith("192.168.1.1"))
                    InputTextBox.Clear();
            };
        }

        #region History Persistence

        private void LoadHistory()
        {
            try
            {
                if (File.Exists(_historyFilePath))
                {
                    var json = File.ReadAllText(_historyFilePath);
                    _testHistory = JsonSerializer.Deserialize<TestHistory>(json) ?? new TestHistory();
                }
            }
            catch
            {
                _testHistory = new TestHistory();
            }
        }

        private void SaveHistory()
        {
            try
            {
                var json = JsonSerializer.Serialize(_testHistory, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_historyFilePath, json);
            }
            catch (Exception ex)
            {
                StatusText.Text = $"⚠ Failed to save history: {ex.Message}";
            }
        }

        private void SaveSession(string rawInput)
        {
            var session = new TestSession
            {
                Timestamp = DateTime.Now,
                RawInput = rawInput,
                TotalTests = _results.Count,
                OpenCount = _results.Count(r => r.Status == "Open"),
                ClosedCount = _results.Count(r => r.Status == "Closed"),
                TimedOutCount = _results.Count(r => r.Status == "Timed Out" || r.Status == "Error"),
                Results = _results.Select(r => new ConnectionResultData
                {
                    IPAddress = r.IPAddress,
                    Port = r.Port,
                    Status = r.Status,
                    Timestamp = r.Timestamp
                }).ToList()
            };

            _testHistory.Sessions.Add(session);

            // Keep last 100 sessions to avoid unbounded growth
            if (_testHistory.Sessions.Count > 100)
                _testHistory.Sessions = _testHistory.Sessions
                    .OrderByDescending(s => s.Timestamp)
                    .Take(100)
                    .ToList();

            SaveHistory();
        }

        private void SaveHistoryJson(string json)
        {
            try
            {
                File.WriteAllText(_historyFilePath, json);
                // Reload in-memory copy
                _testHistory = JsonSerializer.Deserialize<TestHistory>(json) ?? new TestHistory();
            }
            catch { }
        }

        #endregion

        #region Sample Template Generation

        private void GenerateSampleTemplate(string appDir)
        {
            var templatePath = Path.Combine(appDir, "MYTLNT_Firewall_Template.xlsx");
            if (File.Exists(templatePath)) return;

            try
            {
                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("Firewall Rules");

                // Headers matching user's exact format
                worksheet.Cell(1, 1).Value = "Destination host";
                worksheet.Cell(1, 2).Value = "Destination IP";
                worksheet.Cell(1, 3).Value = "Port_From";
                worksheet.Cell(1, 4).Value = "Ports_To";
                
                var headerRange = worksheet.Range("A1:D1");
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.CornflowerBlue;
                headerRange.Style.Font.FontColor = XLColor.White;

                // Typical fragmented data matching the image
                worksheet.Cell(2, 3).Value = "22";
                worksheet.Cell(3, 3).Value = "9080";
                worksheet.Cell(4, 3).Value = "9081";
                
                // IP at bottom of the stack like the image
                worksheet.Cell(5, 1).Value = "baw-ecmsit";
                worksheet.Cell(5, 2).Value = "10.211.13.35";
                worksheet.Cell(5, 3).Value = "9048";
                
                // Text noise that should be ignored
                worksheet.Cell(6, 1).Value = "datacap";
                worksheet.Cell(6, 2).Value = "10.211.13.37";
                worksheet.Cell(6, 3).Value = "Windows Remote Desktop port";
                worksheet.Cell(7, 3).Value = "3389";
                
                // Port Ranges
                worksheet.Cell(9, 1).Value = "DR1_dev_BAW_1";
                worksheet.Cell(9, 2).Value = "10.11.91.160";
                worksheet.Cell(9, 3).Value = "9043";
                worksheet.Cell(9, 4).Value = "9055"; // Maps to 9043-9055
                worksheet.Cell(10, 3).Value = "9443";
                worksheet.Cell(10, 4).Value = "9455"; // Maps to 9443-9455

                worksheet.Columns().AdjustToContents();
                workbook.SaveAs(templatePath);
            }
            catch { }
        }

        #endregion

        /// <summary>
        /// Parses a list of IP:Port pairs from a multi-line string.
        /// Supports formats: "IP:Port", "IP, Port", "IP Port"
        /// Also supports port ranges: "IP:StartPort-EndPort", "IP, 80-90"
        /// </summary>
        private List<(string ip, int port)> ParseInput(string input)
        {
            var pairs = new List<(string ip, int port)>();
            var lines = input.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line)) continue;

                string? ip = null;
                string? portPart = null;
                bool parsed = false;

                // Pattern: IP:PortOrRange
                var match = Regex.Match(line, @"^([^:,\s]+)\s*[:]\s*(.+)$");
                if (match.Success)
                {
                    ip = match.Groups[1].Value.Trim();
                    portPart = match.Groups[2].Value.Trim();
                    parsed = true;
                }

                // Pattern: IP, PortOrRange
                if (!parsed)
                {
                    match = Regex.Match(line, @"^([^,]+)\s*,\s*(.+)$");
                    if (match.Success)
                    {
                        ip = match.Groups[1].Value.Trim();
                        portPart = match.Groups[2].Value.Trim();
                        parsed = true;
                    }
                }

                // Pattern: IP<whitespace>PortOrRange
                if (!parsed)
                {
                    var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2)
                    {
                        ip = parts[0].Trim();
                        portPart = parts[^1].Trim();
                        parsed = true;
                    }
                }

                if (parsed && !string.IsNullOrEmpty(ip) && !string.IsNullOrEmpty(portPart))
                {
                    // Check if portPart is a range (e.g., "80-90")
                    var rangeMatch = Regex.Match(portPart, @"^(\d+)\s*-\s*(\d+)$");
                    if (rangeMatch.Success)
                    {
                        if (int.TryParse(rangeMatch.Groups[1].Value, out int startPort) &&
                            int.TryParse(rangeMatch.Groups[2].Value, out int endPort))
                        {
                            // Ensure valid range
                            if (startPort > endPort) (startPort, endPort) = (endPort, startPort);

                            // Cap range to prevent accidental massive expansions
                            int rangeSize = endPort - startPort + 1;
                            if (rangeSize > 1000)
                            {
                                endPort = startPort + 999;
                            }

                            for (int p = startPort; p <= endPort; p++)
                            {
                                if (p > 0 && p <= 65535)
                                    pairs.Add((ip, p));
                            }
                        }
                    }
                    else if (int.TryParse(portPart, out int port) && port > 0 && port <= 65535)
                    {
                        pairs.Add((ip, port));
                    }
                }
            }

            return pairs;
        }

        /// <summary>
        /// Tests TCP connectivity to a given IP and port with a timeout.
        /// </summary>
        private async Task<ConnectionResult> TestConnectionAsync(string ip, int port, CancellationToken cancellation)
        {
            var result = new ConnectionResult
            {
                IPAddress = ip,
                Port = port,
                Status = "Pending",
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            try
            {
                using var client = new TcpClient();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                timeoutCts.CancelAfter(TimeoutMs);

                await client.ConnectAsync(ip, port, timeoutCts.Token);
                result.Status = "Open";
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                result.Status = "Timed Out";
            }
            catch (OperationCanceledException)
            {
                result.Status = "Cancelled";
            }
            catch (SocketException)
            {
                result.Status = "Closed";
            }
            catch (Exception)
            {
                result.Status = "Error";
            }

            result.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return result;
        }

        /// <summary>
        /// Handles the "Run Tests" button click.
        /// </summary>
        private async void TestButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                // Cancel running tests
                _cts?.Cancel();
                TestButton.Content = "▶  Run Tests";
                _isRunning = false;
                StatusText.Text = "Tests cancelled.";
                ProgressBar.Visibility = Visibility.Collapsed;
                return;
            }

            var input = InputTextBox.Text;
            var pairs = ParseInput(input);

            if (pairs.Count == 0)
            {
                MessageBox.Show(
                    "No valid IP:Port pairs found.\n\nSupported formats:\n• 192.168.1.1:80\n• 10.0.0.1, 443\n• 172.16.0.1 22\n• 10.0.0.1:80-90 (port range)",
                    "Input Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            // Setup UI state
            _isRunning = true;
            _cts = new CancellationTokenSource();
            _results.Clear();
            TestButton.Content = "⏹  Stop Tests";
            ImportExcelButton.IsEnabled = false;
            ClearButton.IsEnabled = false;
            ProgressBar.Value = 0;
            ProgressBar.Visibility = Visibility.Visible;
            StatusText.Text = $"Testing {pairs.Count} connections...";
            UpdateStats();

            try
            {
                int completed = 0;
                var semaphore = new SemaphoreSlim(MaxConcurrency);

                var tasks = pairs.Select(async pair =>
                {
                    await semaphore.WaitAsync(_cts.Token);
                    try
                    {
                        var result = await TestConnectionAsync(pair.ip, pair.port, _cts.Token);

                        // Update UI on dispatcher thread
                        await Dispatcher.InvokeAsync(() =>
                        {
                            _results.Add(result);
                            completed++;
                            ProgressBar.Value = (double)completed / pairs.Count * 100;
                            StatusText.Text = $"Testing... {completed}/{pairs.Count} completed";
                            UpdateStats();
                        });
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);

                await Dispatcher.InvokeAsync(() =>
                {
                    StatusText.Text = $"✅ Completed — {pairs.Count} connections tested.";
                    SaveSession(input);
                });
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "Tests cancelled by user.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An error occurred:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isRunning = false;
                TestButton.Content = "▶  Run Tests";
                ImportExcelButton.IsEnabled = true;
                ClearButton.IsEnabled = true;
                ProgressBar.Visibility = Visibility.Collapsed;
                UpdateStats();
            }
        }

        /// <summary>
        /// Handles the "Import Excel" button click.
        /// Uses ClosedXML to read IP Address and Port columns.
        /// </summary>
        private void ImportExcelButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Import Excel File",
                Filter = "Excel Files|*.xlsx;*.xls|All Files|*.*",
                Multiselect = false
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                using var workbook = new XLWorkbook(dialog.FileName);
                var worksheet = workbook.Worksheets.First();
                var rows = worksheet.RangeUsed()?.RowsUsed();

                if (rows == null)
                {
                    MessageBox.Show("The selected Excel file appears to be empty.", "Import Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Find column indices by header name
                int ipCol = -1, portFromCol = -1, portToCol = -1;
                var headerRow = rows.First();

                for (int col = 1; col <= headerRow.CellCount(); col++)
                {
                    var headerValue = headerRow.Cell(col).GetString().Trim().ToLower();
                    if (headerValue.Contains("ip") || headerValue.Contains("address"))
                        ipCol = col;
                    else if (headerValue == "port" || headerValue.Contains("port_from") || headerValue == "ports")
                        portFromCol = col;
                    else if (headerValue.Contains("port_to") || headerValue.Contains("ports_to"))
                        portToCol = col;
                }

                if (ipCol == -1 || portFromCol == -1)
                {
                    // If no headers found, assume first two columns
                    ipCol = 1;
                    portFromCol = 2;
                }

                var sb = new StringBuilder();
                int importedCount = 0;
                string lastSeenIp = "";

                // Skip header if it contains obvious text, else parse first row too
                bool isHeader(string val) => Regex.IsMatch(val, @"[a-zA-Z]");
                var dataRows = isHeader(headerRow.Cell(ipCol).GetString()) ? rows.Skip(1) : rows;

                foreach (var row in dataRows)
                {
                    var ip = row.Cell(ipCol).GetString().Trim();
                    if (!string.IsNullOrEmpty(ip) && Regex.IsMatch(ip, @"[0-9a-zA-Z]"))
                    {
                        lastSeenIp = ip; // Carry forward for merged cells / blank rows
                    }

                    var portFromRaw = row.Cell(portFromCol).GetString();
                    
                    if (string.IsNullOrEmpty(lastSeenIp) || string.IsNullOrWhiteSpace(portFromRaw))
                        continue; // Skip noise

                    var portFromParts = portFromRaw.Split(new[] { '\r', '\n', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    var portToParts = portToCol != -1 ? row.Cell(portToCol).GetString().Split(new[] { '\r', '\n', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();

                    for (int i = 0; i < portFromParts.Length; i++)
                    {
                        var pFrom = Regex.Replace(portFromParts[i], @"[^\d\-]", "");
                        if (string.IsNullOrEmpty(pFrom)) continue;

                        var pTo = (i < portToParts.Length) ? Regex.Replace(portToParts[i], @"[^\d\-]", "") : "";

                        string finalPort = pFrom;
                        if (!string.IsNullOrEmpty(pTo) && pTo != pFrom)
                        {
                            finalPort = $"{pFrom}-{pTo}";
                        }

                        sb.AppendLine($"{lastSeenIp}:{finalPort}");
                        importedCount++;
                    }
                }

                if (importedCount > 0)
                {
                    // Clear placeholder if present
                    if (InputTextBox.Text.StartsWith("192.168.1.1"))
                        InputTextBox.Clear();

                    if (!string.IsNullOrEmpty(InputTextBox.Text) && !InputTextBox.Text.EndsWith("\n"))
                        InputTextBox.AppendText("\n");

                    InputTextBox.AppendText(sb.ToString());
                    StatusText.Text = $"📂 Imported {importedCount} ports/ranges from Excel.";
                }
                else
                {
                    MessageBox.Show("No valid data found in the Excel file.\n\nExpected columns: 'Destination IP', 'Port_From', and optionally 'Ports_To'.",
                        "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to read Excel file:\n{ex.Message}", "Import Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Exports results to CSV.
        /// </summary>
        private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
        {
            if (_results.Count == 0)
            {
                MessageBox.Show("No results to export.", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Export Results to CSV",
                Filter = "CSV Files|*.csv",
                FileName = $"MYTLNT_Results_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("IP Address,Port,Status,Timestamp");

                foreach (var result in _results)
                {
                    sb.AppendLine($"\"{result.IPAddress}\",{result.Port},\"{result.Status}\",\"{result.Timestamp}\"");
                }

                File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
                StatusText.Text = $"💾 Exported {_results.Count} results to CSV.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export CSV:\n{ex.Message}", "Export Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Exports the IP:Port pairs from the textbox to an Excel file using ClosedXML.
        /// </summary>
        private void ExportExcelButton_Click(object sender, RoutedEventArgs e)
        {
            var pairs = ParseInput(InputTextBox.Text);

            if (pairs.Count == 0)
            {
                MessageBox.Show("No valid IP:Port pairs in the input textbox to export.",
                    "Export", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Export Input to Excel",
                Filter = "Excel Files|*.xlsx",
                FileName = $"MYTLNT_Input_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("IP Addresses");

                // Style the header row
                worksheet.Cell(1, 1).Value = "IP Address";
                worksheet.Cell(1, 2).Value = "Port";

                var headerRange = worksheet.Range("A1:B1");
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#161B22");
                headerRange.Style.Font.FontColor = XLColor.White;
                headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Write data
                for (int i = 0; i < pairs.Count; i++)
                {
                    worksheet.Cell(i + 2, 1).Value = pairs[i].ip;
                    worksheet.Cell(i + 2, 2).Value = pairs[i].port;
                }

                // Auto-fit columns
                worksheet.Columns().AdjustToContents();

                // Add table formatting
                var dataRange = worksheet.Range(1, 1, pairs.Count + 1, 2);
                dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

                workbook.SaveAs(dialog.FileName);
                StatusText.Text = $"📊 Exported {pairs.Count} IP:Port entries to Excel.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export Excel file:\n{ex.Message}", "Export Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Opens the Help window.
        /// </summary>
        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            var helpWindow = new HelpWindow
            {
                Owner = this
            };
            helpWindow.ShowDialog();
        }

        /// <summary>
        /// Opens the Credits/About window.
        /// </summary>
        private void CreditsButton_Click(object sender, RoutedEventArgs e)
        {
            var creditsWindow = new CreditsWindow
            {
                Owner = this
            };
            creditsWindow.ShowDialog();
        }

        /// <summary>
        /// Opens the History window. If user selects a session, loads its input and re-runs tests.
        /// </summary>
        private void HistoryButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                MessageBox.Show("Please wait for current tests to complete or stop them first.",
                    "Tests Running", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var historyWindow = new HistoryWindow(_testHistory, SaveHistoryJson)
            {
                Owner = this
            };

            if (historyWindow.ShowDialog() == true && historyWindow.SelectedInputForRetest != null)
            {
                // Load the selected session's input and auto-run
                InputTextBox.Text = historyWindow.SelectedInputForRetest;
                TestButton_Click(TestButton, new RoutedEventArgs());
            }
            else
            {
                // Reload history in case sessions were deleted
                LoadHistory();
            }
        }

        /// <summary>
        /// Clears all results and input.
        /// </summary>
        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            _results.Clear();
            InputTextBox.Text = "192.168.1.1:80\n10.0.0.1, 443\n172.16.0.1:22-25";
            StatusText.Text = "Ready";
            ProgressBar.Value = 0;
            ProgressBar.Visibility = Visibility.Collapsed;
            UpdateStats();
        }

        /// <summary>
        /// Updates the statistics counters in the header.
        /// </summary>
        private void UpdateStats()
        {
            TotalCountText.Text = _results.Count.ToString();
            OpenCountText.Text = _results.Count(r => r.Status == "Open").ToString();
            ClosedCountText.Text = _results.Count(r => r.Status == "Closed" || r.Status == "Timed Out" || r.Status == "Error").ToString();
        }
    }
}