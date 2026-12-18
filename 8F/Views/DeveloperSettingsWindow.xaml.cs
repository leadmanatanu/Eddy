using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;

namespace _8F.Views
{
    public partial class DeveloperSettingsWindow : Window, INotifyPropertyChanged
    {
        public sealed class ChoiceOption
        {
            public string Value { get; init; } = string.Empty;
            public string Label { get; init; } = string.Empty;
            public override string ToString() => Label;
        }

        private sealed record SettingMeta(string Tab, string Label, string Description);

        public sealed class SettingItem : INotifyPropertyChanged
        {
            private readonly Action _onChanged;
            private bool _isMissing;
            private bool _boolValue;
            private string _textValue = string.Empty;
            private string _originalValue = string.Empty;
            private bool _showPassword;
            private bool _isVisible = true;

            public SettingItem(Action onChanged)
            {
                _onChanged = onChanged;
            }

            public string Key { get; init; } = string.Empty;
            public string Label { get; init; } = string.Empty;
            public string Description { get; init; } = string.Empty;
            public string TabName { get; init; } = "Other";
            public string DisplayKey => IsMissing ? $"{Key} (not set)" : Key;

            public bool IsMissing
            {
                get => _isMissing;
                set
                {
                    if (_isMissing != value)
                    {
                        _isMissing = value;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(DisplayKey));
                        OnPropertyChanged(nameof(IsNotSetHint));
                        OnPropertyChanged(nameof(IsModified));
                    }
                }
            }

            public bool IsNotSetHint => IsMissing && string.IsNullOrWhiteSpace(CurrentValue);
            public bool IsBool { get; init; }
            public bool IsCombo { get; init; }
            public bool IsComboEditable { get; init; }
            public bool IsComboFixed => IsCombo && !IsComboEditable;
            public bool IsText => !IsBool && !IsCombo && !IsConnectionString;
            public bool IsWideText { get; init; }
            public bool IsConnectionString => Key.Equals("ConnectionString", StringComparison.OrdinalIgnoreCase);
            public IReadOnlyList<ChoiceOption>? Choices { get; init; }

            public bool BoolValue
            {
                get => _boolValue;
                set
                {
                    if (_boolValue != value)
                    {
                        _boolValue = value;
                        OnPropertyChanged();
                        NotifyValueChanged();
                    }
                }
            }

            public string TextValue
            {
                get => _textValue;
                set
                {
                    string next = value ?? string.Empty;
                    if (!string.Equals(_textValue, next, StringComparison.Ordinal))
                    {
                        _textValue = next;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(MaskedDisplayText));
                        NotifyValueChanged();
                    }
                }
            }

            public string MaskedDisplayText
            {
                get
                {
                    if (!IsConnectionString || ShowPassword || string.IsNullOrEmpty(_textValue))
                        return _textValue;

                    return Regex.Replace(
                        _textValue,
                        @"(?i)(Password\s*=\s*)([^;]*)",
                        m => m.Groups[1].Value + new string('•', Math.Max(4, m.Groups[2].Value.Length)));
                }
            }

