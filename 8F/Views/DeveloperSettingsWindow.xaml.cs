using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Xml.Linq;

namespace _8F.Views
{
    public partial class DeveloperSettingsWindow : Window
    {
        private sealed class SettingItem
        {
            public string Key { get; init; } = string.Empty;
            public string DisplayKey => IsMissing ? $"{Key} (not set)" : Key;
            public bool IsMissing { get; set; }
            public bool IsBool { get; init; }
            public bool BoolValue { get; set; }
            public string TextValue { get; set; } = string.Empty;
            public string OriginalValue { get; set; } = string.Empty;
            public XElement? Element { get; set; }
        }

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
#if DEBUG
        private XDocument? _doc;
        private XElement? _appSettingsElement;
#endif

        public DeveloperSettingsWindow()
        {
            InitializeComponent();
            _configPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None).FilePath;
            LoadConfig();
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
                    string trimmed = kv.Value.Trim();
                    bool isBool = trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                  trimmed.Equals("false", StringComparison.OrdinalIgnoreCase);

                    _items.Add(new SettingItem
                    {
                        Key = kv.Key,
                        IsMissing = false,
                        IsBool = isBool,
                        BoolValue = isBool && trimmed.Equals("true", StringComparison.OrdinalIgnoreCase),
                        TextValue = kv.Value,
                        OriginalValue = kv.Value,
                        Element = null
                    });
                }

                foreach (string knownKey in KnownAppSettingsKeys)
                {
                    if (!existingKeys.Contains(knownKey))
                    {
                        _items.Add(new SettingItem
                        {
                            Key = knownKey,
                            IsMissing = true,
                            IsBool = false,
                            TextValue = string.Empty,
                            OriginalValue = string.Empty,
                            Element = null
                        });
                    }
                }

                icSettings.ItemsSource = null;
                icSettings.ItemsSource = _items;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load configuration:\n{ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = false;
            }
#else
            if (!File.Exists(_configPath))
            {
                MessageBox.Show($"Configuration file not found:\n{_configPath}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = false;
                return;
            }

            try
            {
                _doc = XDocument.Load(_configPath, LoadOptions.PreserveWhitespace);
                _appSettingsElement = _doc.Root?.Element("appSettings");
                if (_appSettingsElement == null)
                {
                    MessageBox.Show("Invalid configuration file: <appSettings> section not found.", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnSave.IsEnabled = false;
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
                    string trimmed = val.Trim();
                    bool isBool = trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                  trimmed.Equals("false", StringComparison.OrdinalIgnoreCase);

                    _items.Add(new SettingItem
                    {
                        Key = key,
                        IsMissing = false,
                        IsBool = isBool,
                        BoolValue = isBool && trimmed.Equals("true", StringComparison.OrdinalIgnoreCase),
                        TextValue = val,
                        OriginalValue = val,
                        Element = el
                    });
                }

                foreach (string knownKey in KnownAppSettingsKeys)
                {
                    if (!existingKeys.Contains(knownKey))
                    {
                        _items.Add(new SettingItem
                        {
                            Key = knownKey,
                            IsMissing = true,
                            IsBool = false,
                            TextValue = string.Empty,
                            OriginalValue = string.Empty,
                            Element = null
                        });
                    }
                }

                icSettings.ItemsSource = null;
                icSettings.ItemsSource = _items;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load configuration:\n{ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = false;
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
                    item.OriginalValue = savedVal;
                    item.IsMissing = false;
                }
            }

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
                    item.OriginalValue = written;
                }
            }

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

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
