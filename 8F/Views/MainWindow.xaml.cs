using _8F.Models;
using _8F.Services;
using _8F.Repositories;
using _8F.Helpers;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.Configuration;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.IO.Ports;
using System.Management;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using _8F.Auth;
using _8F.Views;
using File = System.IO.File;

namespace _8F
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public ObservableCollection<MenuItemViewModel> MenuItems { get; set; } = new();
        public CircleSetting? ellipsesPop { get; set; }
        public AutoEllipse? autoEllipsePop { get; set; }
        public PartConfig? partConfig { get; set; }
        public PartConfigReNew? partConfigReNew { get; set; }
        public DeviceCOM? portCOM;
        public Report? report;
        DispatcherTimer? dispatcherTimer;
        public int chNo;
        public string filename { get; set; } = string.Empty;
        public CurrentProfileState CurrentProfile { get; } = new();
        public void ClearOpenProfileState()
        {
            CurrentProfile.Clear();
            filename = string.Empty;
            int activeChannels = modbusSlaveService?.ChannelCount ?? chNo;
            for (int i = 0; i < activeChannels && i < _loadedChannels.Length; i++)
            {
                _loadedChannels[i].ProfileId = 0;
                _loadedChannels[i].ProfileName = string.Empty;
                modbusSlaveService?.WriteRegisterSilent(Services.Implementations.ModbusSlaveService.ChannelIndexToAddress(i), 0);
            }
            UpdateConfigProfileDisplay();
        }
        double factor = 20;

        int ScreenId = 1;
        int BoxSize1 = 430;
        int BoxSize2 = 0;
        int BoxSize3 = 0;
        int BoxSize4 = 0;
        int seqLength = 0;
        int CommunicationType = 0;
        int FrequencyNo = 8;
        public string WebPage = string.Empty;

        public int modeApp = 0;
        int mode = 0;
        //bool IsBalanceAll = false;
        public SolidColorBrush disableColor = new SolidColorBrush(Colors.DarkGray);
        public SolidColorBrush enableColor = new SolidColorBrush(Colors.White);
        bool IsSerialmatch = true;
        private SerialPort? _serialPort;

        DateTime CodeReadTime = DateTime.Now;
        int CodeReadGapInMS = 100;

        private static bool GetConfigBool(string key, bool defaultValue = true)
        {
            string? val = System.Configuration.ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(val)) return defaultValue;
            if (string.Equals(val.Trim(), "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val.Trim(), "fasle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val.Trim(), "0", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (string.Equals(val.Trim(), "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val.Trim(), "1", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return bool.TryParse(val, out bool result) ? result : defaultValue;
        }

        private static int GetConfigInt(string key, int defaultValue = 5020)
        {
            string? val = System.Configuration.ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(val)) return defaultValue;
            return int.TryParse(val, out int result) ? result : defaultValue;
        }

        bool isRenewConfig = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["isrenewconfig"]);
        bool isTestLogOff = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsTestLogOff"]);
        bool isTxStrengthEnabled = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsTxStrengthEnable"]);

        // Config-driven feature toggle fields (WithDb / WithFile)
        public bool isOpenWithDb = GetConfigBool("IsOpenWithDb", GetConfigBool("isOpenDbEbable", true));
        public bool isOpenWithFile = GetConfigBool("IsOpenWithFile", GetConfigBool("isOpenEnable", false));

        public bool isSaveWithDb = GetConfigBool("IsSaveWithDb", GetConfigBool("IsSaveToDb", true));
        public bool isSaveWithFile = GetConfigBool("IsSaveWithFile", GetConfigBool("IsSaveToFile", false));

        public bool isSaveAsWithDb = GetConfigBool("IsSaveAsWithDb", GetConfigBool("IsSaveAsToDb", true));
        public bool isSaveAsWithFile = GetConfigBool("IsSaveAsWithFile", GetConfigBool("IsSaveAsToFile", false));

        public bool isImportConfigWithFile = GetConfigBool("IsImportConfigurationWithFile", GetConfigBool("IsImportConfigurationEnable", true));

        public bool isExportConfigWithDb = GetConfigBool("IsExportConfigurationWithDb", GetConfigBool("IsExportConfigurationEnable", false));
        public bool isExportConfigWithFile = GetConfigBool("IsExportConfigurationWithFile", false);

        bool isExitEnable = GetConfigBool("IsExitEnable", true);
        public bool isRemoteShutdownEnable = GetConfigBool("IsRemoteShutdownEnable", false);

        public bool isModbusServerEnable = GetConfigBool("IsModbusServerEnable", false);
        public int modbusServerPort = GetConfigInt("ModbusServerPort", 5020);
        public int modbusHeartbeatIntervalMs = GetConfigInt("ModbusHeartbeatIntervalMs", 1000);
        public IModbusSlaveService modbusSlaveService = new ModbusSlaveService();

        public bool isChangePasswordEnable = GetConfigBool("IsChangePasswordEnable", true);
        bool isChangeConfigEnable = GetConfigBool("IsChangeConfigurationEnable", true);
        bool isThresholdSettingEnable = GetConfigBool("IsThresholdSettingEnable", true);
        bool isAutoEllipseEnabled = GetConfigBool("IsAutoEllipseEnable", true);
        bool isWriteConfigEnable = GetConfigBool("IsWriteConfigurationEnable", true);

        bool isBatchWiseLogEnable = GetConfigBool("IsBatchWiseLogEnable", true);
        bool isSerialNoLogEnable = GetConfigBool("IsSerialNumberLogEnable", true);
        bool isPdfReportEnable = GetConfigBool("IsPdfReportEnable", true);

        bool isTotalCountVisible = GetConfigBool("IsTotalCountVisible", true);
        bool isOkCountVisible = GetConfigBool("IsOkCountVisible", true);
        bool isNotOkCountVisible = GetConfigBool("IsNotOkCountVisible", true);
        bool isDisplayOnlyEnable = GetConfigBool("IsDisplayOnlyEnable", false);

        public MainWindow()
        {
            if (!ValidateMachine())
            {
                IsExiting = true;
                Close();
                if (Application.Current != null)
                {
                    if (Application.Current.Dispatcher.CheckAccess())
                    {
                        Application.Current.Shutdown();
                    }
                    else
                    {
                        Application.Current.Dispatcher.Invoke(() => Application.Current.Shutdown());
                    }
                }
                return;
            }

            InitializeComponent();

            DeviceCOM.IsDisplayOnlyEnable = isDisplayOnlyEnable;

            // UI Hides for Total Count, OK Count, and Not OK Count
            if (!isDisplayOnlyEnable && !isTotalCountVisible)
            {
                lblTCount.Visibility = Visibility.Collapsed;
                lblTCount1.Visibility = Visibility.Collapsed;
                lblTCount2.Visibility = Visibility.Collapsed;

                if (lblTCount.Parent is FrameworkElement p0) p0.Visibility = Visibility.Collapsed;
                if (lblTCount1.Parent is FrameworkElement p1) p1.Visibility = Visibility.Collapsed;
                if (lblTCount2.Parent is FrameworkElement p2) p2.Visibility = Visibility.Collapsed;
            }

            if (!isDisplayOnlyEnable && !isOkCountVisible)
            {
                lblOkCount.Visibility = Visibility.Collapsed;
                lblOkCount1.Visibility = Visibility.Collapsed;
                lblOkCount2.Visibility = Visibility.Collapsed;

                if (lblOkCount.Parent is FrameworkElement p0) p0.Visibility = Visibility.Collapsed;
                if (lblOkCount1.Parent is FrameworkElement p1) p1.Visibility = Visibility.Collapsed;
                if (lblOkCount2.Parent is FrameworkElement p2) p2.Visibility = Visibility.Collapsed;
            }

            if (!isDisplayOnlyEnable && !isNotOkCountVisible)
            {
                lblNotOkCount.Visibility = Visibility.Collapsed;
                lblNotOkCount1.Visibility = Visibility.Collapsed;
                lblNotOkCount2.Visibility = Visibility.Collapsed;

                if (lblNotOkCount.Parent is FrameworkElement p0) p0.Visibility = Visibility.Collapsed;
                if (lblNotOkCount1.Parent is FrameworkElement p1) p1.Visibility = Visibility.Collapsed;
                if (lblNotOkCount2.Parent is FrameworkElement p2) p2.Visibility = Visibility.Collapsed;
            }

            //DeviceCOM.Test();
            if (imgLogo.Visibility == Visibility.Visible)
            {
                string? LogoPath = System.Configuration.ConfigurationManager.AppSettings["LogoPath"];
                if (!string.IsNullOrEmpty(LogoPath))
                {
                    imgLogo.Source = new BitmapImage(new Uri(LogoPath));
                }
            }

            //List<string> lines = new List<string>
            //{
            //    "Application Started at " + DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss")
            //};
            //string FilePath = System.Configuration.ConfigurationManager.AppSettings["CSVPath"].ToString() +  "asd.csv";

            //File.AppendAllLines(FilePath, lines);
            //var FileName = System.DateTime.Now.ToString();

            WebPage = System.Configuration.ConfigurationManager.AppSettings["WebPage"] ?? string.Empty;
            DeviceCOM.IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
            DeviceCOM.IsLogRequiredOnBalance = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsLogRequiredOnBalance"]);
            ScreenId = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["ScreenId"]);
            BoxSize1 = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["BoxSize1"]);
            BoxSize2 = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["BoxSize2"]);
            BoxSize3 = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["BoxSize3"]);
            BoxSize4 = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["BoxSize4"]);
            FrequencyNo = Convert.ToInt32(System.Configuration.ConfigurationManager.AppSettings["FrequencyNo"]);
            var LogEnabled = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["LogEnable"]);
            modeApp = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["AppMode"]);
            CodeReadGapInMS = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["CodeReadGapInMS"]);
            if (modeApp == 1)
            {
                mode = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Mode"]);
            }
            if (!LogEnabled)
            {
                btnLog.Visibility = Visibility.Hidden;
                btnLog1.Visibility = Visibility.Hidden;
                btnLog2.Visibility = Visibility.Hidden;
                LogWidth.Width = new GridLength(0.0, GridUnitType.Star);
                LogHeight.Height = new GridLength(0.0, GridUnitType.Star);
            }

            if (ScreenId == 1)
            {
                seqLength = BoxSize1;
                menuHeight.Height = new GridLength(0.5, GridUnitType.Star);
                chennelHeight.Height = new GridLength(0.7, GridUnitType.Star);
                buttonBarHeight.Height = new GridLength(0.0, GridUnitType.Star);
                buttonBarWidth.Width = new GridLength(.38, GridUnitType.Star);
                LogoWidth.Width = new GridLength(0.1, GridUnitType.Star);
            }
            else if (ScreenId == 2)
            {
                seqLength = BoxSize2;
                menuHeight.Height = new GridLength(0.8, GridUnitType.Star);
                chennelHeight.Height = new GridLength(0.6, GridUnitType.Star);
                buttonBarHeight.Height = new GridLength(2, GridUnitType.Star);
                buttonBarWidth.Width = new GridLength(0.0, GridUnitType.Star);
                LogoWidth.Width = new GridLength(0.1, GridUnitType.Star);

            }
            else if (ScreenId == 3)
            {
                seqLength = BoxSize3;
                menuHeight.Height = new GridLength(0.5, GridUnitType.Star);
                chennelHeight.Height = new GridLength(0.7, GridUnitType.Star);
                buttonBarHeight.Height = new GridLength(0.0, GridUnitType.Star);
                buttonBarWidth.Width = new GridLength(.38, GridUnitType.Star);
                LogoWidth.Width = new GridLength(0.1, GridUnitType.Star);
            }

            else if (ScreenId == 4)
            {
                seqLength = BoxSize4;
                menuHeight.Height = new GridLength(0.8, GridUnitType.Star);
                chennelHeight.Height = new GridLength(0.6, GridUnitType.Star);
                buttonBarHeight.Height = new GridLength(2, GridUnitType.Star);
                buttonBarWidth.Width = new GridLength(0.0, GridUnitType.Star);
                LogoWidth.Width = new GridLength(0.1, GridUnitType.Star);

                SetFrequencey();
            }

            portCOM = new DeviceCOM();
            _8F.Services.Implementations.RemoteShutdownService.MainWindowInstance = this;

            if (isModbusServerEnable)
            {
                try
                {
                    modbusSlaveService.Start(modbusServerPort, modbusHeartbeatIntervalMs);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Modbus TCP Slave start notice: {ex.Message}");
                    ModbusLogger.Error($"Modbus TCP Slave start failure: {ex.Message}", ex);
                }
            }
            else
            {
                ModbusLogger.Info("[Modbus TCP Slave] Server is NOT started: 'IsModbusServerEnable' is set to false in App.config.");
            }

            factor = double.TryParse(System.Configuration.ConfigurationManager.AppSettings["Factor"], out var f) && f > 0 ? f : 1.0;
            DeviceCOM.DefaultWidth = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Width"]);
            DeviceCOM.DefaultHeight = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Height"]);
            DeviceCOM.DefaultWidth_O = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Width_O"]);
            DeviceCOM.DefaultHeight_O = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Height_O"]);
            DeviceCOM.DefaultAngel_O = Convert.ToInt16(System.Configuration.ConfigurationManager.AppSettings["Angel_O"]);

            if (modeApp == 1)
            {
                el11.Visibility = Visibility.Visible;
            }
            else
            {
                el11.Visibility = Visibility.Hidden;
            }
            CommunicationType = int.TryParse(System.Configuration.ConfigurationManager.AppSettings["CommunicationType"], out var ct) ? ct : 0;
            int baudRate = int.TryParse(System.Configuration.ConfigurationManager.AppSettings["BaudRate"], out var br) && br > 0 ? br : 115200;
            string portName = !string.IsNullOrWhiteSpace(System.Configuration.ConfigurationManager.AppSettings["PortName"])
                ? System.Configuration.ConfigurationManager.AppSettings["PortName"]!
                : "COM1";

            string IpAddress = System.Configuration.ConfigurationManager.AppSettings["IP"] ?? string.Empty;
            int Port = int.TryParse(System.Configuration.ConfigurationManager.AppSettings["Port"], out var pt) && pt > 0 ? pt : 5000;

            DeviceCOM.ConnectionString = DbConnectionProvider.ConnectionString;

            portCOM.InitialPort(CommunicationType, portName, baudRate, IpAddress, Port);

            DeviceCOM.responses = new List<Response>();
            DeviceCOM.counter = new List<Counter>();
            for (int i = 0; i <= 8; i++)
            {
                DeviceCOM.counter.Add(new Counter { Id = i });
            }
            var (validatedCh, chErr) = Services.Implementations.ModbusSlaveService.ResolveChannelCount();
            chNo = validatedCh;
            DeviceCOM.ChannelNo = chNo;
            if (chNo == 1)
            {
                btnCh1.Visibility = Visibility.Hidden;
                btnCh2.Visibility = Visibility.Hidden;
                btnCh3.Visibility = Visibility.Hidden;
                btnCh4.Visibility = Visibility.Hidden;
            }
            else if (chNo == 2)
            {
                btnCh1.Visibility = Visibility.Visible;
                btnCh2.Visibility = Visibility.Visible;
                btnCh3.Visibility = Visibility.Hidden;
                btnCh4.Visibility = Visibility.Hidden;
            }
            else if (chNo == 3)
            {
                btnCh1.Visibility = Visibility.Visible;
                btnCh2.Visibility = Visibility.Visible;
                btnCh3.Visibility = Visibility.Visible;
                btnCh4.Visibility = Visibility.Hidden;
            }
            else if (chNo == 4)
            {
                btnCh1.Visibility = Visibility.Visible;
                btnCh2.Visibility = Visibility.Visible;
                btnCh3.Visibility = Visibility.Visible;
                btnCh4.Visibility = Visibility.Visible;
            }

            MenuItems = new ObservableCollection<MenuItemViewModel>();
            DataContext = this;
            BuildMenuItems();
            AppServices.SessionContext.SessionChanged += (s, role) => Dispatcher.Invoke(() => UpdateRoleUI(role));
            UpdateRoleUI(AppServices.SessionContext.CurrentRole);

            InitialGraphData(true);

            var CodePortName = Convert.ToString(System.Configuration.ConfigurationManager.AppSettings["CodePortName"]);
            if (!string.IsNullOrEmpty(CodePortName) && !CodePortName.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    _serialPort = new SerialPort(CodePortName, 115200);
                    _serialPort.DataBits = 8;
                    _serialPort.Parity = Parity.Even;
                    _serialPort.StopBits = StopBits.One;
                    _serialPort.Handshake = Handshake.None;
                    _serialPort.DataReceived += OnDataReceived;

                    if (!_serialPort.IsOpen)
                    {
                        _serialPort.Open();
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"CodePort {CodePortName} error: {ex.Message}");
                }
            }


            dispatcherTimer = new DispatcherTimer();
            dispatcherTimer.Tick += new EventHandler(dispatcherTimer_Tick);
            dispatcherTimer.Interval = TimeSpan.FromMilliseconds(100);
            dispatcherTimer.Start();

            bool rat = false;
            if (portCOM != null)
            {
                Status status = new Status() { FC = 23 };
                var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
                if (IsJSON)
                {
                    rat = portCOM.GetSystemStatus(JsonConvert.SerializeObject(status));
                }
                else
                {
                    byte[] data = new byte[5];
                    data[0] = Convert.ToByte(2);
                    data[1] = Convert.ToByte(23);
                    data[2] = Convert.ToByte(0);

                    rat = portCOM.GetSystemStatusInBytes(data);
                }

                if (!rat && IsExitOnNoResponseEnabled())
                {
                    ExitDueToNoResponse();
                    return;
                }
            }

            if (DeviceCOM.IsSystemBusy || !rat)
            {
                ImplementChanges(1);
            }
            else
            {
                var ratval = ImplementChanges(0);
            }
        }

        public bool IsExiting { get; private set; }
        private static bool _hasShownPortErrorPopup;
        private bool _isCoilErrorPopupOpen;

        public static bool IsExitOnNoResponseEnabled()
        {
            var value = System.Configuration.ConfigurationManager.AppSettings["ExitOnNoResponse"];
            return !string.Equals(value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        }

        public void ExitDueToNoResponse()
        {
            IsExiting = true;
            dispatcherTimer?.Stop();
            portCOM?.dispatcherTimer?.Stop();
            if (!_hasShownPortErrorPopup && portCOM != null)
            {
                _hasShownPortErrorPopup = true;
                string message = BuildCommunicationErrorMessage();

                if (Application.Current != null)
                {
                    if (Application.Current.Dispatcher.CheckAccess())
                    {
                        MessageBox.Show(message, "Error Information");
                    }
                    else
                    {
                        Application.Current.Dispatcher.Invoke(() => MessageBox.Show(message, "Error Information"));
                    }
                }
            }
            CloseHardwareConnections(sendShutdownCommand: false);
            if (Application.Current != null)
            {
                if (Application.Current.Dispatcher.CheckAccess())
                {
                    Application.Current.Shutdown();
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() => Application.Current.Shutdown());
                }
            }
        }

        private string BuildCommunicationErrorMessage()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Cannot communicate with the ECT instrument.");
            sb.AppendLine();

            if (CommunicationType == 0)
            {
                string portName = !string.IsNullOrWhiteSpace(DeviceCOM.FailedPortName)
                    ? DeviceCOM.FailedPortName
                    : (!string.IsNullOrWhiteSpace(portCOM?.port?.PortName)
                        ? portCOM.port.PortName
                        : DeviceCOM.PortName);
                if (!string.IsNullOrWhiteSpace(portName))
                {
                    sb.AppendLine($"Port: {portName} (App.config key PortName)");
                }

                if (portCOM?.port != null)
                {
                    var p = portCOM.port;
                    string stopBitsText = p.StopBits switch
                    {
                        StopBits.One => "1 stop bit",
                        StopBits.OnePointFive => "1.5 stop bits",
                        StopBits.Two => "2 stop bits",
                        StopBits.None => "no stop bits",
                        _ => $"{p.StopBits} stop bits"
                    };
                    sb.AppendLine($"Settings: {p.BaudRate}, {p.Parity} parity, {p.DataBits} data bits, {stopBitsText}");
                }
            }
            else if (CommunicationType == 1)
            {
                string host = !string.IsNullOrWhiteSpace(DeviceCOM.FailedPortName)
                    ? DeviceCOM.FailedPortName
                    : (!string.IsNullOrWhiteSpace(DeviceCOM.IpAddress) ? $"{DeviceCOM.IpAddress}:{DeviceCOM.SPort}" : string.Empty);
                if (!string.IsNullOrWhiteSpace(host))
                {
                    sb.AppendLine($"Host: {host} (App.config keys IP / Port)");
                }
            }

            string cause = DeviceCOM.PortOpenError;
            if (string.IsNullOrWhiteSpace(cause) && (portCOM?.port?.IsOpen == true || CommunicationType == 1))
            {
                cause = "Port opened successfully but the instrument did not reply.";
            }
            if (!string.IsNullOrWhiteSpace(cause))
            {
                sb.AppendLine($"Cause: {cause}");
            }

            if (!string.IsNullOrWhiteSpace(DeviceCOM.PortFailureExceptionType) &&
                !string.IsNullOrWhiteSpace(DeviceCOM.PortFailureExceptionMessage))
            {
                sb.AppendLine($"Details: {DeviceCOM.PortFailureExceptionType}: {DeviceCOM.PortFailureExceptionMessage}");
            }
            else if (!string.IsNullOrWhiteSpace(DeviceCOM.PortFailureExceptionMessage))
            {
                sb.AppendLine($"Details: {DeviceCOM.PortFailureExceptionMessage}");
            }

            if (CommunicationType == 0)
            {
                string availablePorts;
                try
                {
                    var ports = SerialPort.GetPortNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
                    availablePorts = ports.Length > 0 ? string.Join(", ", ports) : "none detected";
                }
                catch
                {
                    availablePorts = "unavailable";
                }
                sb.AppendLine($"Ports available on this PC: {availablePorts}");
            }

            sb.AppendLine();
            sb.Append(CommunicationType == 0
                ? "What to check: the ECT instrument is powered on and connected, PortName in App.config matches the correct port, no other program is using the port, and the cable/driver is working."
                : "What to check: the ECT instrument is powered on and connected, IP and Port in App.config match the instrument, and the network connection is working.");

            return sb.ToString();
        }

        public void BuildMenuItems()
        {
            var role = AppServices.SessionContext.CurrentRole;
            bool isAdmin = (role == Role.Admin);

            var fileList = new List<MenuItemViewModel?>();
            if (isAdmin)
            {
                fileList.Add(new MenuItemViewModel { Header = "New", mainWindow = this });
                if (isOpenWithDb || isOpenWithFile) fileList.Add(new MenuItemViewModel { Header = "Open", mainWindow = this });
                if (isSaveWithDb || isSaveWithFile) fileList.Add(new MenuItemViewModel { Header = "Save", mainWindow = this });
                if (isSaveAsWithDb || isSaveAsWithFile) fileList.Add(new MenuItemViewModel { Header = "Save As", mainWindow = this });
                if (isImportConfigWithFile) fileList.Add(new MenuItemViewModel { Header = "Import Configuration", mainWindow = this });
                if (isExportConfigWithDb || isExportConfigWithFile) fileList.Add(new MenuItemViewModel { Header = "Export Configuration", mainWindow = this });
            }

            if (isChangePasswordEnable)
            {
                fileList.Add(new MenuItemViewModel { Header = "Change Password", mainWindow = this });
            }
            fileList.Add(new MenuItemViewModel { Header = "Logout", mainWindow = this });
            if (isExitEnable)
            {
                fileList.Add(new MenuItemViewModel { Header = "Exit", mainWindow = this });
            }

            var menuList = new List<MenuItemViewModel?>
            {
                new MenuItemViewModel
                {
                    Header = "File",
                    MenuItems = new ObservableCollection<MenuItemViewModel>(fileList.OfType<MenuItemViewModel>())
                }
            };

            if (isAdmin)
            {
                var configList = new List<MenuItemViewModel?>();
                if (isChangeConfigEnable) configList.Add(new MenuItemViewModel { Header = "Change Configuration", mainWindow = this });
                if (isThresholdSettingEnable) configList.Add(new MenuItemViewModel { Header = "Threshold Setting", mainWindow = this });
                if (isAutoEllipseEnabled) configList.Add(new MenuItemViewModel { Header = "Auto Ellipse", mainWindow = this });
                if (isWriteConfigEnable) configList.Add(new MenuItemViewModel { Header = "Write Configuration", mainWindow = this });

                menuList.Add(new MenuItemViewModel
                {
                    Header = "Configuration",
                    MenuItems = new ObservableCollection<MenuItemViewModel>(configList.OfType<MenuItemViewModel>())
                });

                var logList = new List<MenuItemViewModel?>();
                if (isBatchWiseLogEnable) logList.Add(new MenuItemViewModel { Header = "Batch Wise Log", mainWindow = this });
                if (!isRenewConfig && isSerialNoLogEnable) logList.Add(new MenuItemViewModel { Header = "Serial Number Log", mainWindow = this });

                menuList.Add(new MenuItemViewModel
                {
                    Header = "View Log",
                    MenuItems = new ObservableCollection<MenuItemViewModel>(logList.OfType<MenuItemViewModel>())
                });

                if (isModbusServerEnable)
                {
                    menuList.Add(new MenuItemViewModel
                    {
                        Header = "Modbus",
                        MenuItems = new ObservableCollection<MenuItemViewModel>(new List<MenuItemViewModel?>
                        {
                            new MenuItemViewModel { Header = "Modbus Diagnostic Panel", mainWindow = this }
                        }.OfType<MenuItemViewModel>())
                    });
                }
            }

            MenuItems.Clear();
            foreach (var item in menuList.OfType<MenuItemViewModel>())
            {
                MenuItems.Add(item);
            }
        }

        public void UpdateRoleUI(Role role)
        {
            Title = $"ECT Instrument - 8F [Role: {role}]";
            BuildMenuItems();

            bool isAdmin = (role == Role.Admin);
            Visibility logVis = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (btnLog != null) btnLog.Visibility = logVis;
            if (btnLog1 != null) btnLog1.Visibility = logVis;
            if (btnLog2 != null) btnLog2.Visibility = logVis;

            Visibility resetVis = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (btnResetCounter != null) btnResetCounter.Visibility = resetVis;
            if (btnResetCounter1 != null) btnResetCounter1.Visibility = resetVis;
            if (btnResetCounter2 != null) btnResetCounter2.Visibility = resetVis;

            bool canEdit = AppServices.AuthService.Can(Permission.EditSettings);
            Visibility settingVis = canEdit ? Visibility.Visible : Visibility.Collapsed;
            Border?[] settingBorders = { D1, D2, D3, D4, D5, D6, D7, D8 };
            foreach (var b in settingBorders)
            {
                if (b != null) b.Visibility = settingVis;
            }

            if (role == Role.Operator)
            {
                if (brLastChange != null)
                {
                    brLastChange.Visibility = Visibility.Visible;
                    _ = RefreshLastChangeLineAsync();
                }
            }
            else
            {
                if (brLastChange != null)
                {
                    brLastChange.Visibility = Visibility.Collapsed;
                }
            }
        }

        public void ShowChangePasswordDialog()
        {
            var dlg = new ChangePasswordDialog(AppServices.AuthService)
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            dlg.ShowDialog();
        }

        public void PerformLogout()
        {
            string beforeHash = ComputeConfigHash();
            System.Diagnostics.Debug.WriteLine($"[Auth Logout] In-memory config hash before logout: {beforeHash}");

            AppServices.AuthService.LogAuditAsync("Logout", AppServices.SessionContext.CurrentRole, $"User triggered Logout. ConfigHash: {beforeHash}");
            AppServices.SessionContext.ClearSession();

            var loginDlg = new LoginDialog(AppServices.AuthService)
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            bool? result = loginDlg.ShowDialog();
            if (result != true || !AppServices.SessionContext.IsAuthenticated)
            {
                AppServices.AuthService.LogAuditAsync("ExitNoAuth", null, "Application exited from logout prompt");
                Application.Current.Shutdown();
                return;
            }

            string afterHash = ComputeConfigHash();
            System.Diagnostics.Debug.WriteLine($"[Auth Logout] In-memory config hash after login: {afterHash}");
            AppServices.AuthService.LogAuditAsync("LoginSuccess", AppServices.SessionContext.CurrentRole, $"Re-login after logout. ConfigHash: {afterHash}");

            if (AppServices.SessionContext.CurrentRole == Role.Operator)
            {
                _ = App.ShowOperatorLastChangeNoticeAsync(this);
            }
        }

        public async Task RefreshLastChangeLineAsync()
        {
            try
            {
                var latest = await AppServices.ConfigChangeRepository.GetLatestChangeAsync();
                if (latest == null)
                {
                    txtLastChange.Text = "No configuration changes recorded.";
                    txtLastChange.Tag = null;
                }
                else
                {
                    string timeStr = latest.ChangedAt.ToLocalTime().ToString("dd-MMM-yyyy HH:mm");
                    txtLastChange.Text = $"Last change: {timeStr} ({latest.ChangedByRole}) – {latest.Area}: {latest.Summary}";
                    txtLastChange.Tag = latest;
                }
            }
            catch
            {
                txtLastChange.Text = "Last change: unavailable";
                txtLastChange.Tag = null;
            }
        }

        private void LastChange_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (txtLastChange.Tag is ConfigChangeLogEntry entry)
            {
                var detailsDlg = new ConfigChangeDetailsDialog(entry)
                {
                    Owner = this,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                detailsDlg.ShowDialog();
            }
            else if (txtLastChange.Text == "No configuration changes recorded.")
            {
                MessageBox.Show("No configuration changes recorded.", "Configuration History", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        public static string ComputeConfigHash()
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var sb = new System.Text.StringBuilder();
            if (DeviceCOM.channelDatas != null)
            {
                foreach (var ch in DeviceCOM.channelDatas.OrderBy(c => c.Id))
                {
                    sb.Append($"Ch:{ch.Id},Tx:{ch.TxStrength};");
                    if (ch.graphDatas != null)
                    {
                        foreach (var g in ch.graphDatas.OrderBy(gd => gd.Id))
                        {
                            sb.Append($"G:{g.Id},F:{g.freq},G:{g.gain},P:{g.phase},E:{g.isEnable};");
                            if (g.ellipses != null)
                            {
                                foreach (var el in g.ellipses.OrderBy(e => e.Id))
                                {
                                    sb.Append($"E:{el.Id},{el.height:F2},{el.width:F2},{el.ex:F2},{el.ey:F2},{el.angel:F2};");
                                }
                            }
                        }
                    }
                }
            }
            byte[] hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
            return Convert.ToHexString(hash);
        }



        private bool ValidateMachine()
        {
            try
            {
                bool isValidationRequired = false;
                string? isValStr = System.Configuration.ConfigurationManager.AppSettings["IsMachineValidationRequired"];
                if (!string.IsNullOrEmpty(isValStr) && bool.TryParse(isValStr, out bool req))
                {
                    isValidationRequired = req;
                }

                if (!isValidationRequired)
                {
                    return true;
                }

                string filePath = @"C:\ProgramData\Eddy\Config.txt";

                // 1. Configuration file does not exist
                if (!File.Exists(filePath))
                {
                    string localConfig = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config.txt");
                    if (File.Exists(localConfig))
                    {
                        filePath = localConfig;
                    }
                    else
                    {
                        MessageBox.Show(
                            "The application configuration file could not be found.\n\n" +
                            "Please contact your administrator to obtain a valid configuration file.",
                            "Configuration Required",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);

                        return false;
                    }
                }

                // 2. Read encrypted configuration
                string encryptedText = File.ReadAllText(filePath).Trim();

                if (string.IsNullOrWhiteSpace(encryptedText))
                {
                    MessageBox.Show(
                        "The application configuration file is empty.\n\n" +
                        "Please contact your administrator for a valid configuration file.",
                        "Invalid Configuration",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                // 3. AES Key
                byte[] key = Encoding.UTF8.GetBytes("12345678901234567890123456789012");

                // 4. AES IV
                byte[] iv = Encoding.UTF8.GetBytes("1234567890123456");

                // 5. Convert Base64
                byte[] encryptedBytes;

                try
                {
                    encryptedBytes = Convert.FromBase64String(encryptedText);
                }
                catch
                {
                    MessageBox.Show(
                        "The application configuration file is invalid or corrupted.\n\n" +
                        "Please contact your administrator for a valid configuration file.",
                        "Invalid Configuration",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                string json;

                // 6. Decrypt configuration
                using (Aes aes = Aes.Create())
                {
                    aes.Key = key;
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;

                    using MemoryStream ms =
                        new MemoryStream(encryptedBytes);

                    using CryptoStream cs =
                        new CryptoStream(
                            ms,
                            aes.CreateDecryptor(),
                            CryptoStreamMode.Read);

                    using StreamReader reader =
                        new StreamReader(cs);

                    json = reader.ReadToEnd();
                }

                // 7. Parse JSON
                using JsonDocument document =JsonDocument.Parse(json);

                JsonElement root = document.RootElement;

                // 8. Get configured Machine ID
                if (!root.TryGetProperty(
                        "MachineId",
                        out JsonElement machineIdElement))
                {
                    MessageBox.Show(
                        "The configuration file is missing required machine information.\n\n" +
                        "Please contact your administrator for a valid configuration file.",
                        "Invalid Configuration",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                string configuredMachineId =
                    machineIdElement.GetString()?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(configuredMachineId))
                {
                    MessageBox.Show(
                        "The configuration file does not contain valid machine information.\n\n" +
                        "Please contact your administrator for assistance.",
                        "Invalid Configuration",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                // 9. Generate current machine ID
                string currentMachineId = GetMachineId();

                if (string.IsNullOrWhiteSpace(currentMachineId))
                {
                    MessageBox.Show(
                        "Unable to verify this computer.\n\n" +
                        "Please contact your administrator for assistance.",
                        "Machine Verification Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                // 10. Compare Machine IDs
                if (!string.Equals(
                        configuredMachineId,
                        currentMachineId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        "This configuration is not authorized for this computer.\n\n" +
                        "Please contact your administrator to obtain a configuration " +
                        "file assigned to this computer.",
                        "Machine Verification Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return false;
                }

                // Machine verified successfully
                return true;
            }
            catch (CryptographicException)
            {
                MessageBox.Show(
                    "The application configuration could not be verified.\n\n" +
                    "Please contact your administrator for a valid configuration file.",
                    "Configuration Verification Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return false;
            }
            //catch (JsonException)
            //{
            //    MessageBox.Show(
            //        "The application configuration is invalid or corrupted.\n\n" +
            //        "Please contact your administrator for a valid configuration file.",
            //        "Invalid Configuration",
            //        MessageBoxButton.OK,
            //        MessageBoxImage.Error);

            //    return false;
            //}
            catch
            {
                MessageBox.Show(
                    "The application could not verify its configuration.\n\n" +
                    "Please contact your administrator for assistance.",
                    "Configuration Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return false;
            }
        }

        private string GetMachineId()
        {
            try
            {
                string cpuId =
                    GetWmiValue("Win32_Processor", "ProcessorId");

                string biosSerial =
                    GetWmiValue("Win32_BIOS", "SerialNumber");

                string boardSerial =
                    GetWmiValue("Win32_BaseBoard", "SerialNumber");

                string systemUuid =
                    GetWmiValue("Win32_ComputerSystemProduct", "UUID");

                string diskSerial =
                    GetWmiValue("Win32_DiskDrive", "SerialNumber");

                // Normalize values
                cpuId = Normalize(cpuId);
                biosSerial = Normalize(biosSerial);
                boardSerial = Normalize(boardSerial);
                systemUuid = Normalize(systemUuid);
                diskSerial = Normalize(diskSerial);

                // Check if all hardware information is unavailable
                if (string.IsNullOrWhiteSpace(cpuId) &&
                    string.IsNullOrWhiteSpace(biosSerial) &&
                    string.IsNullOrWhiteSpace(boardSerial) &&
                    string.IsNullOrWhiteSpace(systemUuid) &&
                    string.IsNullOrWhiteSpace(diskSerial))
                {
                    return string.Empty;
                }

                // IMPORTANT:
                // This MUST be exactly the same in MachineInfo.
                string combined =
                    $"CPU:{cpuId}|" +
                    $"BIOS:{biosSerial}|" +
                    $"BOARD:{boardSerial}|" +
                    $"UUID:{systemUuid}|" +
                    $"DISK:{diskSerial}";

                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash =
                        sha.ComputeHash(
                            Encoding.UTF8.GetBytes(combined));

                    StringBuilder sb = new StringBuilder();

                    foreach (byte b in hash)
                    {
                        sb.Append(b.ToString("X2"));
                    }

                    return sb.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return value.Trim().ToUpperInvariant();
        }

        private string GetWmiValue(string className,string propertyName)
        {
            try
            {
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(
                        $"SELECT {propertyName} FROM {className}"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        return obj[propertyName]?.ToString() ?? "";
                    }
                }
            }
            catch
            {
            }

            return string.Empty;
        }

        private void Client_DataReceived(object sender, string data)
        {
            ProcessCode(data);
        }

        private void Client_Disconnected(object sender, EventArgs e)
        {

        }

        private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            if (IsExiting || DeviceCOM.IsClosing) return;
            System.Threading.Thread.Sleep(20);
            if (IsExiting || DeviceCOM.IsClosing) return;
            if (_serialPort == null) return;
            string data = _serialPort.ReadExisting();
            ProcessCode(data);
        }

        private void SafeInvoke(Action action)
        {
            if (IsExiting || DeviceCOM.IsClosing || Dispatcher.HasShutdownStarted) return;
            try
            {
                Dispatcher.Invoke(DispatcherPriority.Normal, TimeSpan.FromMilliseconds(500), action);
            }
            catch (TimeoutException) { }
            catch (TaskCanceledException) { }
        }

        private void ProcessCode(string data)
        {
            try
            {
                if ((DateTime.Now - CodeReadTime).TotalMilliseconds > CodeReadGapInMS)
                {
                    // Read all available data                    
                    SafeInvoke(() =>
                    {
                        lblCode.Content = data;
                    });
                    if (data != null && !data.ToLower().Contains("error"))
                    {
                        CodeReadTime = DateTime.Now;
                        if (DeviceCOM.IsSystemBusy)
                        {
                            SafeInvoke(() =>
                            {
                                lblCode.Content = "System is busy so you can not perform this command, please wait...";
                            });
                        }
                        else
                        {

                            if (DeviceCOM.IsBalanceRequired)
                            {
                                SafeInvoke(() =>
                                {
                                    lblCode.Content = "Unable to test because of balance command is required!";
                                });
                            }
                            else
                            {
                                if (DeviceCOM.IsLogEnable)
                                {
                                    DeviceCOM.IsLogDisable = false;
                                    DeviceCOM.IsAutoEllipseActive = false;
                                    DeviceCOM.Code = data;
                                    BalanceTest balanceTest = new BalanceTest() { FC = 17, CN = 0 };

                                    bool rat = false;
                                    var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);

                                    if (portCOM != null)
                                    {
                                        if (IsJSON)
                                        {
                                            rat = portCOM.WriteData(JsonConvert.SerializeObject(balanceTest));
                                        }
                                        else
                                        {
                                            byte[] data1 = new byte[6];
                                            data1[0] = Convert.ToByte(2);
                                            data1[1] = Convert.ToByte(17);
                                            data1[2] = Convert.ToByte(1);
                                            data1[3] = Convert.ToByte(0);

                                            rat = portCOM.WriteDataInBytes(data1);
                                        }
                                    }

                                    if (!rat)
                                    {
                                        SafeInvoke(() =>
                                        {
                                            lblCode.Content = "Unable to start test due to the error in the communication!";
                                        });
                                    }
                                    else
                                    {
                                        if (DeviceCOM.IsBalanceRequired)
                                        {
                                            SafeInvoke(() =>
                                            {
                                                lblCode.Content = "Unable to start test because of balance command is required!";
                                            });
                                            DeviceCOM.IsBalanceRequired = false;
                                        }
                                        if (DeviceCOM.IsBinRequired)
                                        {
                                            SafeInvoke(() =>
                                            {
                                                lblCode.Content = "Please put the previous component to NG bin before starting the test!";
                                            });
                                            DeviceCOM.IsBinRequired = false;
                                        }
                                    }
                                }
                                else
                                {
                                    SafeInvoke(() =>
                                    {
                                        lblCode.Content = "Please start log before scan the QR code!";
                                    });
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                //Console.WriteLine("Error reading data: " + ex.Message);
            }
        }

        void SetFrequencey()
        {

            if (FrequencyNo == 4 || FrequencyNo == 1 || modeApp == 1)
            {
                if (modeApp == 1)
                {
                    BoxSize4 = 670;
                    seqLength = BoxSize4;
                    FrequencyNo = 1;
                }

                Grid.SetRow(br3, 1);
                Grid.SetColumn(br3, 1);
                Grid.SetRow(br4, 1);
                Grid.SetColumn(br4, 2);

                buttonbar2.Visibility = Visibility.Visible;
                buttonbar1.Visibility = Visibility.Hidden;
                counterbar2.Visibility = Visibility.Visible;
                counterbar1.Visibility = Visibility.Hidden;

                menuHeight.Height = new GridLength(0.35, GridUnitType.Star);
                chennelHeight.Height = new GridLength(0.5, GridUnitType.Star);
                buttonBarWidth.Width = new GridLength(1, GridUnitType.Star);
                FrequencySpaceCol3.Width = new GridLength(0, GridUnitType.Star);
                FrequencySpaceCol4.Width = new GridLength(0, GridUnitType.Star);
                buttonBarHeight.Height = new GridLength(0, GridUnitType.Star);

                br5.Visibility = Visibility.Hidden;
                br6.Visibility = Visibility.Hidden;
                br7.Visibility = Visibility.Hidden;
                br8.Visibility = Visibility.Hidden;

                if (FrequencyNo == 1 || modeApp == 1)
                {
                    br2.Visibility = Visibility.Hidden;
                    br3.Visibility = Visibility.Hidden;
                    br4.Visibility = Visibility.Hidden;
                }

            }
        }

        public string Reverse(string Input)
        {

            // Converting string to character array 
            char[] charArray = Input.ToCharArray();

            // Declaring an empty string
            string reversedString = String.Empty;

            int length, index;
            length = charArray.Length - 1;
            index = length;

            // Iterating the each character from right to left  
            while (index > -1)
            {

                // Appending character to the reversedstring.
                reversedString = reversedString + charArray[index];
                index--;
            }

            // Return the reversed string.
            return reversedString;
        }

        private readonly _8F.Services.ILicensingService _licensingService = new _8F.Services.LicensingService();

        private void CheckSerailNumber()
        {
            var serial = portCOM?.GetSeialNumber();
            if (serial == null) return;
            string configSerial = System.Configuration.ConfigurationManager.AppSettings["SerialNumber"] ?? string.Empty;

            IsSerialmatch = _licensingService.ValidateSerialNumber(serial.S1, serial.S2, serial.S, configSerial);

            if (!IsSerialmatch)
            {
                MessageBox.Show("Serial number is mistmatch!", "System Information");
                this.Close();
            }
        }

        private void dispatcherTimer_Tick(object? sender, EventArgs e)
        {
            //if (!IsSerialmatch)
            //{
            //    CheckSerailNumber();
            //}

            if (DeviceCOM.IsSystemBusy)
            {
                brStatus.Background = new SolidColorBrush(Colors.Red);
                if (mode == 0)
                {
                    if (DeviceCOM.busyStamp.AddSeconds(30) < System.DateTime.Now)
                    {
                        DeviceCOM.IsSystemBusy = false;
                        lblCode.Content = "";
                    }
                }
            }
            else
            {
                brStatus.Background = new SolidColorBrush(Colors.Green);
            }

            int pendingCh = DeviceCOM.PendingAutoSwitchChannel;
            if (pendingCh != 0 && (pendingCh < 1 || pendingCh > chNo))
            {
                DeviceCOM.PendingAutoSwitchChannel = 0;
            }
            else if (pendingCh >= 1 && pendingCh <= chNo &&
                !DeviceCOM.IsSystemBusy &&
                !DeviceCOM.IsBalanceBusyEnable &&
                !DeviceCOM.IsResponseClearRequired &&
                !DeviceCOM.IsAutoEllipseActive &&
                !_isCoilErrorPopupOpen &&
                !MenuItemViewModel.IsFileOpBusy &&
                !System.Windows.Interop.ComponentDispatcher.IsThreadModal)
            {
                DeviceCOM.PendingAutoSwitchChannel = 0;
                SelectChannel(pendingCh);
            }

            if (DeviceCOM.IsResponseRefreshRequired)
            {
                RefreshResponse();

                var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;

                var cnt = DeviceCOM.counter.FirstOrDefault(c => c.Id == SChId) ?? DeviceCOM.counter.FirstOrDefault(c => c.Id == 0);
                if (cnt != null)
                {
                    lblTCount.Content = "Total Count - " + cnt.ResultCount.ToString();
                    lblOkCount.Content = "OK Count - " + cnt.ResultOkCount.ToString();
                    lblNotOkCount.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();

                    lblTCount1.Content = "Total Count - " + cnt.ResultCount.ToString();
                    lblOkCount1.Content = "OK Count - " + cnt.ResultOkCount.ToString();
                    lblNotOkCount1.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();

                    lblTCount2.Content = "Total Count - " + cnt.ResultCount.ToString();
                    lblOkCount2.Content = "OK Count - " + cnt.ResultOkCount.ToString();
                    lblNotOkCount2.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();
                }

                DeviceCOM.IsResponseRefreshRequired = false;

                lblCode.Content = "";
            }

            if (DeviceCOM.IsResponseClearRequired)
            {
                //ClearGraphData();

                //foreach (var ch in DeviceCOM.channelDatas)
                //{
                //    var rData = "{\"FC\":20,\"CN\":1,\"OR\":0,\"FD\":[{\"FN\":1,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":2,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":3,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":4,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":5,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":6,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":7,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":8,\"R\":0,\"X\":0,\"Y\":0}]}";
                //    var res = JsonConvert.DeserializeObject<Response>(rData);
                //    res.CN = ch.Id;
                //    res.IsBalacenced = true;
                //    DeviceCOM.responses.Add(res);
                //}

                var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;
                if (DeviceCOM.IsBalanceAll)
                {
                    ClearGraphData();
                }
                else
                {
                    ClearGraphDataByChId(Convert.ToInt32(SChId));
                }

                foreach (var ch in DeviceCOM.channelDatas)
                {
                    if (DeviceCOM.IsBalanceAll || ch.IsSeleted)
                    {
                        var rData = "{\"FC\":20,\"CN\":1,\"OR\":0,\"FD\":[{\"FN\":1,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":2,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":3,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":4,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":5,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":6,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":7,\"R\":0,\"X\":0,\"Y\":0},{\"FN\":8,\"R\":0,\"X\":0,\"Y\":0}]}";
                        var res = JsonConvert.DeserializeObject<Response>(rData);
                        if (res != null)
                        {
                            res.CN = ch.Id;
                            res.IsBalacenced = true;
                            DeviceCOM.responses.Add(res);
                        }
                    }
                }

                DeviceCOM.IsResponseRefreshRequired = true;
                DeviceCOM.IsResponseClearRequired = false;

            }

            if (DeviceCOM.ERRCode == 16)
            {
                DeviceCOM.ERRCode = 0;
                MessageBox.Show("Balance Operation failed, please reboot the ECT Instrument.", "Error Information");
            }
            else if (DeviceCOM.ERRCode == 17)
            {
                DeviceCOM.ERRCode = 0;
                MessageBox.Show("Test failed, please reconfigure and rebalance the ECT Instrument.", "Error Information");
            }
            else if (DeviceCOM.ERRCode == 19)
            {
                DeviceCOM.ERRCode = 0;
                MessageBox.Show("Test failed, please reconfigure and rebalance the ECT Instrument.", "Error Information");
            }
            else if (DeviceCOM.ERRCode == 26 || DeviceCOM.ERRCode == 27 || DeviceCOM.ERRCode == 28)
            {
                int err = DeviceCOM.ERRCode;
                bool fromBalance = DeviceCOM.IsBalanceCoilError;
                DeviceCOM.ERRCode = 0;
                DeviceCOM.IsBalanceCoilError = false;

                if (fromBalance && !_isCoilErrorPopupOpen)
                {
                    string message = err switch
                    {
                        26 => "Master coil missing",
                        27 => "Test coil missing",
                        _ => "Master and Test coil missing"
                    };

                    _isCoilErrorPopupOpen = true;
                    try
                    {
                        MessageBox.Show(this, message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    finally
                    {
                        _isCoilErrorPopupOpen = false;
                    }
                }
            }

            try
            {
                if (!IsExiting && !DeviceCOM.IsClosing && !Dispatcher.HasShutdownStarted && _serialPort != null && !_serialPort.IsOpen)
                {
                    _serialPort.Open();
                }
            }
            catch
            {

            }

        }

        public void InitialGraphData(bool IsPayLaod)
        {
            if (IsPayLaod)
            {
                ClearGraphData();

                br1_rec1.Height = seqLength;
                br1_rec1.Width = seqLength;
                Canvas.SetLeft(br1_can1, seqLength);
                br1_rec2.Width = seqLength;
                Canvas.SetTop(br1_rec2, seqLength / 2);
                br1_rec3.Height = seqLength;
                Canvas.SetLeft(br1_rec3, seqLength / 2);
                Canvas.SetLeft(rResult1, seqLength - 25);
                Canvas.SetTop(rResult1, seqLength - 25);
                Canvas.SetLeft(cnBr1, seqLength / 2);
                Canvas.SetTop(cnBr1, seqLength / 2);
                Canvas.SetTop(D1, seqLength - 25);

                br2_rec1.Height = seqLength;
                br2_rec1.Width = seqLength;
                Canvas.SetLeft(br2_can1, seqLength);
                br2_rec2.Width = seqLength;
                Canvas.SetTop(br2_rec2, seqLength / 2);
                br2_rec3.Height = seqLength;
                Canvas.SetLeft(br2_rec3, seqLength / 2);
                Canvas.SetLeft(rResult2, seqLength - 25);
                Canvas.SetTop(rResult2, seqLength - 25);
                Canvas.SetLeft(cnBr2, seqLength / 2);
                Canvas.SetTop(cnBr2, seqLength / 2);
                Canvas.SetTop(D2, seqLength - 25);

                br3_rec1.Height = seqLength;
                br3_rec1.Width = seqLength;
                Canvas.SetLeft(br3_can1, seqLength);
                br3_rec2.Width = seqLength;
                Canvas.SetTop(br3_rec2, seqLength / 2);
                br3_rec3.Height = seqLength;
                Canvas.SetLeft(br3_rec3, seqLength / 2);
                Canvas.SetLeft(rResult3, seqLength - 25);
                Canvas.SetTop(rResult3, seqLength - 25);
                Canvas.SetLeft(cnBr3, seqLength / 2);
                Canvas.SetTop(cnBr3, seqLength / 2);
                Canvas.SetTop(D3, seqLength - 25);

                br4_rec1.Height = seqLength;
                br4_rec1.Width = seqLength;
                Canvas.SetLeft(br4_can1, seqLength);
                br4_rec2.Width = seqLength;
                Canvas.SetTop(br4_rec2, seqLength / 2);
                br4_rec3.Height = seqLength;
                Canvas.SetLeft(br4_rec3, seqLength / 2);
                Canvas.SetLeft(rResult4, seqLength - 25);
                Canvas.SetTop(rResult4, seqLength - 25);
                Canvas.SetLeft(cnBr4, seqLength / 2);
                Canvas.SetTop(cnBr4, seqLength / 2);
                Canvas.SetTop(D4, seqLength - 25);

                br5_rec1.Height = seqLength;
                br5_rec1.Width = seqLength;
                Canvas.SetLeft(br5_can1, seqLength);
                br5_rec2.Width = seqLength;
                Canvas.SetTop(br5_rec2, seqLength / 2);
                br5_rec3.Height = seqLength;
                Canvas.SetLeft(br5_rec3, seqLength / 2);
                Canvas.SetLeft(rResult5, seqLength - 25);
                Canvas.SetTop(rResult5, seqLength - 25);
                Canvas.SetLeft(cnBr5, seqLength / 2);
                Canvas.SetTop(cnBr5, seqLength / 2);
                Canvas.SetTop(D5, seqLength - 25);

                br6_rec1.Height = seqLength;
                br6_rec1.Width = seqLength;
                Canvas.SetLeft(br6_can1, seqLength);
                br6_rec2.Width = seqLength;
                Canvas.SetTop(br6_rec2, seqLength / 2);
                br6_rec3.Height = seqLength;
                Canvas.SetLeft(br6_rec3, seqLength / 2);
                Canvas.SetLeft(rResult6, seqLength - 25);
                Canvas.SetTop(rResult6, seqLength - 25);
                Canvas.SetLeft(cnBr6, seqLength / 2);
                Canvas.SetTop(cnBr6, seqLength / 2);
                Canvas.SetTop(D6, seqLength - 25);

                br7_rec1.Height = seqLength;
                br7_rec1.Width = seqLength;
                Canvas.SetLeft(br7_can1, seqLength);
                br7_rec2.Width = seqLength;
                Canvas.SetTop(br7_rec2, seqLength / 2);
                br7_rec3.Height = seqLength;
                Canvas.SetLeft(br7_rec3, seqLength / 2);
                Canvas.SetLeft(rResult7, seqLength - 25);
                Canvas.SetTop(rResult7, seqLength - 25);
                Canvas.SetLeft(cnBr7, seqLength / 2);
                Canvas.SetTop(cnBr7, seqLength / 2);
                Canvas.SetTop(D7, seqLength - 25);

                br8_rec1.Height = seqLength;
                br8_rec1.Width = seqLength;
                Canvas.SetLeft(br8_can1, seqLength);
                br8_rec2.Width = seqLength;
                Canvas.SetTop(br8_rec2, seqLength / 2);
                br8_rec3.Height = seqLength;
                Canvas.SetLeft(br8_rec3, seqLength / 2);
                Canvas.SetLeft(rResult8, seqLength - 25);
                Canvas.SetTop(rResult8, seqLength - 25);
                Canvas.SetLeft(cnBr8, seqLength / 2);
                Canvas.SetTop(cnBr8, seqLength / 2);
                Canvas.SetTop(D8, seqLength - 25);
                foreach (var lb in new[] { LockD1, LockD2, LockD3, LockD4, LockD5, LockD6, LockD7, LockD8 })
                {
                    Canvas.SetTop(lb, seqLength - 25);
                }

                for (int i = 10; i < seqLength; i = i + 10)
                {
                    Rectangle r1 = new Rectangle();
                    r1.Height = .2;
                    r1.Width = seqLength;
                    Canvas.SetLeft(r1, 0);
                    Canvas.SetTop(r1, i);
                    r1.Stroke = new SolidColorBrush(Colors.Black);
                    r1.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas1.Children.Add(r1);

                    Rectangle r2 = new Rectangle();
                    r2.Height = .2;
                    r2.Width = seqLength;
                    Canvas.SetLeft(r2, 0);
                    Canvas.SetTop(r2, i);
                    r2.Stroke = new SolidColorBrush(Colors.Black);
                    r2.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas2.Children.Add(r2);

                    Rectangle r3 = new Rectangle();
                    r3.Height = .2;
                    r3.Width = seqLength;
                    Canvas.SetLeft(r3, 0);
                    Canvas.SetTop(r3, i);
                    r3.Stroke = new SolidColorBrush(Colors.Black);
                    r3.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas3.Children.Add(r3);

                    Rectangle r4 = new Rectangle();
                    r4.Height = .2;
                    r4.Width = seqLength;
                    Canvas.SetLeft(r4, 0);
                    Canvas.SetTop(r4, i);
                    r4.Stroke = new SolidColorBrush(Colors.Black);
                    r4.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas4.Children.Add(r4);

                    Rectangle r5 = new Rectangle();
                    r5.Height = .2;
                    r5.Width = seqLength;
                    Canvas.SetLeft(r5, 0);
                    Canvas.SetTop(r5, i);
                    r5.Stroke = new SolidColorBrush(Colors.Black);
                    r5.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas5.Children.Add(r5);

                    Rectangle r6 = new Rectangle();
                    r6.Height = .2;
                    r6.Width = seqLength;
                    Canvas.SetLeft(r6, 0);
                    Canvas.SetTop(r6, i);
                    r6.Stroke = new SolidColorBrush(Colors.Black);
                    r6.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas6.Children.Add(r6);

                    Rectangle r7 = new Rectangle();
                    r7.Height = .2;
                    r7.Width = seqLength;
                    Canvas.SetLeft(r7, 0);
                    Canvas.SetTop(r7, i);
                    r7.Stroke = new SolidColorBrush(Colors.Black);
                    r7.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas7.Children.Add(r7);

                    Rectangle r8 = new Rectangle();
                    r8.Height = .2;
                    r8.Width = seqLength;
                    Canvas.SetLeft(r8, 0);
                    Canvas.SetTop(r8, i);
                    r8.Stroke = new SolidColorBrush(Colors.Black);
                    r8.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas8.Children.Add(r8);

                    Rectangle rectangle1 = new Rectangle();
                    rectangle1.Height = seqLength;
                    rectangle1.Width = .1;
                    Canvas.SetLeft(rectangle1, i);
                    Canvas.SetTop(rectangle1, 0);
                    rectangle1.Stroke = new SolidColorBrush(Colors.Black);
                    rectangle1.Fill = new SolidColorBrush(Colors.LightGray);


                    Rectangle rr1 = new Rectangle();
                    rr1.Height = seqLength;
                    rr1.Width = .2;
                    Canvas.SetLeft(rr1, i);
                    Canvas.SetTop(rr1, 0);
                    rr1.Stroke = new SolidColorBrush(Colors.Black);
                    rr1.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas1.Children.Add(rr1);

                    Rectangle rr2 = new Rectangle();
                    rr2.Height = seqLength;
                    rr2.Width = .2;
                    Canvas.SetLeft(rr2, i);
                    Canvas.SetTop(rr2, 0);
                    rr2.Stroke = new SolidColorBrush(Colors.Black);
                    rr2.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas2.Children.Add(rr2);

                    Rectangle rr3 = new Rectangle();
                    rr3.Height = seqLength;
                    rr3.Width = .2;
                    Canvas.SetLeft(rr3, i);
                    Canvas.SetTop(rr3, 0);
                    rr3.Stroke = new SolidColorBrush(Colors.Black);
                    rr3.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas3.Children.Add(rr3);

                    Rectangle rr4 = new Rectangle();
                    rr4.Height = seqLength;
                    rr4.Width = .2;
                    Canvas.SetLeft(rr4, i);
                    Canvas.SetTop(rr4, 0);
                    rr4.Stroke = new SolidColorBrush(Colors.Black);
                    rr4.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas4.Children.Add(rr4);

                    Rectangle rr5 = new Rectangle();
                    rr5.Height = seqLength;
                    rr5.Width = .2;
                    Canvas.SetLeft(rr5, i);
                    Canvas.SetTop(rr5, 0);
                    rr5.Stroke = new SolidColorBrush(Colors.Black);
                    rr5.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas5.Children.Add(rr5);

                    Rectangle rr6 = new Rectangle();
                    rr6.Height = seqLength;
                    rr6.Width = .2;
                    Canvas.SetLeft(rr6, i);
                    Canvas.SetTop(rr6, 0);
                    rr6.Stroke = new SolidColorBrush(Colors.Black);
                    rr6.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas6.Children.Add(rr6);

                    Rectangle rr7 = new Rectangle();
                    rr7.Height = seqLength;
                    rr7.Width = .2;
                    Canvas.SetLeft(rr7, i);
                    Canvas.SetTop(rr7, 0);
                    rr7.Stroke = new SolidColorBrush(Colors.Black);
                    rr7.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas7.Children.Add(rr7);

                    Rectangle rr8 = new Rectangle();
                    rr8.Height = seqLength;
                    rr8.Width = .2;
                    Canvas.SetLeft(rr8, i);
                    Canvas.SetTop(rr8, 0);
                    rr8.Stroke = new SolidColorBrush(Colors.Black);
                    rr8.Fill = new SolidColorBrush(Colors.LightGray);
                    Canvas8.Children.Add(rr8);
                }
            }
            DeviceCOM.channelDatas = new List<ChannelData>();

            ChannelData channelData = new ChannelData();
            channelData.Id = 1;
            channelData.IsSeleted = true;
            channelData.graphDatas = IniGdata();
            DeviceCOM.channelDatas.Add(channelData);

            ChannelData channelData1 = new ChannelData();
            channelData1.Id = 2;
            channelData1.graphDatas = IniGdata();
            DeviceCOM.channelDatas.Add(channelData1);

            ChannelData channelData2 = new ChannelData();
            channelData2.Id = 3;
            channelData2.graphDatas = IniGdata();
            DeviceCOM.channelDatas.Add(channelData2);

            ChannelData channelData3 = new ChannelData();
            channelData3.Id = 4;
            channelData3.graphDatas = IniGdata();
            DeviceCOM.channelDatas.Add(channelData3);

            btnCh1.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh2.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh3.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh4.Background = new SolidColorBrush(Colors.DarkGray);

            btnCh1.Background = new SolidColorBrush(Colors.Green);
        }

        public List<GraphData> IniGdata()
        {
            List<GraphData> graphDatas = new List<GraphData>();

            GraphData graphD1 = new GraphData();
            graphD1.Id = 1;
            graphD1.Name = "D1";
            Ellips elliplse1 = new Ellips();
            elliplse1.Id = 1;
            graphD1.ellipses.Add(elliplse1);
            graphDatas.Add(graphD1);

            GraphData graphD2 = new GraphData();
            graphD2.Id = 2;
            graphD2.Name = "D2";
            Ellips elliplse2 = new Ellips();
            elliplse2.Id = 1;
            graphD2.ellipses.Add(elliplse2);
            graphDatas.Add(graphD2);

            GraphData graphD3 = new GraphData();
            graphD3.Id = 3;
            graphD3.Name = "D3";
            Ellips elliplse3 = new Ellips();
            elliplse3.Id = 1;
            graphD3.ellipses.Add(elliplse3);
            graphDatas.Add(graphD3);

            GraphData graphD4 = new GraphData();
            graphD4.Id = 4;
            graphD4.Name = "D4";
            Ellips elliplse4 = new Ellips();
            elliplse4.Id = 1;
            graphD4.ellipses.Add(elliplse4);
            graphDatas.Add(graphD4);

            GraphData graphD5 = new GraphData();
            graphD5.Id = 5;
            graphD5.Name = "D5";
            Ellips elliplse5 = new Ellips();
            elliplse5.Id = 1;
            graphD5.ellipses.Add(elliplse5);
            graphDatas.Add(graphD5);

            GraphData graphD6 = new GraphData();
            graphD6.Id = 6;
            graphD6.Name = "D6";
            Ellips elliplse6 = new Ellips();
            elliplse6.Id = 1;
            graphD6.ellipses.Add(elliplse6);
            graphDatas.Add(graphD6);

            GraphData graphD7 = new GraphData();
            graphD7.Id = 7;
            graphD7.Name = "D7";
            Ellips elliplse7 = new Ellips();
            elliplse7.Id = 1;
            graphD7.ellipses.Add(elliplse7);
            graphDatas.Add(graphD7);

            GraphData graphD8 = new GraphData();
            graphD8.Id = 8;
            graphD8.Name = "D8";
            Ellips elliplse8 = new Ellips();
            elliplse8.Id = 1;
            graphD8.ellipses.Add(elliplse8);
            graphDatas.Add(graphD8);

            return graphDatas;
        }

        public bool ImplementChanges(int ChangeType, int? targetChannelId = null)
        {
            bool? rat = null;
            if (portCOM != null && ChangeType == 0 && !targetChannelId.HasValue)
            {
                FrequencyCount frequencyCount = new FrequencyCount() { FC = 1, C = FrequencyNo, NC = chNo };
                Mode _mode = new Mode() { FC = 2, M = 0 };

                var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
                if (IsJSON)
                {
                    portCOM.WriteData(JsonConvert.SerializeObject(frequencyCount));
                    portCOM.WriteData(JsonConvert.SerializeObject(_mode));
                }
                else
                {
                    byte[] data = new byte[7];
                    data[0] = Convert.ToByte(2);
                    data[1] = Convert.ToByte(1);
                    data[2] = Convert.ToByte(2);
                    data[3] = Convert.ToByte(chNo);
                    data[4] = Convert.ToByte(FrequencyNo);

                    portCOM.WriteDataInBytes(data);

                    byte[] data1 = new byte[6];
                    data1[0] = Convert.ToByte(2);
                    data1[1] = Convert.ToByte(2);
                    data1[2] = Convert.ToByte(1);
                    data1[3] = Convert.ToByte(0);

                    portCOM.WriteDataInBytes(data1);
                }

            }

            foreach (var ch in DeviceCOM.channelDatas)
            {
                if (ch.Id <= chNo && (!targetChannelId.HasValue || ch.Id == targetChannelId.Value))
                {
                    FrequencyWrite frequencyWrite = new FrequencyWrite();
                    frequencyWrite.FC = 4;
                    frequencyWrite.CN = ch.Id;
                    frequencyWrite.T = ch.TxStrength;
                    frequencyWrite.FD = new List<Frequency>();

                    ElliplseWrite ellipseWrite = new ElliplseWrite();
                    ellipseWrite.FC = 5;
                    ellipseWrite.CN = ch.Id;
                    ellipseWrite.FD = new List<Frequ>();

                    foreach (GraphData graphData in ch.graphDatas)
                    {
                        if (ch.IsSeleted == true)
                        {
                            // Gdata.isEnable enable/disable the frequency graph 

                            if (graphData.Id == 1)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq1.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr1, graphData);

                                    br1_rec1.Fill = enableColor;
                                    D1.IsEnabled = true;
                                    br1.IsEnabled = true;
                                }
                                else
                                {
                                    br1_rec1.Fill = disableColor;
                                    D1.IsEnabled = false;
                                    br1.IsEnabled = false;
                                }

                            }
                            else if (graphData.Id == 2 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq2.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr2, graphData);

                                    br2_rec1.Fill = enableColor;
                                    D2.IsEnabled = true;
                                    br2.IsEnabled = true;
                                }
                                else
                                {
                                    br2_rec1.Fill = disableColor;
                                    D2.IsEnabled = false;
                                    br2.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 3 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq3.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr3, graphData);

                                    br3_rec1.Fill = enableColor;
                                    D3.IsEnabled = true;
                                    br3.IsEnabled = true;
                                }
                                else
                                {
                                    br3_rec1.Fill = disableColor;
                                    D3.IsEnabled = false;
                                    br3.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 4 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq4.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr4, graphData);

                                    br4_rec1.Fill = enableColor;
                                    D4.IsEnabled = true;
                                    br4.IsEnabled = true;
                                }
                                else
                                {
                                    br4_rec1.Fill = disableColor;
                                    D4.IsEnabled = false;
                                    br4.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 5 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {

                                    lblFreq5.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr5, graphData);

                                    br5_rec1.Fill = enableColor;
                                    D5.IsEnabled = true;
                                    br5.IsEnabled = true;
                                }
                                else
                                {
                                    br5_rec1.Fill = disableColor;
                                    D5.IsEnabled = false;
                                    br5.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 6 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq6.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr6, graphData);

                                    br6_rec1.Fill = enableColor;
                                    D6.IsEnabled = true;
                                    br6.IsEnabled = true;
                                }
                                else
                                {
                                    br6_rec1.Fill = disableColor;
                                    D6.IsEnabled = false;
                                    br6.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 7 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq7.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr7, graphData);

                                    br7_rec1.Fill = enableColor;
                                    D7.IsEnabled = true;
                                    br7.IsEnabled = true;
                                }
                                else
                                {
                                    br7_rec1.Fill = disableColor;
                                    D7.IsEnabled = false;
                                    br7.IsEnabled = false;
                                }
                            }
                            else if (graphData.Id == 8 && graphData.Id <= FrequencyNo)
                            {
                                if (graphData.isEnable)
                                {
                                    lblFreq8.Text = graphData.Name + "-" + graphData.freq + "Hz";

                                    AddEllipses(cnBr8, graphData);

                                    br8_rec1.Fill = enableColor;
                                    D8.IsEnabled = true;
                                    br8.IsEnabled = true;
                                }
                                else
                                {
                                    br8_rec1.Fill = disableColor;
                                    D8.IsEnabled = false;
                                    br8.IsEnabled = false;
                                }
                            }

                            RefreshLockIndicators();
                        }

                        if (ChangeType == 0 && graphData.Id <= FrequencyNo)
                        {
                            // write data to port for freq and setting
                            Frequency frequency = new Frequency() { FN = graphData.Id, F = graphData.freq, G = graphData.gain, P = graphData.phase, E = graphData.isEnable ? 1 : 0 };
                            Frequ frequ = new Frequ() { FN = graphData.Id, ED = new List<Elliplse>() };
                            foreach (var el in graphData.ellipses)
                            {
                                Elliplse elliplse = new Elliplse() { FN = graphData.Id, EId = el.Id, a = el.height, b = el.width, t = el.angel, x = (int)Math.Round(el.ex, MidpointRounding.AwayFromZero), y = (int)Math.Round(el.ey, MidpointRounding.AwayFromZero) };
                                frequ.ED.Add(elliplse);
                            }
                            frequencyWrite.FD.Add(frequency);

                            ellipseWrite.FD.Add(frequ);
                        }
                    }

                    if (portCOM != null && ChangeType == 0)
                    {

                        bool rat1 = false;
                        bool rat2 = false;

                        var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
                        if (IsJSON)
                        {
                            rat1 = portCOM.WriteData(JsonConvert.SerializeObject(frequencyWrite));
                            System.Threading.Thread.Sleep(500);
                            rat2 = portCOM.WriteData(JsonConvert.SerializeObject(ellipseWrite));
                        }
                        else
                        {
                            //int length = (frequencyWrite.FD.Count * 10) + 6;
                            int length = (frequencyWrite.FD.Count * 10) + (isTxStrengthEnabled ? 7 : 6);
                            byte[] data = new byte[length];
                            data[0] = Convert.ToByte(2);
                            data[1] = Convert.ToByte(4);
                            //data[2] = Convert.ToByte((frequencyWrite.FD.Count * 10) + 1);
                            data[2] = Convert.ToByte((frequencyWrite.FD.Count * 10) + (isTxStrengthEnabled ? 2 : 1));
                            data[3] = Convert.ToByte(ch.Id);
                            int startB = 4;
                            foreach (var kvp in frequencyWrite.FD)
                            {
                                data[startB] = Convert.ToByte(kvp.FN);

                                data[startB + 1] = (byte)(kvp.F & 0xFF);         // Lowest byte
                                data[startB + 2] = (byte)((kvp.F >> 8) & 0xFF);  // Byte 2
                                data[startB + 3] = (byte)((kvp.F >> 16) & 0xFF); // Byte 3
                                data[startB + 4] = (byte)((kvp.F >> 24) & 0xFF); // Highest byte

                                data[startB + 5] = (byte)(kvp.G & 0xFF);         // Lowest byte
                                data[startB + 6] = (byte)((kvp.G >> 8) & 0xFF);  // Byte 2

                                data[startB + 7] = (byte)(kvp.P & 0xFF);         // Lowest byte
                                data[startB + 8] = (byte)((kvp.P >> 8) & 0xFF);  // Byte 2

                                data[startB + 9] = (byte)(kvp.E);


                                startB = startB + 10;
                            }

                            if (isTxStrengthEnabled)
                            {
                                data[startB] = (byte)frequencyWrite.T;
                            }

                            rat1 = portCOM.WriteDataInBytes(data);
                            System.Threading.Thread.Sleep(500);


                            int length1 = (ellipseWrite.FD.Count * 11) + 6;
                            byte[] data1 = new byte[length1];
                            data1[0] = Convert.ToByte(2);
                            data1[1] = Convert.ToByte(5);
                            data1[2] = Convert.ToByte((ellipseWrite.FD.Count * 11) + 1);
                            data1[3] = Convert.ToByte(ch.Id);
                            int start1B = 4;

                            foreach (var kvp in ellipseWrite.FD)
                            {
                                data1[start1B] = Convert.ToByte(kvp.FN);

                                data1[start1B + 1] = (byte)(Convert.ToInt16(kvp.ED[0].a) & 0xFF);         // Lowest byte
                                data1[start1B + 2] = (byte)((Convert.ToInt16(kvp.ED[0].a) >> 8) & 0xFF);  // Byte 2

                                data1[start1B + 3] = (byte)(Convert.ToInt16(kvp.ED[0].b) & 0xFF);         // Lowest byte
                                data1[start1B + 4] = (byte)((Convert.ToInt16(kvp.ED[0].b) >> 8) & 0xFF);  // Byte 2


                                data1[start1B + 5] = (byte)(Convert.ToInt16(kvp.ED[0].t) & 0xFF);         // Lowest byte
                                data1[start1B + 6] = (byte)((Convert.ToInt16(kvp.ED[0].t) >> 8) & 0xFF);  // Byte 2

                                data1[start1B + 7] = (byte)(Convert.ToInt16(kvp.ED[0].x) & 0xFF);         // Lowest byte
                                data1[start1B + 8] = (byte)((Convert.ToInt16(kvp.ED[0].x) >> 8) & 0xFF);  // Byte 2

                                data1[start1B + 9] = (byte)(Convert.ToInt16(kvp.ED[0].y) & 0xFF);         // Lowest byte
                                data1[start1B + 10] = (byte)((Convert.ToInt16(kvp.ED[0].y) >> 8) & 0xFF);  // Byte 2

                                start1B = start1B + 11;
                            }

                            rat2 = portCOM.WriteDataInBytes(data1);
                        }

                        rat = (rat ?? true) && rat1 && rat2;
                    }
                }
            }

            return portCOM != null ? (rat ?? false) : false;
        }

        public void AddEllipses(Canvas cnBr1, GraphData graphData)
        {
            // cnBr1

            //cnBr1.Children.Clear();

            for (var i = 1; i < cnBr1.Children.Count;)
            {
                cnBr1.Children.RemoveAt(1);
            }


            if (modeApp == 1)
            {
                el11.Visibility = Visibility.Visible;
                el11.Height = graphData.height_O / factor;
                el11.Width = graphData.width_O / factor;
                tt11.X = ((graphData.ex_O - (graphData.width_O / 2)) / factor);
                tt11.Y = (((graphData.ey_O * -1) - (graphData.height_O / 2)) / factor);
                el11.Stroke = new SolidColorBrush(Colors.DarkOrange);
                rtAngel11.CenterX = (el11.Width / 2);
                rtAngel11.CenterY = (el11.Height / 2);
                rtAngel11.Angle = EllipseMath.ToScreenRotationDegrees(graphData.angel_O);

                Ellipse el1_1 = new Ellipse();
                el1_1.Height = graphData.height_O / factor;
                el1_1.Width = graphData.width_O / factor;
                el1_1.HorizontalAlignment = HorizontalAlignment.Center;
                el1_1.Stroke = new SolidColorBrush(Colors.DarkOrange);
                el1_1.VerticalAlignment = VerticalAlignment.Center;
                Canvas.SetLeft(el1_1, 0);
                Canvas.SetTop(el1_1, 0);
                el1_1.RenderTransformOrigin = new Point(0, 0);

                TranslateTransform tt1_1 = new TranslateTransform();
                tt1_1.X = ((graphData.ex_O - (graphData.width_O / 2)) / factor);
                tt1_1.Y = (((graphData.ey_O * -1) - (graphData.height_O / 2)) / factor);

                RotateTransform rtAngel1_1 = new RotateTransform();
                rtAngel1_1.CenterX = (el1_1.Width / 2);
                rtAngel1_1.CenterY = (el1_1.Height / 2);
                rtAngel1_1.Angle = EllipseMath.ToScreenRotationDegrees(graphData.angel_O);

                TransformGroup transformGroup_1 = new TransformGroup();
                transformGroup_1.Children.Add(rtAngel1_1);
                transformGroup_1.Children.Add(tt1_1);

                el1_1.RenderTransform = transformGroup_1;
                cnBr1.Children.Add(el1_1);
            }



            foreach (var item in graphData.ellipses)
            {
                var index = graphData.ellipses.IndexOf(item);
                Ellipse el1 = new Ellipse() { Fill = Brushes.Transparent };
                el1.Height = item.height / factor;
                el1.Width = item.width / factor;
                el1.HorizontalAlignment = HorizontalAlignment.Center;
                el1.Stroke = new SolidColorBrush(MyColor.GetColor(index));
                el1.VerticalAlignment = VerticalAlignment.Center;
                Canvas.SetLeft(el1, 0);
                Canvas.SetTop(el1, 0);
                el1.RenderTransformOrigin = new Point(0, 0);

                TranslateTransform tt1 = new TranslateTransform();
                tt1.X = ((item.ex - (item.width / 2)) / factor);
                tt1.Y = (((item.ey * -1) - (item.height / 2)) / factor);

                RotateTransform rtAngel1 = new RotateTransform();
                rtAngel1.CenterX = (el1.Width / 2);
                rtAngel1.CenterY = (el1.Height / 2);
                rtAngel1.Angle = EllipseMath.ToScreenRotationDegrees(item.angel);

                TransformGroup transformGroup = new TransformGroup();
                transformGroup.Children.Add(rtAngel1);
                transformGroup.Children.Add(tt1);

                if (graphData.ellipses.Count == 1)
                {
                    el1.MouseLeftButtonDown += Ellipse_MouseLeftButtonDown;
                    el1.MouseLeftButtonUp += Ellipse_MouseLeftButtonUp;
                    el1.MouseMove += Ellipse_MouseMove;
                    el1.DataContext = graphData.Id;
                }

                el1.RenderTransform = transformGroup;
                cnBr1.Children.Add(el1);
            }

        }

        private bool isDragging = false;
        private Point mouseStart;
        private TranslateTransform? dragTransform = null;
        private ConfigSnapshot? _circleSettingBeforeSnap;
        private string _circleSettingChannel = string.Empty;
        private Point _dragStartCenter;
        private int _draggedFreqId;
        private int _draggedChannelIdx;

        public int GetSelectedChannelIndex()
        {
            var selCh = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted);
            if (selCh != null && selCh.Id >= 1 && selCh.Id <= DeviceCOM.channelDatas.Count)
            {
                return selCh.Id - 1;
            }
            return 0;
        }

        public int GetSelectedChannelNumber() => GetSelectedChannelIndex() + 1;

        public void RefreshLockIndicators()
        {
            var selectedCh = DeviceCOM.channelDatas?.FirstOrDefault(c => c.IsSeleted);
            if (selectedCh?.graphDatas == null) return;

            Border?[] lockBorders = { LockD1, LockD2, LockD3, LockD4, LockD5, LockD6, LockD7, LockD8 };
            foreach (var graphData in selectedCh.graphDatas)
            {
                if (graphData.Id >= 1 && graphData.Id <= lockBorders.Length && lockBorders[graphData.Id - 1] is Border lockBorder)
                {
                    bool isLocked = graphData.isEnable && graphData.Id <= FrequencyNo &&
                        (graphData.isLocked || graphData.ellipses.Any(e => e.isLocked));
                    lockBorder.Visibility = isLocked ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void Ellipse_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!AppServices.AuthService.Can(Permission.EditSettings))
                return;

            var ellipse = sender as Ellipse;
            if (ellipse == null) return;

            int FreqId = Convert.ToInt32(((Ellipse)sender).DataContext);
            _draggedFreqId = FreqId;
            _draggedChannelIdx = GetSelectedChannelIndex();

            if (_draggedChannelIdx >= 0 && _draggedChannelIdx < DeviceCOM.channelDatas.Count &&
                FreqId >= 1 && FreqId <= DeviceCOM.channelDatas[_draggedChannelIdx].graphDatas.Count)
            {
                var g = DeviceCOM.channelDatas[_draggedChannelIdx].graphDatas[FreqId - 1];
                var ell = g.ellipses[0];
                if (g.isLocked || ell.isLocked)
                    return;
                _dragStartCenter = new Point(ell.ex, ell.ey);
            }

            isDragging = true;
            mouseStart = e.GetPosition(cnBr1);
            ellipse.CaptureMouse();

            // find the TranslateTransform inside RenderTransform
            TransformGroup? tg = ellipse.RenderTransform as TransformGroup;
            dragTransform = tg?.Children.OfType<TranslateTransform>().FirstOrDefault();
        }

        private void Ellipse_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!isDragging) return;
            isDragging = false;
            (sender as UIElement)?.ReleaseMouseCapture();
            dragTransform = null;

            int chIdx = _draggedChannelIdx;
            int chNum = chIdx + 1;

            if (_draggedFreqId > 0 && chIdx >= 0 && chIdx < DeviceCOM.channelDatas.Count &&
                _draggedFreqId <= DeviceCOM.channelDatas[chIdx].graphDatas.Count)
            {
                var ell = DeviceCOM.channelDatas[chIdx].graphDatas[_draggedFreqId - 1].ellipses[0];
                if (Math.Abs(ell.ex - _dragStartCenter.X) > 0.1 || Math.Abs(ell.ey - _dragStartCenter.Y) > 0.1)
                {
                    string gName = DeviceCOM.channelDatas[chIdx].graphDatas[_draggedFreqId - 1].Name;
                    string summary = $"{gName} ellipse dragged from ({_dragStartCenter.X:0.#}, {_dragStartCenter.Y:0.#}) to ({ell.ex:0.#}, {ell.ey:0.#})";
                    var diffList = new[]
                    {
                        new FieldDiff
                        {
                            Field = $"CH{chNum} {gName} Center",
                            OldValue = $"({_dragStartCenter.X:0.#},{_dragStartCenter.Y:0.#})",
                            NewValue = $"({ell.ex:0.#},{ell.ey:0.#})"
                        }
                    };
                    _ = AppServices.ConfigChangeRepository.RecordChangeAsync("Ellipse Drag", $"CH{chNum}", summary, System.Text.Json.JsonSerializer.Serialize(diffList));
                }
                _draggedFreqId = 0;
            }
        }

        private void Ellipse_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isDragging || dragTransform == null)
                return;

            Point currentPos = e.GetPosition(cnBr1);

            double dx = currentPos.X - mouseStart.X;
            double dy = currentPos.Y - mouseStart.Y;

            dragTransform.X += dx;
            dragTransform.Y += dy;

            mouseStart = currentPos;

            int FreqId = Convert.ToInt32(((Ellipse)sender).DataContext);
            int chIdx = _draggedChannelIdx;

            if (chIdx >= 0 && chIdx < DeviceCOM.channelDatas.Count &&
                FreqId >= 1 && FreqId <= DeviceCOM.channelDatas[chIdx].graphDatas.Count)
            {
                var g = DeviceCOM.channelDatas[chIdx].graphDatas[FreqId - 1];
                g.ellipses[0].ex = (dragTransform.X * factor) + g.ellipses[0].width / 2;
                g.ellipses[0].ey = (-1) * ((dragTransform.Y * factor) + g.ellipses[0].height / 2);
                g.ex = g.ellipses[0].ex;
                g.ey = g.ellipses[0].ey;
                g.width = g.ellipses[0].width;
                g.height = g.ellipses[0].height;
                g.angel = g.ellipses[0].angel;
            }
        }


        private void D_Click(object sender, RoutedEventArgs e)
        {
            if (!AppServices.AuthService.Can(Permission.EditSettings))
            {
                MessageBox.Show("Admin access required to edit threshold settings.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _circleSettingBeforeSnap = ConfigSnapshotService.TakeSnapshot();
            _circleSettingChannel = ((Border)sender).Name;

            ellipsesPop = new CircleSetting(((Border)sender).Name);
            ellipsesPop.Closing += ellipsesPop_Closing;
            ellipsesPop.portCOM = portCOM;
            ellipsesPop.Owner = this;
            ellipsesPop.ShowDialog();
        }

        private void ellipsesPop_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (ellipsesPop != null && ellipsesPop.IsSaved)
            {
                ImplementChanges(2);
                if (_circleSettingBeforeSnap != null)
                {
                    var snapAfter = ConfigSnapshotService.TakeSnapshot();
                    var diff = ConfigSnapshotService.Compare(_circleSettingBeforeSnap, snapAfter);
                    if (diff != null)
                    {
                        _ = AppServices.ConfigChangeRepository.RecordChangeAsync("Threshold", _circleSettingChannel, diff.Value.Summary, diff.Value.DetailsJson);
                    }
                    _circleSettingBeforeSnap = null;
                }
            }
        }

        public void SelectCh1()
        {
            foreach (var c in DeviceCOM.channelDatas)
            {
                c.IsSeleted = (c.Id == 1);
            }
            btnCh1.Background = new SolidColorBrush(Colors.Green);
            btnCh2.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh3.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh4.Background = new SolidColorBrush(Colors.DarkGray);

            ImplementChanges(1);
            DeviceCOM.IsResponseRefreshRequired = true;
        }

        public SystemSettings GetCurrentSystemSettings()
        {
            return new SystemSettings
            {
                ChannelCount = chNo,
                FrequencyNo = FrequencyNo,
                Factor = factor,
                DefaultHeight = DeviceCOM.DefaultHeight,
                DefaultWidth = DeviceCOM.DefaultWidth,
                DefaultHeight_O = DeviceCOM.DefaultHeight_O,
                DefaultWidth_O = DeviceCOM.DefaultWidth_O,
                DefaultAngel_O = DeviceCOM.DefaultAngel_O,
                AppMode = modeApp,
                Mode = mode
            };
        }

        public void ApplySystemSettings(SystemSettings? settings)
        {
            if (settings == null) return;
            if (settings.Factor > 0) factor = settings.Factor;
            if (settings.FrequencyNo > 0) FrequencyNo = settings.FrequencyNo;
            if (settings.DefaultHeight > 0) DeviceCOM.DefaultHeight = settings.DefaultHeight;
            if (settings.DefaultWidth > 0) DeviceCOM.DefaultWidth = settings.DefaultWidth;
            if (settings.DefaultHeight_O > 0) DeviceCOM.DefaultHeight_O = settings.DefaultHeight_O;
            if (settings.DefaultWidth_O > 0) DeviceCOM.DefaultWidth_O = settings.DefaultWidth_O;
            DeviceCOM.DefaultAngel_O = settings.DefaultAngel_O;
            modeApp = settings.AppMode;
            mode = settings.Mode;
        }

        public void ApplySafeSystemSettings(SystemSettings? settings)
        {
            if (settings == null) return;
            if (settings.Factor > 0) factor = settings.Factor;
            if (settings.FrequencyNo > 0) FrequencyNo = settings.FrequencyNo;
            if (settings.DefaultHeight > 0) DeviceCOM.DefaultHeight = settings.DefaultHeight;
            if (settings.DefaultWidth > 0) DeviceCOM.DefaultWidth = settings.DefaultWidth;
            if (settings.DefaultHeight_O > 0) DeviceCOM.DefaultHeight_O = settings.DefaultHeight_O;
            if (settings.DefaultWidth_O > 0) DeviceCOM.DefaultWidth_O = settings.DefaultWidth_O;
            DeviceCOM.DefaultAngel_O = settings.DefaultAngel_O;
            if (settings.Mode > 0) mode = settings.Mode;
            // Preserves running ChannelCount (chNo) and AppMode (modeApp)
        }

        public void SelectChannel(int chId)
        {
            if (chId < 1 || chId > chNo) return;
            var currentChannel = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted == true);
            if (currentChannel?.Id == chId) return;

            if (currentChannel != null) currentChannel.IsSeleted = false;
            var nextCh = DeviceCOM.channelDatas.FirstOrDefault(c => c.Id == chId);
            if (nextCh != null) nextCh.IsSeleted = true;

            btnCh1.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh2.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh3.Background = new SolidColorBrush(Colors.DarkGray);
            btnCh4.Background = new SolidColorBrush(Colors.DarkGray);
            Border? selectedBtn = chId switch
            {
                1 => btnCh1,
                2 => btnCh2,
                3 => btnCh3,
                4 => btnCh4,
                _ => null
            };
            if (selectedBtn != null) selectedBtn.Background = new SolidColorBrush(Colors.Green);

            CurrentProfile.SwitchActiveChannel(chId);
            ImplementChanges(1);
            DeviceCOM.IsResponseRefreshRequired = true;
        }

        private void btnCh_Click(object sender, RoutedEventArgs e)
        {
            DeviceCOM.PendingAutoSwitchChannel = 0;
            var chId = Convert.ToInt32(((Border)sender).Tag);
            SelectChannel(chId);
        }

        private void btnBalance_Click(object sender, RoutedEventArgs e)
        {
            if (portCOM == null) return;
            if (DeviceCOM.IsSystemBusy)
            {
                MessageBox.Show("System is busy so you can not perform this command, please wait...", "System Information");
            }
            else
            {

                var IsBalaneAll = (((Border)sender).Name == "btnBalance1All") || (((Border)sender).Name == "btnBalanceAll") || (((Border)sender).Name == "btnBalance2All");
                var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;
                int ChId = IsBalaneAll ? 0 : Convert.ToInt32(SChId);
                BalanceTest balanceTest = new BalanceTest() { FC = 16, CN = ChId };

                bool rat = false;
                var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
                if (IsJSON)
                {
                    rat = portCOM.WriteData(JsonConvert.SerializeObject(balanceTest));
                }
                else
                {
                    byte[] data = new byte[7];
                    data[0] = Convert.ToByte(2);
                    data[1] = Convert.ToByte(16);
                    data[2] = Convert.ToByte(2);
                    data[3] = Convert.ToByte(ChId);
                    data[4] = DeviceCOM.IsLogRequiredOnBalance ? (DeviceCOM.IsLogEnable ? Convert.ToByte(1) : Convert.ToByte(2)) : Convert.ToByte(0);

                    rat = portCOM.WriteDataInBytes(data);
                }

                if (rat)
                {
                    DeviceCOM.IsBalanceAll = IsBalaneAll;
                    DeviceCOM.IsBalanceBusyEnable = true;
                    DeviceCOM.ClearBalanceRequired(ChId);
                }
                else
                {
                    MessageBox.Show("Unable to balance due to the error in the communication!", "Error Information");
                }
            }

            lblCode.Content = "";

        }

        private void btnTest_Click(object sender, RoutedEventArgs e)
        {
            if (portCOM == null) return;
            if (DeviceCOM.IsSystemBusy)
            {
                MessageBox.Show("System is busy so you can not perform this command, please wait...", "System Information");

            }
            else
            {
                var IsTestAll = (((Border)sender).Name == "btnTest1All") || (((Border)sender).Name == "btnTestAll") || (((Border)sender).Name == "btnTest2All");
                var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;
                int ChId = IsTestAll ? 0 : Convert.ToInt32(SChId);
                DeviceCOM.IsAutoEllipseActive = false;

                BalanceTest balanceTest = new BalanceTest() { FC = 17, CN = ChId };

                bool rat = false;
                var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);

                if (IsJSON)
                {
                    rat = portCOM.WriteData(JsonConvert.SerializeObject(balanceTest));
                }
                else
                {
                    byte[] data = new byte[6];
                    data[0] = Convert.ToByte(2);
                    data[1] = Convert.ToByte(17);
                    data[2] = Convert.ToByte(1);
                    data[3] = Convert.ToByte(ChId);

                    rat = portCOM.WriteDataInBytes(data);
                }

                if (!rat)
                {
                    MessageBox.Show("Unable to start test due to the error in the communication!", "Error Information");
                }
                else
                {
                    if (DeviceCOM.GetIsBalanceRequired(ChId))
                    {
                        MessageBox.Show("Unable to test because of balance command is required!", "Error Information");
                        DeviceCOM.ClearBalanceRequired(ChId);
                    }
                    if (DeviceCOM.IsBinRequired)
                    {
                        MessageBox.Show("Please put the previous component to NG bin before starting the test!", "Error Information");
                        DeviceCOM.IsBinRequired = false;
                    }

                    if (!DeviceCOM.IsBalanceRequired && !DeviceCOM.IsBinRequired && isTestLogOff)
                    {
                        DeviceCOM.IsLogDisable = true;
                    }
                }
            }

            lblCode.Content = "";
        }

        private void btnClear_Click(object sender, RoutedEventArgs e)
        {
            var IsClearAll = (((Border)sender).Name == "btnClear1All") || (((Border)sender).Name == "btnClearAll") || (((Border)sender).Name == "btnClear2All");
            ClearGraphDataWithoutBalance(IsClearAll);
            lblCode.Content = "";
        }

        private void btnResetCounter_Click(object sender, MouseButtonEventArgs e)
        {
            if (!AppServices.AuthService.Can(Permission.ResetCounter))
            {
                MessageBox.Show("Admin access required to reset counters.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            foreach (var cnt in DeviceCOM.counter)
            {
                cnt.ResultCount = 0;
                cnt.ResultOkCount = 0;
                cnt.ResultOkNotCount = 0;
            }

            lblTCount.Content = "Total Count - 0";
            lblOkCount.Content = " OK Count - 0";
            lblNotOkCount.Content = "Not Ok Count - 0";

            lblTCount1.Content = "Total Count - 0";
            lblOkCount1.Content = "OK Count - 0";
            lblNotOkCount1.Content = "Not Ok Count - 0";

            lblTCount2.Content = "Total Count - 0";
            lblOkCount2.Content = "OK Count - 0";
            lblNotOkCount2.Content = "Not Ok Count - 0";

            lblCode.Content = "";
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            CloseHardwareConnections();
        }

        private int _isClosingHardware = 0;

        public void CloseHardwareConnections(bool sendShutdownCommand = true)
        {
            if (Interlocked.CompareExchange(ref _isClosingHardware, 1, 0) != 0)
            {
                return;
            }

            // Last-resort safety net so the OS releases the COM port if a thread/handler hangs on shutdown.
            new Thread(() =>
            {
                Thread.Sleep(8000);
                Environment.Exit(0);
            }) { IsBackground = true }.Start();

            try { dispatcherTimer?.Stop(); } catch { }
            try { portCOM?.dispatcherTimer?.Stop(); } catch { }

            try
            {
                var barcodePort = _serialPort;
                _serialPort = null;
                if (barcodePort != null)
                {
                    try { barcodePort.DataReceived -= OnDataReceived; } catch { }
                    try
                    {
                        var closeTask = Task.Run(() =>
                        {
                            try
                            {
                                if (barcodePort.IsOpen)
                                    barcodePort.Close();
                            }
                            catch { }
                            try { barcodePort.Dispose(); } catch { }
                        });
                        closeTask.Wait(1500);
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                if (modbusSlaveService != null && modbusSlaveService.IsRunning)
                {
                    modbusSlaveService.Stop();
                }
            }
            catch { }

            if (portCOM == null)
            {
                DeviceCOM.IsClosing = true;
                return;
            }

            if (CommunicationType == 0 && portCOM.port != null && sendShutdownCommand && portCOM.port.IsOpen)
            {
                try
                {
                    Status exitData = new Status() { FC = 24 };

                    bool rat = false;
                    var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);

                    if (IsJSON)
                    {
                        rat = portCOM.WriteData(JsonConvert.SerializeObject(exitData));
                    }
                    else
                    {
                        byte[] data = new byte[5];
                        data[0] = Convert.ToByte(2);
                        data[1] = Convert.ToByte(24);
                        data[2] = Convert.ToByte(0);

                        rat = portCOM.WriteDataInBytes(data);
                    }
                }
                catch { }
            }

            DeviceCOM.IsClosing = true;

            if (CommunicationType == 0 && portCOM.port != null)
            {
                try
                {
                    var instrumentPort = portCOM.port;
                    try { instrumentPort.DataReceived -= portCOM.serialPort_DataReceived; } catch { }
                    try
                    {
                        var closeTask = Task.Run(() =>
                        {
                            try
                            {
                                if (instrumentPort.IsOpen)
                                    instrumentPort.Close();
                            }
                            catch { }
                            try { instrumentPort.Dispose(); } catch { }
                        });
                        closeTask.Wait(1500);
                    }
                    catch { }
                }
                catch { }
            }
            else if (CommunicationType == 1)
            {
                try
                {
                    portCOM.stream?.Close();
                    portCOM.stream?.Dispose();
                    portCOM.stream = null;
                }
                catch { }

                try
                {
                    portCOM.client?.Close();
                    portCOM.client?.Dispose();
                    portCOM.client = null;
                }
                catch { }
            }
        }
        public void ClearGraphDataWithoutBalance(bool IsClearAll)
        {
            if (IsClearAll)
            {
                var balaceData = DeviceCOM.responses.Where(r => r.IsBalacenced).ToList();
                ClearGraphData();
                if (balaceData.Count > 0)
                {
                    DeviceCOM.responses.AddRange(balaceData);
                }
            }
            else
            {
                var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;
                var balaceData = DeviceCOM.responses.Where(r => r.IsBalacenced && r.CN == SChId).ToList();
                ClearGraphDataByChId(Convert.ToInt32(SChId));
                if (balaceData.Count > 0)
                {
                    DeviceCOM.responses.AddRange(balaceData);
                }
            }
            DeviceCOM.IsResponseRefreshRequired = true;
        }
        public void ClearGraphData(bool IsDataClear = true)
        {
            if (IsDataClear)
            {
                DeviceCOM.responses = new List<Response>();
            }
            cn1.Children.Clear();
            rResult1.Fill = new SolidColorBrush(Colors.White);

            cn2.Children.Clear();
            rResult2.Fill = new SolidColorBrush(Colors.White);

            cn3.Children.Clear();
            rResult3.Fill = new SolidColorBrush(Colors.White);

            cn4.Children.Clear();
            rResult4.Fill = new SolidColorBrush(Colors.White);

            cn5.Children.Clear();
            rResult5.Fill = new SolidColorBrush(Colors.White);

            cn6.Children.Clear();
            rResult6.Fill = new SolidColorBrush(Colors.White);

            cn7.Children.Clear();
            rResult7.Fill = new SolidColorBrush(Colors.White);

            cn8.Children.Clear();
            rResult8.Fill = new SolidColorBrush(Colors.White);

            btnOverallResult.Background = new SolidColorBrush(Colors.LightBlue);
            btnOverallResult1.Background = new SolidColorBrush(Colors.LightBlue);

            lblGraphXY1.Text = "";
            lblGraphXY2.Text = "";
            lblGraphXY3.Text = "";
            lblGraphXY4.Text = "";
            lblGraphXY5.Text = "";
            lblGraphXY6.Text = "";
            lblGraphXY7.Text = "";
            lblGraphXY8.Text = "";
        }
        public void ClearGraphDataByChId(int chId)
        {
            DeviceCOM.responses.RemoveAll(r => r.CN == chId);

            if (chId == 1)
            {
                cn1.Children.Clear();
                rResult1.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY1.Text = "";
            }
            else if (chId == 2)
            {
                cn2.Children.Clear();
                rResult2.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY2.Text = "";
            }
            else if (chId == 3)
            {
                cn3.Children.Clear();
                rResult3.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY3.Text = "";
            }
            else if (chId == 4)
            {
                cn4.Children.Clear();
                rResult4.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY4.Text = "";
            }
            else if (chId == 5)
            {
                cn5.Children.Clear();
                rResult5.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY5.Text = "";
            }
            else if (chId == 6)
            {
                cn6.Children.Clear();
                rResult6.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY6.Text = "";
            }
            else if (chId == 7)
            {
                cn7.Children.Clear();
                rResult7.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY7.Text = "";
            }
            else if (chId == 8)
            {
                cn8.Children.Clear();
                rResult8.Fill = new SolidColorBrush(Colors.White);
                lblGraphXY8.Text = "";
            }

            btnOverallResult.Background = new SolidColorBrush(Colors.LightBlue);
            btnOverallResult1.Background = new SolidColorBrush(Colors.LightBlue);
        }
        public void RefreshResponse()
        {
            ClearGraphData(false);
            var selectedChannel = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted);
            if (selectedChannel == null) return;
            var selectedChannelData = DeviceCOM.responses.Where(r => r.CN == selectedChannel.Id && !r.IsAutoEllipseTest).ToList();

            foreach (var item in selectedChannelData)
            {
                foreach (var fd in item.FD)
                {
                    Ellipse el1 = new Ellipse();
                    el1.Height = 4;
                    el1.Width = 4;
                    var left = fd.X / factor;
                    var top = (fd.Y * -1) / factor;
                    if (left > (seqLength / 2))
                    {
                        left = (seqLength / 2);
                    }
                    if (top > (seqLength / 2))
                    {
                        top = (seqLength / 2);
                    }

                    if (left < ((seqLength / 2) * -1))
                    {
                        left = ((seqLength / 2) * -1);
                    }
                    if (top < ((seqLength / 2) * -1))
                    {
                        top = ((seqLength / 2) * -1);
                    }
                    Canvas.SetLeft(el1, left - 2);
                    Canvas.SetTop(el1, top - 2);
                    //r1.Stroke = new SolidColorBrush(Colors.Black);
                    if (selectedChannelData.IndexOf(item) == selectedChannelData.Count - 1)
                    {
                        if (item.IsBalacenced)
                        {
                            el1.Fill = new SolidColorBrush(Colors.Brown);
                        }
                        else
                        {
                            el1.Fill = new SolidColorBrush(Colors.Blue);
                            if (item.OR == 1)
                            {
                                btnOverallResult.Background = new SolidColorBrush(Colors.Green);
                                btnOverallResult1.Background = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                btnOverallResult.Background = new SolidColorBrush(Colors.Red);
                                btnOverallResult1.Background = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else
                    {
                        if (item.IsBalacenced)
                        {
                            el1.Fill = new SolidColorBrush(Colors.Brown);
                        }
                        else
                        {
                            if (fd.R == 1)
                            {
                                el1.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                el1.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }

                    // Gdata.isEnable 
                    if (fd.FN == 1)
                    {
                        cn1.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY1.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult1.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult1.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 2)
                    {
                        cn2.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY2.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult2.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult2.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 3)
                    {
                        cn3.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY3.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult3.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult3.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 4)
                    {
                        cn4.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY4.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult4.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult4.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 5)
                    {
                        cn5.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY5.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult5.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult5.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 6)
                    {
                        cn6.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY6.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult6.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult6.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 7)
                    {
                        cn7.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY7.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult7.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult7.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                    else if (fd.FN == 8)
                    {
                        cn8.Children.Add(el1);

                        if (!item.IsBalacenced)
                        {
                            lblGraphXY8.Text = fd.X.ToString() + "," + fd.Y.ToString();
                            if (fd.R == 1)
                            {
                                rResult8.Fill = new SolidColorBrush(Colors.Green);
                            }
                            else
                            {
                                rResult8.Fill = new SolidColorBrush(Colors.Red);
                            }
                        }
                    }
                }
            }

        }

        private void btnResetCounter_Click(object sender, RoutedEventArgs e)
        {
            if (!AppServices.AuthService.Can(Permission.ResetCounter))
            {
                MessageBox.Show("Admin access required to reset counters.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var SChId = DeviceCOM.channelDatas.FirstOrDefault(c => c.IsSeleted)?.Id;
            var cnt = DeviceCOM.counter.FirstOrDefault(c => c.Id == SChId);
            if (cnt == null) return;

            cnt.ResultCount = 0;
            cnt.ResultOkCount = 0;
            cnt.ResultOkNotCount = 0;

            lblTCount.Content = "Total Count - " + cnt.ResultCount.ToString();
            lblOkCount.Content = "OK Count - " + cnt.ResultOkCount.ToString();
            lblNotOkCount.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();

            lblTCount1.Content = "Total Count - " + cnt.ResultCount.ToString();
            lblOkCount1.Content = "OK Count - " + cnt.ResultOkCount.ToString();
            lblNotOkCount1.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();

            lblTCount2.Content = "Total Count - " + cnt.ResultCount.ToString();
            lblOkCount2.Content = "OK Count - " + cnt.ResultOkCount.ToString();
            lblNotOkCount2.Content = "Not Ok Count - " + cnt.ResultOkNotCount.ToString();

            lblCode.Content = "";
        }

        private void btnLog_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!AppServices.AuthService.Can(Permission.StartStopLog))
            {
                MessageBox.Show("Admin access required to start/stop logging.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            lblCode.Content = "";
            if (DeviceCOM.IsLogEnable)
            {
                DeviceCOM.IsLogEnable = false;
                lblLog.Content = "Start Log";
                lblLog1.Content = "Start Log";
                lblLog2.Content = "Start Log";
                lblPartLogs.Content = "";
                if (DeviceCOM.IsLogRequiredOnBalance)
                {
                    if (DeviceCOM.IsSystemBusy)
                    {
                        MessageBox.Show("System is busy so you can not perform this command, please wait...", "System Information");
                    }
                    else
                    {

                        byte[] data = new byte[6];
                        data[0] = Convert.ToByte(2);
                        data[1] = Convert.ToByte(19);
                        data[2] = Convert.ToByte(1);
                        data[3] = DeviceCOM.IsLogEnable ? Convert.ToByte(1) : Convert.ToByte(2);

                        var rat = portCOM != null && portCOM.WriteDataInBytes(data);

                        if (!rat)
                        {
                            MessageBox.Show("Log stopped but no response from the ECT Instrument, please reboot it!!!", "System Information");
                        }
                    }
                }
            }
            else
            {
                var IsReNewConfig = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsReNewConfig"]);
                if (IsReNewConfig)
                {
                    partConfigReNew = new PartConfigReNew();
                    partConfigReNew.Closing += partConfig_Closing;
                    partConfigReNew.portCOM = portCOM;
                    partConfigReNew.Owner = this;
                    partConfigReNew.ShowDialog();
                }
                else
                {
                    partConfig = new PartConfig();
                    partConfig.Closing += partConfig_Closing;
                    partConfig.Owner = this;
                    partConfig.ShowDialog();
                }

            }


        }
        private void partConfig_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (DeviceCOM.IsLogEnable)
            {
                lblLog.Content = "Stop Log";
                lblLog1.Content = "Stop Log";
                lblLog2.Content = "Stop Log";
                lblPartLogs.Content = DeviceCOM.part.BatchName + " => " + DeviceCOM.part.Name;
            }
            else
            {
                lblPartLogs.Content = "";
            }
        }

        private void btnStop_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (portCOM == null) return;
            Status status = new Status() { FC = 18 };

            bool rat = false;
            var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);

            if (IsJSON)
            {
                rat = portCOM.WriteData(JsonConvert.SerializeObject(status));
            }
            else
            {
                byte[] data = new byte[6];
                data[0] = Convert.ToByte(2);
                data[1] = Convert.ToByte(18);
                data[2] = Convert.ToByte(1);
                data[3] = Convert.ToByte(chNo);
                rat = portCOM.WriteDataInBytes(data);
            }


        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (portCOM == null) return;
            if (e.Key == Key.B || e.Key == Key.Space || e.Key == Key.R)
            {
                if (e.Key == Key.B)
                {
                    if (DeviceCOM.IsSystemBusy)
                    {
                        MessageBox.Show("System is busy so you can not perform this command, please wait...", "System Information");
                    }
                    else
                    {
                        BalanceTest balanceTest = new BalanceTest() { FC = 16, CN = 0 };

                        bool rat = false;
                        var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);
                        if (IsJSON)
                        {
                            rat = portCOM.WriteData(JsonConvert.SerializeObject(balanceTest));
                        }
                        else
                        {
                            byte[] data = new byte[7];
                            data[0] = Convert.ToByte(2);
                            data[1] = Convert.ToByte(16);
                            data[2] = Convert.ToByte(2);
                            data[3] = Convert.ToByte(0);
                            data[4] = DeviceCOM.IsLogRequiredOnBalance ? (DeviceCOM.IsLogEnable ? Convert.ToByte(1) : Convert.ToByte(2)) : Convert.ToByte(0);

                            rat = portCOM.WriteDataInBytes(data);
                        }


                        if (rat)
                        {
                            DeviceCOM.IsBalanceAll = true;
                            DeviceCOM.IsBalanceBusyEnable = true;
                        }
                        else
                        {
                            MessageBox.Show("Unable to balance due to the error in the communication!", "Error Information");
                        }
                    }

                    lblCode.Content = "";
                }
                else if (e.Key == Key.R)
                {
                    if (!AppServices.AuthService.Can(Permission.ResetCounter))
                    {
                        MessageBox.Show("Admin access required to reset counters.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    foreach (var cnt in DeviceCOM.counter)
                    {
                        cnt.ResultCount = 0;
                        cnt.ResultOkCount = 0;
                        cnt.ResultOkNotCount = 0;
                    }
                    _ = AppServices.ConfigChangeRepository.RecordChangeAsync("Reset Counters", null, "Inspection counters reset to 0");

                    lblTCount.Content = "Total Count - 0";
                    lblOkCount.Content = "OK Count - 0";
                    lblNotOkCount.Content = "Not Ok Count - 0";

                    lblTCount1.Content = "Total Count - 0";
                    lblOkCount1.Content = "OK Count - 0";
                    lblNotOkCount1.Content = "Not Ok Count - 0";

                    lblTCount2.Content = "Total Count - 0";
                    lblOkCount2.Content = "OK Count - 0";
                    lblNotOkCount2.Content = "Not Ok Count - 0";

                    lblCode.Content = "";
                }
                else if (e.Key == Key.Space)
                {
                    if (DeviceCOM.IsSystemBusy)
                    {
                        MessageBox.Show("System is busy so you can not perform this command, please wait...", "System Information");

                    }
                    else
                    {
                        DeviceCOM.IsAutoEllipseActive = false;
                        BalanceTest balanceTest = new BalanceTest() { FC = 17, CN = 0 };

                        bool rat = false;
                        var IsJSON = Convert.ToBoolean(System.Configuration.ConfigurationManager.AppSettings["IsJSON"]);

                        if (IsJSON)
                        {
                            rat = portCOM.WriteData(JsonConvert.SerializeObject(balanceTest));
                        }
                        else
                        {
                            byte[] data = new byte[6];
                            data[0] = Convert.ToByte(2);
                            data[1] = Convert.ToByte(17);
                            data[2] = Convert.ToByte(1);
                            data[3] = Convert.ToByte(0);

                            rat = portCOM.WriteDataInBytes(data);
                        }


                        if (!rat)
                        {
                            MessageBox.Show("Unable to start test due to the error in the communication!", "Error Information");
                        }
                        else
                        {
                            if (DeviceCOM.GetIsBalanceRequired(0))
                            {
                                MessageBox.Show("Unable to test because of balance command is required!", "Error Information");
                                DeviceCOM.ClearBalanceRequired(0);
                            }
                            if (DeviceCOM.IsBinRequired)
                            {
                                MessageBox.Show("Please put the previous component to NG bin before starting the test!", "Error Information");
                                DeviceCOM.IsBinRequired = false;
                            }

                            if (!DeviceCOM.IsBalanceRequired && !DeviceCOM.IsBinRequired)
                            {
                                DeviceCOM.IsLogDisable = true;
                            }
                        }
                    }

                    lblCode.Content = "";
                }
            }
        }

        public class ChannelProfileState
        {
            public ushort ProfileId { get; set; } = 0;
            public string ProfileName { get; set; } = "-";
        }

        public readonly ChannelProfileState[] _loadedChannels = new ChannelProfileState[4]
        {
            new() { ProfileId = 0, ProfileName = "-" },
            new() { ProfileId = 0, ProfileName = "-" },
            new() { ProfileId = 0, ProfileName = "-" },
            new() { ProfileId = 0, ProfileName = "-" }
        };

        private readonly SemaphoreSlim _profileLoadSemaphore = new(1, 1);

        /// <summary>
        /// Synchronous helper to open a configuration profile by ID for Channel 1 (legacy / button helper).
        /// </summary>
        public void OpenProfileById(ushort profileId)
        {
            _ = OpenProfileForChannelAsync(0, profileId, isUnattended: false);
        }

        /// <summary>
        /// Loads and applies the configuration profile for Channel 1 (legacy helper).
        /// </summary>
        public Task<bool> OpenProfileByIdAsync(ushort profileId, bool isUnattended = true)
        {
            return OpenProfileForChannelAsync(0, profileId, isUnattended);
        }

        /// <summary>
        /// Single-channel helper that delegates to ProfileLoadService.
        /// </summary>
        public async Task<bool> OpenProfileForChannelAsync(int channelIndex, ushort profileId, bool isUnattended = true)
        {
            if (profileId == 0) return true;
            int targetChannel = channelIndex + 1;
            var result = await AppServices.ProfileLoadService.LoadFromDbAsync(
                profileId,
                targetChannel,
                isUnattended ? ProfileLoadSource.ModbusMaster : ProfileLoadSource.ModbusPanel,
                isInteractive: false);

            if (!isUnattended && !result.Success)
            {
                MessageBox.Show(result.Message, "Profile Load Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return result.Success;
        }

        /// <summary>
        /// Batched channel profile loader.
        /// Iterates each channel write in the batch and loads through ProfileLoadService.
        /// </summary>
        public async Task<bool> OpenProfilesBatchAsync(IReadOnlyDictionary<int, ushort> channelWrites, bool isUnattended = true)
        {
            if (channelWrites == null || channelWrites.Count == 0) return false;
            bool allSuccess = true;
            foreach (var (chIdx, pid) in channelWrites)
            {
                bool success = await OpenProfileForChannelAsync(chIdx, pid, isUnattended);
                if (!success) allSuccess = false;
            }
            return allSuccess;
        }

        public void UpdateConfigProfileDisplay()
        {
            int channelCount = chNo;
            if (channelCount < 1) channelCount = 1;
            if (channelCount > 4) channelCount = 4;

            string displayName;
            if (channelCount == 1)
            {
                var info = CurrentProfile.GetForChannel(1);
                if (info != null && info.HasOpenProfile)
                {
                    bool isFile = !string.IsNullOrWhiteSpace(info.FilePath) && (!info.ProfileId.HasValue || info.ProfileId.Value == 0);
                    string name = isFile
                        ? System.IO.Path.GetFileName(info.FilePath!)
                        : (!string.IsNullOrWhiteSpace(info.Name) ? info.Name : $"Profile #{info.ProfileId}");
                    displayName = isFile ? name : $"DB: {name}";
                }
                else
                {
                    displayName = "DB: -";
                }
            }
            else
            {
                bool anyFile = false;
                for (int c = 1; c <= channelCount; c++)
                {
                    var info = CurrentProfile.GetForChannel(c);
                    if (info != null && info.HasOpenProfile && !string.IsNullOrWhiteSpace(info.FilePath) && (!info.ProfileId.HasValue || info.ProfileId.Value == 0))
                    {
                        anyFile = true;
                        break;
                    }
                }

                if (!anyFile)
                {
                    var parts = new List<string>();
                    for (int c = 1; c <= channelCount; c++)
                    {
                        var info = CurrentProfile.GetForChannel(c);
                        string name = (info != null && info.HasOpenProfile)
                            ? (!string.IsNullOrWhiteSpace(info.Name) ? info.Name : (info.ProfileId.HasValue ? $"Profile #{info.ProfileId}" : "-"))
                            : "-";
                        parts.Add($"Ch{c} {name}");
                    }
                    displayName = $"DB: {string.Join(", ", parts)}";
                }
                else
                {
                    var parts = new List<string>();
                    for (int c = 1; c <= channelCount; c++)
                    {
                        var info = CurrentProfile.GetForChannel(c);
                        if (info != null && info.HasOpenProfile)
                        {
                            bool isFile = !string.IsNullOrWhiteSpace(info.FilePath) && (!info.ProfileId.HasValue || info.ProfileId.Value == 0);
                            if (isFile)
                            {
                                string fileName = System.IO.Path.GetFileName(info.FilePath!);
                                parts.Add($"Ch{c} {fileName}");
                            }
                            else
                            {
                                string name = !string.IsNullOrWhiteSpace(info.Name) ? info.Name : (info.ProfileId.HasValue ? $"Profile #{info.ProfileId}" : "-");
                                parts.Add($"DB: Ch{c} {name}");
                            }
                        }
                        else
                        {
                            parts.Add($"Ch{c} -");
                        }
                    }
                    displayName = string.Join(", ", parts);
                }
            }

            filename = displayName;
            lblConfigFileName.Content = displayName;
        }

        private async Task OnModbusChannelProfilesBatchReceivedAsync(IReadOnlyDictionary<int, ushort> batch)
        {
            await OpenProfilesBatchAsync(batch, isUnattended: true);
        }

        /// <summary>
        /// Diagnostic helper to simulate manual File > Open profile loading for path equivalence testing.
        /// </summary>
        public async Task<bool> ManualLoadProfileForEquivalenceTestAsync(int profileId)
        {
            int targetChannel = GetSelectedChannelNumber();
            var result = await AppServices.ProfileLoadService.LoadFromDbAsync(
                profileId,
                targetChannel,
                Services.Interfaces.ProfileLoadSource.MenuOpenDb,
                isInteractive: false);
            return result.Success;
        }
    }

    public class BarcodeScanner
    {
        private readonly StringBuilder _buffer = new();
        private readonly DispatcherTimer _timer;

        public event EventHandler<string>? BarcodeScanned;

        public BarcodeScanner()
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _timer.Tick += (s, e) =>
            {
                if (_buffer.Length > 0)
                {
                    string code = _buffer.ToString();
                    _buffer.Clear();
                    BarcodeScanned?.Invoke(this, code);
                }
                _timer.Stop();
            };
        }

        public void HandleKey(KeyEventArgs e)
        {
            char c = GetCharFromKey(e.Key);
            if (c == '\0')
                return;

            if (e.Key == Key.Enter)
            {
                string code = _buffer.ToString();
                _buffer.Clear();
                _timer.Stop();
                BarcodeScanned?.Invoke(this, code);
            }
            else
            {
                _buffer.Append(c);
                _timer.Stop();
                _timer.Start();
            }
        }

        private static char GetCharFromKey(Key key)
        {
            if (key >= Key.A && key <= Key.Z)
                return (char)('A' + (key - Key.A));
            if (key >= Key.D0 && key <= Key.D9)
                return (char)('0' + (key - Key.D0));
            if (key == Key.OemMinus)
                return '-';
            if (key == Key.Space)
                return ' ';
            if (key == Key.Enter)
                return '\r';

            return '\0';
        }
    }
}