            public bool ShowPassword
            {
                get => _showPassword;
                set
                {
                    if (_showPassword != value)
                    {
                        _showPassword = value;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(IsMaskedReadOnly));
                        OnPropertyChanged(nameof(MaskedDisplayText));
                    }
                }
            }

            public bool IsMaskedReadOnly => IsConnectionString && !ShowPassword;

            public string OriginalValue
            {
                get => _originalValue;
                set
                {
                    if (!string.Equals(_originalValue, value, StringComparison.Ordinal))
                    {
                        _originalValue = value ?? string.Empty;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(IsModified));
                        OnPropertyChanged(nameof(IsNotSetHint));
                    }
                }
            }

            public bool IsVisible
            {
                get => _isVisible;
                set
                {
                    if (_isVisible != value)
                    {
                        _isVisible = value;
                        OnPropertyChanged();
                    }
                }
            }

            public XElement? Element { get; set; }

            public string CurrentValue => IsBool ? (BoolValue ? "true" : "false") : TextValue;

            public bool IsModified => IsMissing
                ? !string.IsNullOrWhiteSpace(CurrentValue)
                : !string.Equals(CurrentValue, OriginalValue, StringComparison.Ordinal);

            public string ValidationError => ValidateSetting(Key, CurrentValue, IsMissing);
            public bool HasError => !string.IsNullOrEmpty(ValidationError);

            public void Revert()
            {
                if (IsBool)
                {
                    BoolValue = OriginalValue.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    TextValue = OriginalValue;
                }
            }

            public void MarkSaved(string savedVal, bool clearMissing)
            {
                _originalValue = savedVal;
                if (clearMissing)
                {
                    _isMissing = false;
                }
                OnPropertyChanged(nameof(OriginalValue));
                OnPropertyChanged(nameof(IsMissing));
                OnPropertyChanged(nameof(DisplayKey));
                OnPropertyChanged(nameof(IsNotSetHint));
                OnPropertyChanged(nameof(IsModified));
                OnPropertyChanged(nameof(ValidationError));
                OnPropertyChanged(nameof(HasError));
            }

            private void NotifyValueChanged()
            {
                OnPropertyChanged(nameof(IsNotSetHint));
                OnPropertyChanged(nameof(IsModified));
                OnPropertyChanged(nameof(ValidationError));
                OnPropertyChanged(nameof(HasError));
                _onChanged();
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void OnPropertyChanged([CallerMemberName] string? name = null) =>
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public sealed class SettingsTabGroup : INotifyPropertyChanged
        {
            private int _modifiedCount;
            private bool _hasMatches = true;

            public string Name { get; init; } = string.Empty;
            public ObservableCollection<SettingItem> Items { get; } = new();

            public int ModifiedCount
            {
                get => _modifiedCount;
                set
                {
                    if (_modifiedCount != value)
                    {
                        _modifiedCount = value;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(HasModified));
                    }
                }
            }

            public bool HasModified => _modifiedCount > 0;

            public bool HasMatches
            {
                get => _hasMatches;
                set
                {
                    if (_hasMatches != value)
                    {
                        _hasMatches = value;
                        OnPropertyChanged();
                    }
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void OnPropertyChanged([CallerMemberName] string? name = null) =>
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private static readonly string[] TabOrder =
        {
            "Machine",
            "Communication",
            "Database & Paths",
            "Modbus",
            "Menus & Features",
            "Display",
            "System",
            "Other"
        };

        private static readonly Dictionary<string, SettingMeta> SettingMetadata = new(StringComparer.OrdinalIgnoreCase)
        {
            // Machine
            ["Channel"] = new("Machine", "Channel count", "Channel 1–4"),
            ["FrequencyNo"] = new("Machine", "Frequency count", "Frequency No 1, 4, 8"),
            ["ScreenId"] = new("Machine", "Screen resolution", "Screen resolution Id: 1=1920x1080, 2=1280x800, 3=1366x768, 4=1024x768"),
            ["BoxSize1"] = new("Machine", "Box size 1", "UI box size 1 (pixels)"),
            ["BoxSize2"] = new("Machine", "Box size 2", "UI box size 2 (pixels)"),
            ["BoxSize3"] = new("Machine", "Box size 3", "UI box size 3 (pixels)"),
            ["BoxSize4"] = new("Machine", "Box size 4", "FrequencyNo=1: 670, FrequencyNo=4: 330, FrequencyNo=8: 250"),
            ["CodeReadGapInMS"] = new("Machine", "Barcode read gap (ms)", "Minimum gap between barcode reads in milliseconds"),
            ["ExitOnNoResponse"] = new("Machine", "Exit on no response", "Exit application if instrument does not respond"),
            ["IsTxStrengthEnable"] = new("Machine", "TX strength control", "Enable TX strength parameter per channel"),
            ["IsDisplayOnlyEnable"] = new("Machine", "Display-only mode", "Run in display-only mode without sending commands"),
            ["IsMachineValidationRequired"] = new("Machine", "Machine validation", "Require machine validation check on startup"),
            ["IsLogRequiredOnBalance"] = new("Machine", "Log on balance", "Include logging flag when sending Balance command"),
            ["IsTestLogOff"] = new("Machine", "Disable test log", "Disable logging during test runs"),

            // Communication
            ["CommunicationType"] = new("Communication", "Communication type", "0 = COM port, 1 = Ethernet"),
            ["PortName"] = new("Communication", "Instrument COM port", "Serial port name for COM communication (e.g. COM7)"),
            ["BaudRate"] = new("Communication", "Baud rate", "Serial port baud rate (e.g. 115200)"),
            ["CodePortName"] = new("Communication", "Barcode COM port", "Serial port for barcode scanner, or NONE"),
            ["IP"] = new("Communication", "Instrument IP address", "IP address for Ethernet communication (e.g. 192.168.1.2)"),
            ["Port"] = new("Communication", "Instrument TCP port", "TCP port for Ethernet communication (e.g. 7890)"),

            // Database & Paths
            ["ConnectionString"] = new("Database & Paths", "Database connection string", "PostgreSQL connection string"),
            ["CSVPath"] = new("Database & Paths", "CSV export path", "Directory path for CSV test result logs"),
            ["LogoPath"] = new("Database & Paths", "Logo image path", "File path to customer/company logo image"),
            ["WebPage"] = new("Database & Paths", "Web page URL", "Local or remote web page URL"),

            // Modbus
            ["IsModbusServerEnable"] = new("Modbus", "Enable Modbus server", "Enable Modbus TCP slave/server"),
            ["ModbusServerPort"] = new("Modbus", "Modbus server port", "TCP port for Modbus server (default 5020)"),
            ["ModbusHeartbeatIntervalMs"] = new("Modbus", "Heartbeat interval (ms)", "Modbus heartbeat update interval in milliseconds"),
            ["ModbusBindAddress"] = new("Modbus", "Bind IP address", "IP address to bind Modbus server (e.g. 0.0.0.0)"),
            ["ModbusUnitIdMode"] = new("Modbus", "Unit ID mode", "Modbus Unit ID handling mode (Any or Fixed)"),
            ["ModbusFixedUnitId"] = new("Modbus", "Fixed Unit ID", "Modbus Unit ID when Unit ID mode is Fixed"),
            ["ModbusEnableRawFrameLogging"] = new("Modbus", "Raw frame logging", "Log raw Modbus TCP frames for diagnostics"),
            ["ModbusAutoAddFirewallRule"] = new("Modbus", "Auto-add firewall rule", "Automatically add Windows Firewall rule for Modbus port"),

            // Menus & Features
            ["IsOpenWithDb"] = new("Menus & Features", "Open from database", "Allow File -> Open from database"),
            ["IsOpenWithFile"] = new("Menus & Features", "Open from file", "Allow File -> Open from file"),
            ["IsSaveWithDb"] = new("Menus & Features", "Save to database", "Allow File -> Save to database"),
            ["IsSaveWithFile"] = new("Menus & Features", "Save to file", "Allow File -> Save to file"),
            ["IsSaveAsWithDb"] = new("Menus & Features", "Save As to database", "Allow File -> Save As to database"),
            ["IsSaveAsWithFile"] = new("Menus & Features", "Save As to file", "Allow File -> Save As to file"),
            ["IsImportConfigurationWithFile"] = new("Menus & Features", "Import configuration", "Allow File -> Import Configuration from file"),
            ["IsExportConfigurationWithDb"] = new("Menus & Features", "Export configuration (DB)", "Allow File -> Export Configuration from database"),
            ["IsExportConfigurationWithFile"] = new("Menus & Features", "Export configuration (file)", "Allow File -> Export Configuration to file"),
            ["IsExitEnable"] = new("Menus & Features", "Exit menu item", "Show File -> Exit menu item"),
            ["IsChangeConfigurationEnable"] = new("Menus & Features", "Change configuration", "Allow Configuration -> Change Configuration"),
            ["IsThresholdSettingEnable"] = new("Menus & Features", "Threshold setting", "Allow Configuration -> Threshold Setting"),
            ["IsAutoEllipseEnable"] = new("Menus & Features", "Auto Ellipse", "Allow Configuration -> Auto Ellipse"),
            ["IsReNewConfig"] = new("Menus & Features", "Renew configuration", "Use renewed configuration dialog"),
            ["IsWriteConfigurationEnable"] = new("Menus & Features", "Write configuration", "Allow Configuration -> Write Configuration"),
            ["IsChangePasswordEnable"] = new("Menus & Features", "Change password", "Allow File -> Change Password"),
            ["IsBatchWiseLogEnable"] = new("Menus & Features", "Batch-wise log", "Allow View Log -> Batch Wise Log"),
            ["IsSerialNumberLogEnable"] = new("Menus & Features", "Serial number log", "Allow View Log -> Serial Number Log"),
            ["IsPdfReportEnable"] = new("Menus & Features", "PDF report", "Enable PDF report export in logs"),
            ["IsRemoteShutdownEnable"] = new("Menus & Features", "Remote shutdown", "Allow PLC remote shutdown command (FC 25)"),
            ["IsJSON"] = new("Menus & Features", "JSON protocol", "Use JSON format instead of binary frames for PLC communication"),
            ["LogEnable"] = new("Menus & Features", "Enable database logging", "Enable logging test results to database"),

            // Display
            ["IsTotalCountVisible"] = new("Display", "Show Total Count", "Show Total Count label on main window"),
            ["IsOkCountVisible"] = new("Display", "Show OK Count", "Show OK Count label on main window"),
            ["IsNotOkCountVisible"] = new("Display", "Show Not OK Count", "Show Not OK Count label on main window"),
            ["Factor"] = new("Display", "Scale factor", "Ellipse display scale factor"),
            ["Height"] = new("Display", "Default height", "Default inner ellipse height"),
            ["Width"] = new("Display", "Default width", "Default inner ellipse width"),
            ["Height_O"] = new("Display", "Outer height", "Default outer ellipse height"),
            ["Width_O"] = new("Display", "Outer width", "Default outer ellipse width"),
            ["Angel_O"] = new("Display", "Outer angle", "Default outer ellipse angle (degrees)"),
            ["AppMode"] = new("Display", "Application mode", "Application UI mode"),
            ["Mode"] = new("Display", "Operating mode", "Instrument operating mode"),
            ["MinFreq"] = new("Display", "Minimum frequency", "Minimum allowed frequency (Hz)"),

            // System
            ["SerialNumber"] = new("System", "Serial number", "Authorized instrument serial number"),
            ["TenantName"] = new("System", "Tenant name", "Tenant identifier for this installation"),
            ["Version"] = new("System", "Version", "Application major version"),
            ["SubVersion"] = new("System", "Sub-version", "Application minor/sub-version"),
            ["MaxLoginAttempts"] = new("System", "Max login attempts", "Maximum failed password attempts before lockout"),
            ["ShowLastChangeOnOperatorLogin"] = new("System", "Show last change on login", "Show last configuration change notice on operator login"),
        };

        private static readonly Dictionary<string, (IReadOnlyList<ChoiceOption> Options, bool Editable)> FixedChoices =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Channel"] = (new ChoiceOption[]
                {
                    new() { Value = "1", Label = "1" },
                    new() { Value = "2", Label = "2" },
                    new() { Value = "3", Label = "3" },
                    new() { Value = "4", Label = "4" },
                }, true),
                ["FrequencyNo"] = (new ChoiceOption[]
                {
                    new() { Value = "1", Label = "1" },
                    new() { Value = "4", Label = "4" },
                    new() { Value = "8", Label = "8" },
                }, true),
                ["ScreenId"] = (new ChoiceOption[]
                {
                    new() { Value = "1", Label = "1 — 1920x1080" },
                    new() { Value = "2", Label = "2 — 1280x800" },
                    new() { Value = "3", Label = "3 — 1366x768" },
                    new() { Value = "4", Label = "4 — 1024x768" },
                }, false),
                ["CommunicationType"] = (new ChoiceOption[]
                {
                    new() { Value = "0", Label = "0 — COM port" },
                    new() { Value = "1", Label = "1 — Ethernet" },
                }, false),
            };

        private static readonly HashSet<string> WideTextKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "ConnectionString", "CSVPath", "LogoPath", "WebPage"
        };

        private static readonly HashSet<string> PositiveIntKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "BaudRate", "CodeReadGapInMS", "ModbusHeartbeatIntervalMs", "MaxLoginAttempts",
            "BoxSize1", "BoxSize2", "BoxSize3", "BoxSize4",
            "Height", "Width", "Height_O", "Width_O"
        };

        private static readonly string[] KnownAppSettingsKeys =
        {
            "Factor", "Height", "Width", "Height_O", "Width_O", "Angel_O",
            "AppMode", "Mode", "Channel", "FrequencyNo",
            "CommunicationType", "PortName", "BaudRate", "CodePortName", "IP", "Port",
            "ScreenId", "BoxSize1", "BoxSize2", "BoxSize3", "BoxSize4",
            "LogoPath", "WebPage", "LogEnable", "ConnectionString",
            "ShowLastChangeOnOperatorLogin", "SerialNumber", "CodeReadGapInMS", "CSVPath", "IsJSON",
            "IsOpenWithDb", "IsOpenWithFile", "IsSaveWithDb", "IsSaveWithFile",
            "IsSaveAsWithDb", "IsSaveAsWithFile", "IsImportConfigurationWithFile",
            "IsExportConfigurationWithDb", "IsExportConfigurationWithFile", "IsExitEnable",
            "IsRemoteShutdownEnable",
            "IsModbusServerEnable", "ModbusServerPort", "ModbusHeartbeatIntervalMs",
            "ModbusBindAddress", "ModbusUnitIdMode", "ModbusFixedUnitId",
            "ModbusEnableRawFrameLogging", "ModbusAutoAddFirewallRule",
            "IsChangeConfigurationEnable", "IsThresholdSettingEnable", "IsAutoEllipseEnable",
            "IsReNewConfig", "IsWriteConfigurationEnable", "IsChangePasswordEnable", "MaxLoginAttempts",
            "IsBatchWiseLogEnable", "IsSerialNumberLogEnable", "IsPdfReportEnable",
            "IsTotalCountVisible", "IsOkCountVisible", "IsNotOkCountVisible", "IsDisplayOnlyEnable",
            "IsLogRequiredOnBalance", "IsTxStrengthEnable", "IsTestLogOff",
            "IsMachineValidationRequired", "ExitOnNoResponse"
        };

        private readonly string _configPath;
        private readonly List<SettingItem> _items = new();
        private readonly ObservableCollection<SettingsTabGroup> _tabs = new();
        private string _searchText = string.Empty;
        private bool _loadFailed;

