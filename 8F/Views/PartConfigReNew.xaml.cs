using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace _8F
{
    /// <summary>
    /// Interaction logic for Window1.xaml
    /// </summary>
    public partial class PartConfigReNew : Window
    {
        public bool IsSaved = false;
        public DeviceCOM? portCOM;

        public PartConfigReNew()
        {
            InitializeComponent();

            if (DeviceCOM.part == null)
            {
                DeviceCOM.part = new Part();
            }

            BindUI();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void btnConfigSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (DeviceCOM.part == null)
                {
                    DeviceCOM.part = new Part();
                }

                var msg = Validaton();
                if (msg.Count == 0)
                {
                    DeviceCOM.part.ProductionOrder = txtProductionOrder.Text;
                    DeviceCOM.part.MachineNumber = txtMachineNumber.Text;
                    DeviceCOM.part.PartFamily = ddlPartFamily.Text;
                    DeviceCOM.part.PartNumber = ddlPartNumber.Text;


                    //Common fields
                    DeviceCOM.part.BatchName = ddlShift.Text;
                    DeviceCOM.part.Name = ddlPartNumber.Text;
                    DeviceCOM.part.CheckedBy = ddlOperator.Text;

                    if (DeviceCOM.IsLogRequiredOnBalance)
                    {

                        if (DeviceCOM.IsSystemBusy)
                        {
                            msg.Add("System is busy so you can not perform this command, please wait...");
                            return;
                        }

                        byte[] data = new byte[6];
                        data[0] = Convert.ToByte(2);
                        data[1] = Convert.ToByte(19);
                        data[2] = Convert.ToByte(1);
                        data[3] = DeviceCOM.IsLogEnable ? Convert.ToByte(2) : Convert.ToByte(1);

                        var rat = portCOM != null && portCOM.WriteDataInBytes(data);

                        if (rat)
                        {
                            DeviceCOM.IsLogEnable = true;
                            IsSaved = true;
                            lblMsg.Content = "Log has been started!!!";
                        }
                        else
                        {
                            lblMsg.Content = "Unable to start log becuase no response from the ECT Instrument, please reboot it and start log again!!!";
                        }
                    }
                    else
                    {
                        DeviceCOM.IsLogEnable = true;
                        IsSaved = true;
                        lblMsg.Content = "Log has been started!!!";
                    }

                   
                }
                else
                {
                    lblMsg.Content = "Validatoin Error:-";
                    foreach (var m in msg)
                    {
                        lblMsg.Content = lblMsg.Content + "\r\n" + (msg.IndexOf(m) + 1).ToString() + ". " + m;
                    }
                }
            }
            catch (Exception)
            {
                lblMsg.Content = "Error while saving the Configuration!!!";
            }
        }

        public List<string> Validaton()
        {
            List<string> validationMsg = new List<string>();
            if (string.IsNullOrEmpty(txtProductionOrder.Text))
            {
                validationMsg.Add("Please enter production order!");
            }
            if (string.IsNullOrEmpty(txtMachineNumber.Text))
            {
                validationMsg.Add("Please enter machine number!");
            }

            return validationMsg;
        }

        private void PreviewTextInput_NumericOnly(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }

        private void PreviewTextInput_NumericWithNegativeOnly(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("^[0-9]+([0-9]-)+$");
            e.Handled = regex.IsMatch(e.Text);
        }

        private void BindUI()
        {
            ddlShift.ItemsSource = new List<string> { "I", "II", "III" };

            txtProductionOrder.Text = DeviceCOM.part?.ProductionOrder;
            txtMachineNumber.Text = DeviceCOM.part?.MachineNumber;

            ddlShift.Text = DeviceCOM.part?.BatchName;
            ddlPartFamily.Text = DeviceCOM.part?.PartFamily;
            ddlPartNumber.Text = DeviceCOM.part?.PartNumber;

            ddlOperator.Text = DeviceCOM.part?.CheckedBy;
        }
    }
}
