using System;
using TrackerSQL.Classes;

namespace TrackerSQL.Managers
{
    /// <summary>
    /// Adds the 3.0.3.1 order flag columns (SQLCommands-OrderFlags-01.xml) and gives every area one delivery
    /// order (SQLCommands-AreaDeliveryOrder-01.xml). Run from Application_Start because OrdersTbl.InvoiceTypeID
    /// is read by most order pages.
    /// </summary>
    public static class OrderFlagsSchemaInstaller
    {
        public const string XmlFileName = "SQLCommands-OrderFlags-01.xml";
        public const string AreaDeliveryOrderXmlFileName = "SQLCommands-AreaDeliveryOrder-01.xml";
        public const string DriverGpsXmlFileName = "SQLCommands-DriverGps-01.xml";
        public const string DriverGps2XmlFileName = "SQLCommands-DriverGps-02.xml";
        public const string DriverGps3XmlFileName = "SQLCommands-DriverGps-03.xml";
        public const string DriverGps4XmlFileName = "SQLCommands-DriverGps-04.xml";
        public const string DriverGps5XmlFileName = "SQLCommands-DriverGps-05.xml";
        public const string DriverGps6XmlFileName = "SQLCommands-DriverGps-06.xml";
        public const string DriverGps7XmlFileName = "SQLCommands-DriverGps-07.xml";
        public const string DriverGps8XmlFileName = "SQLCommands-DriverGps-08.xml";
        public const string DriverGps9XmlFileName = "SQLCommands-DriverGps-09.xml";
        public const string DriverGps10XmlFileName = "SQLCommands-DriverGps-10.xml";
        public const string DriverGps11XmlFileName = "SQLCommands-DriverGps-11.xml";
        public const string DriverGps12XmlFileName = "SQLCommands-DriverGps-12.xml";
        public const string DriverGps13XmlFileName = "SQLCommands-DriverGps-13.xml";
        public const string DriverGps14XmlFileName = "SQLCommands-DriverGps-14.xml";
        public const string DriverGps15XmlFileName = "SQLCommands-DriverGps-15.xml";
        public const string DriverGps16XmlFileName = "SQLCommands-DriverGps-16.xml";
        public const string DriverGps17XmlFileName = "SQLCommands-DriverGps-17.xml";
        public const string DriverGps18XmlFileName = "SQLCommands-DriverGps-18.xml";
        public const string DriverGps19XmlFileName = "SQLCommands-DriverGps-19.xml";
        public const string OrderDoneXmlFileName = "SQLCommands-OrderDone-01.xml";
        public const string OrderDone2XmlFileName = "SQLCommands-OrderDone-02.xml";
        public const string ClientMailXmlFileName = "SQLCommands-ClientMail-01.xml";
        public const string ClientMail2XmlFileName = "SQLCommands-ClientMail-02.xml";

        private static readonly object Sync = new object();
        private static bool _ready;

        public static void EnsureReady()
        {
            if (_ready)
                return;

            lock (Sync)
            {
                if (_ready)
                    return;

                string message = Run();
                if (message != null)
                    throw new InvalidOperationException("Order flag schema could not be created: " + message);
            }
        }

        /// <summary>Runs the schema pack now. Returns null on success, otherwise the error.</summary>
        public static string Run()
        {
            try
            {
                int ran = XmlSchemaCommandRunner.RunFiles(new[] { XmlFileName, AreaDeliveryOrderXmlFileName, DriverGpsXmlFileName, DriverGps2XmlFileName, DriverGps3XmlFileName, DriverGps4XmlFileName, DriverGps5XmlFileName, DriverGps6XmlFileName, DriverGps7XmlFileName, DriverGps8XmlFileName, DriverGps9XmlFileName, DriverGps10XmlFileName, DriverGps11XmlFileName, DriverGps12XmlFileName, DriverGps13XmlFileName, DriverGps14XmlFileName, DriverGps15XmlFileName, DriverGps16XmlFileName, DriverGps17XmlFileName, DriverGps18XmlFileName, DriverGps19XmlFileName, OrderDoneXmlFileName, OrderDone2XmlFileName, ClientMailXmlFileName, ClientMail2XmlFileName }, out string error);
                if (!string.IsNullOrEmpty(error))
                    return error;
                _ready = true;
                AppLogger.WriteLog(SystemConstants.LogTypes.System, "Order flag schema ready (" + ran + " command(s)).");
                return null;
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.System, "Order flag schema ensure failed: " + ex.Message);
                return ex.Message;
            }
        }
    }
}