#if DEBUG
        private XDocument? _doc;
        private XElement? _appSettingsElement;
#endif

        public ObservableCollection<SettingsTabGroup> Tabs => _tabs;

        public string SourceSubtitle =>
#if DEBUG
            "8F.dll.config";
#else
            "8F.settings";
#endif

        public string SearchText
        {
            get => _searchText;
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_searchText, next, StringComparison.Ordinal))
                {
                    _searchText = next;
                    OnPropertyChanged();
                    ApplyFilter();
                }
            }
        }

        public int ModifiedCount => _items.Count(i => i.IsModified);
        public string UnsavedChangesText => ModifiedCount == 1 ? "1 unsaved change" : $"{ModifiedCount} unsaved changes";
        public bool HasInvalidItems => _items.Any(i => i.HasError);
        public bool CanSave => !_loadFailed && ModifiedCount > 0 && !HasInvalidItems;
        public bool CanRevertAll => !_loadFailed && ModifiedCount > 0;

        public DeveloperSettingsWindow()
        {
            InitializeComponent();
            DataContext = this;
            MaxHeight = Math.Max(520, SystemParameters.WorkArea.Height - 16);
            MaxWidth = Math.Max(760, SystemParameters.WorkArea.Width - 16);
            SourceInitialized += (_, _) =>
            {
                WindowStartupLocation = Owner != null
                    ? WindowStartupLocation.CenterOwner
                    : WindowStartupLocation.CenterScreen;
            };
            _configPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None).FilePath;
            LoadConfig();
        }

        private static string ValidateSetting(string key, string value, bool isMissing)
        {
            string trimmed = (value ?? string.Empty).Trim();

            if (key.Equals("ConnectionString", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(trimmed))
                    return "ConnectionString must not be empty.";
                return string.Empty;
            }

            if (isMissing && string.IsNullOrWhiteSpace(trimmed))
                return string.Empty;

            if (key.Equals("Channel", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(trimmed, out int ch) && ch >= 1 && ch <= 4
                    ? string.Empty
                    : "Must be 1–4.";
            }

            if (key.Equals("FrequencyNo", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(trimmed, out int fn) && (fn == 1 || fn == 4 || fn == 8)
                    ? string.Empty
                    : "Must be 1, 4, or 8.";
            }

            if (key.Equals("ScreenId", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(trimmed, out int sid) && sid >= 1 && sid <= 4
                    ? string.Empty
                    : "Must be 1–4.";
            }

            if (key.Equals("Port", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("ModbusServerPort", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(trimmed, out int port) && port >= 1 && port <= 65535
                    ? string.Empty
                    : "Must be 1–65535.";
            }

            if (PositiveIntKeys.Contains(key))
            {
                return int.TryParse(trimmed, out int n) && n > 0
                    ? string.Empty
                    : "Must be a whole number > 0.";
            }

            return string.Empty;
        }

        private SettingItem CreateItem(string key, string val, bool isMissing, XElement? element)
        {
            string trimmed = val.Trim();
            bool isBool = !isMissing &&
                          (trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                           trimmed.Equals("false", StringComparison.OrdinalIgnoreCase));

            SettingMetadata.TryGetValue(key, out var meta);
            FixedChoices.TryGetValue(key, out var choiceEntry);
            bool isCombo = !isBool && choiceEntry.Options != null;

            return new SettingItem(OnAnyItemChanged)
            {
                Key = key,
                Label = meta?.Label ?? key,
                Description = meta?.Description ?? key,
                TabName = meta?.Tab ?? "Other",
                IsMissing = isMissing,
                IsBool = isBool,
                IsCombo = isCombo,
                IsComboEditable = isCombo && choiceEntry.Editable,
                IsWideText = WideTextKeys.Contains(key),
                Choices = choiceEntry.Options,
                BoolValue = isBool && trimmed.Equals("true", StringComparison.OrdinalIgnoreCase),
                TextValue = val,
                OriginalValue = val,
                Element = element
            };
        }

        private void RebuildTabs()
        {
            _tabs.Clear();
            foreach (string tabName in TabOrder)
            {
                var group = new SettingsTabGroup { Name = tabName };
                foreach (var item in _items.Where(i => string.Equals(i.TabName, tabName, StringComparison.OrdinalIgnoreCase)))
                {
                    group.Items.Add(item);
                }

                if (tabName == "Other" && group.Items.Count == 0)
                    continue;

                _tabs.Add(group);
            }

            ApplyFilter();
            UpdateSummaryState();
            if (tcTabs != null && _tabs.Count > 0 && tcTabs.SelectedIndex < 0)
            {
                tcTabs.SelectedIndex = 0;
            }
        }

        private void ApplyFilter()
        {
            string query = _searchText.Trim();
            bool hasQuery = !string.IsNullOrEmpty(query);

            foreach (var tab in _tabs)
            {
                bool anyMatch = false;
                foreach (var item in tab.Items)
                {
                    bool match = !hasQuery ||
                                 item.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                 item.Label.Contains(query, StringComparison.OrdinalIgnoreCase);
                    item.IsVisible = match;
                    if (match) anyMatch = true;
                }
                tab.HasMatches = anyMatch;
            }
        }

        private void OnAnyItemChanged()
        {
            UpdateSummaryState();
        }

        private void UpdateSummaryState()
        {
            foreach (var tab in _tabs)
            {
                tab.ModifiedCount = tab.Items.Count(i => i.IsModified);
            }
            OnPropertyChanged(nameof(ModifiedCount));
            OnPropertyChanged(nameof(UnsavedChangesText));
            OnPropertyChanged(nameof(HasInvalidItems));
            OnPropertyChanged(nameof(CanSave));
            OnPropertyChanged(nameof(CanRevertAll));
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); }
                catch (InvalidOperationException) { }
            }
        }

        private void LoadConfig()
        {
#if !DEBUG
            try
            {
                if (!EncryptedSettingsStore.TryLoad(out var dict, out _))
                {
                    dict = EncryptedSettingsStore.LoadTemplate();
                }

                _items.Clear();
                var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var kv in dict)
                {
                    existingKeys.Add(kv.Key);
                    _items.Add(CreateItem(kv.Key, kv.Value, isMissing: false, element: null));
                }

                foreach (string knownKey in KnownAppSettingsKeys)
                {
                    if (!existingKeys.Contains(knownKey))
                    {
                        _items.Add(CreateItem(knownKey, string.Empty, isMissing: true, element: null));
                    }
                }

                RebuildTabs();
            }
            catch (Exception ex)
            {
                _loadFailed = true;
                UpdateSummaryState();
                MessageBox.Show($"Failed to load configuration:\n{ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
#else
            if (!File.Exists(_configPath))
            {
                _loadFailed = true;
                UpdateSummaryState();
                MessageBox.Show($"Configuration file not found:\n{_configPath}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                _doc = XDocument.Load(_configPath, LoadOptions.PreserveWhitespace);
                _appSettingsElement = _doc.Root?.Element("appSettings");
                if (_appSettingsElement == null)
                {
                    _loadFailed = true;
                    UpdateSummaryState();
                    MessageBox.Show("Invalid configuration file: <appSettings> section not found.", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                _items.Clear();
                var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var el in _appSettingsElement.Elements("add"))
                {
                    string? key = el.Attribute("key")?.Value;
                    string? val = el.Attribute("value")?.Value;
                    if (key == null || val == null)
                        continue;

                    existingKeys.Add(key);
                    _items.Add(CreateItem(key, val, isMissing: false, element: el));
                }

                foreach (string knownKey in KnownAppSettingsKeys)
                {
                    if (!existingKeys.Contains(knownKey))
                    {
                        _items.Add(CreateItem(knownKey, string.Empty, isMissing: true, element: null));
                    }
                }

                RebuildTabs();
            }
            catch (Exception ex)
            {
                _loadFailed = true;
                UpdateSummaryState();
                MessageBox.Show($"Failed to load configuration:\n{ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
#endif
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
#if !DEBUG
            var toSave = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _items)
            {
                string newVal = item.IsBool
                    ? (item.BoolValue ? "true" : "false")
                    : item.TextValue;

                if (!item.IsMissing || !string.IsNullOrWhiteSpace(newVal))
                {
                    toSave[item.Key] = newVal;
                }
            }

            try
            {
                EncryptedSettingsStore.Save(toSave);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save configuration:\n{ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            foreach (var item in _items)
            {
                if (toSave.TryGetValue(item.Key, out string? savedVal))
                {
                    item.MarkSaved(savedVal, clearMissing: true);
                }
            }
            UpdateSummaryState();

            var restartRes = MessageBox.Show(
                "Saved. Restart the application now?",
                "Developer Settings",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (restartRes == MessageBoxResult.Yes)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
                }
                Application.Current.Shutdown();
            }
#else
            if (_doc == null || _appSettingsElement == null)
                return;

            var expectedWrites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in _items)
            {
                string newVal = item.IsBool
                    ? (item.BoolValue ? "true" : "false")
                    : item.TextValue;

                if (item.Element != null)
                {
                    if (!string.Equals(newVal, item.OriginalValue, StringComparison.Ordinal))
                    {
                        item.Element.SetAttributeValue("value", newVal);
                        expectedWrites[item.Key] = newVal;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(newVal))
                {
                    var newEl = new XElement("add",
                        new XAttribute("key", item.Key),
                        new XAttribute("value", newVal));
                    _appSettingsElement.Add(new XText("\t"), newEl, new XText(Environment.NewLine + "\t"));
                    item.Element = newEl;
                    item.IsMissing = false;
                    expectedWrites[item.Key] = newVal;
                }
            }

            bool wasHidden = false;
            try
            {
                FileAttributes attrs = File.GetAttributes(_configPath);
                wasHidden = (attrs & FileAttributes.Hidden) != 0;
                if (wasHidden)
                {
                    File.SetAttributes(_configPath, attrs & ~FileAttributes.Hidden);
                }

                _doc.Save(_configPath, SaveOptions.DisableFormatting);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save configuration:\n{ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            finally
            {
                if (wasHidden && File.Exists(_configPath))
                {
                    try
                    {
                        FileAttributes current = File.GetAttributes(_configPath);
                        File.SetAttributes(_configPath, current | FileAttributes.Hidden);
                    }
                    catch
                    {
                    }
                }
            }

            try
            {
                var verifyDoc = XDocument.Load(_configPath);
                var verifyAppSettings = verifyDoc.Root?.Element("appSettings");
                if (verifyAppSettings == null)
                    throw new InvalidDataException("Missing <appSettings> after save.");

                var actualMap = verifyAppSettings.Elements("add")
                    .Where(x => x.Attribute("key")?.Value != null && x.Attribute("value")?.Value != null)
                    .ToDictionary(
                        x => x.Attribute("key")!.Value,
                        x => x.Attribute("value")!.Value,
                        StringComparer.OrdinalIgnoreCase);

                foreach (var kv in expectedWrites)
                {
                    if (!actualMap.TryGetValue(kv.Key, out string? actualVal) || !string.Equals(actualVal, kv.Value, StringComparison.Ordinal))
                    {
                        MessageBox.Show($"Save verification failed for key '{kv.Key}' in:\n{_configPath}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Save verification failed:\n{ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            foreach (var item in _items)
            {
                if (expectedWrites.TryGetValue(item.Key, out string? written))
                {
                    item.MarkSaved(written, clearMissing: false);
                }
            }
            UpdateSummaryState();

            var restartResult = MessageBox.Show(
                "Saved. Restart the application now?",
                "Developer Settings",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (restartResult == MessageBoxResult.Yes)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
                }
                Application.Current.Shutdown();
            }
#endif
        }

        private void btnRevertRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SettingItem item)
            {
                item.Revert();
            }
        }

        private void btnRevertAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items)
            {
                if (item.IsModified)
                {
                    item.Revert();
                }
            }
            UpdateSummaryState();
        }

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            SearchText = string.Empty;
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void tcTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.OriginalSource != tcTabs) return;
            if (tcTabs.Template?.FindName("PART_SelectedContentHost", tcTabs) is UIElement host)
            {
                var anim = new System.Windows.Media.Animation.DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(120));
                host.BeginAnimation(OpacityProperty, anim);
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
