using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace DimexPrintManagerServer
{
    class Universal
    {
        //Directory and files names-----------------------------------------------
        public static string AppDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + @"\PrintJobs";
        public static string GlobalPaph = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);

        public static string SettingsFileName = AppDir + @"\Settings.xml";
        //public static string LogsDir = AppDir + @"\Logs\logs.json";

        //Service object for writing to EventLog----------------------------------
        private  DimexPrintManagerServer srv = new DimexPrintManagerServer();
        //------------------------------------------------------------------------

        //Setup XML structure-----------------------------------------------------
        public static class SetupArray
        {
            public static string PrinterIP;
            public static string PrinterName;
            public static string SourceDir;
            public static string LogsDir;
            public static string TempDir;
            public static string BarTenderPath;
            public static string BarTenderArgs;
            public static string BarTenderTemplate;
            public static int WaitForClearPrinterBuffer;
        };
        //------------------------------------------------------------------------
        //Reading from XML file---------------------------------------------------
        public static bool ReadXMLFile()
        {
            if (!File.Exists(SettingsFileName))
            {
                SetupArray.PrinterIP = "172.17.2.53";
                SetupArray.SourceDir = AppDir + @"\Source";
                SetupArray.LogsDir = AppDir + @"\Logs\logs.json";
                SetupArray.TempDir = AppDir + @"\Temp";
                SetupArray.BarTenderPath = @"C:\Program Files\Seagull\BarTender 2022\BarTend.exe";
                //SetupArray.BarTenderTemplate = $@"""{GlobalPaph}\Tosaf.btw""";
                SetupArray.BarTenderTemplate = $@"""{AppDir}\Tosaf.btw""";
                SetupArray.BarTenderArgs = "/f=%F /D=%L /PRN=%P /P /X";
                SetupArray.PrinterName = "\"ZDesigner ZD621R-203dpi ZPL\"";
                SetupArray.WaitForClearPrinterBuffer = 5;//??

        ReWriteXMLFile();
                return true;
            }
            try
            {
                // Load the XML file into an XDocument object.
                XDocument doc = XDocument.Load(Universal.SettingsFileName);

                // Get the root element.
                XElement root = doc.Root;

                // Find the <ItemSettings> element within the document.
                // Using Descendants allows you to find it regardless of where it is nested.
                XElement settingsElement = root.Descendants("ItemSettings").FirstOrDefault();

                if (settingsElement == null)
                {
                    // Return a new instance if no settings element is found.
                    Console.WriteLine("Could not find <ItemSettings> element in the XML file.");
                    return false;
                }

                

                // Safely retrieve each element's value using Element() and null-conditional operators.
                // We use a helper method to handle null values and parsing errors.
                SetupArray.PrinterIP = GetElementValue(settingsElement,"PrinterIP");
                SetupArray.PrinterName = GetElementValue(settingsElement,"PrinterName");
                SetupArray.SourceDir = GetElementValue(settingsElement,"SourceDir");
                SetupArray.LogsDir = GetElementValue(settingsElement,"LogsDir");
                SetupArray.TempDir = GetElementValue(settingsElement,"TempDir");
                SetupArray.BarTenderTemplate = GetElementValue(settingsElement, "BarTenderTemplate");
                SetupArray.BarTenderPath = GetElementValue(settingsElement, "BarTenderPath");
                SetupArray.BarTenderArgs = GetElementValue(settingsElement, "BarTenderArgs");
                SetupArray.WaitForClearPrinterBuffer = GetElementValueAsInt(settingsElement, "WaitForClearPrinterBuffer");

                Console.WriteLine(SetupArray.PrinterIP);
                Console.WriteLine(SetupArray.PrinterName);
                Console.WriteLine(SetupArray.BarTenderTemplate);
                Console.WriteLine(SetupArray.SourceDir);

            }
            catch (FileNotFoundException)
            {
                Console.WriteLine($"Error: The file '{Universal.SettingsFileName}' was not found.");
               
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"An error occurred while reading the XML file: {ex.Message}");

                return false;
            }
            return true;
        }

        private static string GetElementValue(XElement parent, string elementName)
        {
            // Find the element by name and return its value.
            // If the element doesn't exist, this returns an empty string instead of crashing.
            return parent.Element(elementName)?.Value ?? string.Empty;
        }

        private static int GetElementValueAsInt(XElement parent, string elementName)
        {
            // Try to parse the element's value as an integer.
            // If it fails, it returns 0.
            string value = GetElementValue(parent, elementName);
            if (int.TryParse(value, out int result))
            {
                return result;
            }
            return 0;
        }

        public static void ReWriteXMLFile()
        {
            XmlTextWriter strXML = null;

            if (!Directory.Exists(AppDir))
            {
                Directory.CreateDirectory(AppDir);
            }

            try
            {
                if (File.Exists(SettingsFileName))
                    File.Delete(SettingsFileName);

                strXML = new XmlTextWriter(SettingsFileName, Encoding.Unicode);
                strXML.Formatting = Formatting.Indented;

                strXML.WriteStartDocument();
                strXML.WriteStartElement("ItemsSettingsList"); // Renamed the root element to match your original XML
                strXML.WriteAttributeString("xmlns", "bk", null, "urn:samples");

                strXML.WriteStartElement("ItemSettings");
                strXML.WriteAttributeString("bk", "Date", "urn:samples", DateTime.Now.ToShortDateString());

                strXML.WriteStartElement("PrinterIP");
                strXML.WriteString(SetupArray.PrinterIP);
                strXML.WriteEndElement();

                strXML.WriteStartElement("PrinterName");
                strXML.WriteString(SetupArray.PrinterName);
                strXML.WriteEndElement();

                strXML.WriteStartElement("SourceDir");
                strXML.WriteString(SetupArray.SourceDir);
                //strXML.WriteString($"\"{Universal.SetupArray.SourceDir}\"");
                strXML.WriteEndElement();

                strXML.WriteStartElement("LogsDir");
                strXML.WriteString(SetupArray.LogsDir);
                strXML.WriteEndElement();

                strXML.WriteStartElement("TempDir");
                strXML.WriteString(SetupArray.TempDir);
                strXML.WriteEndElement();

                strXML.WriteStartElement("BarTenderPath");
                strXML.WriteString(SetupArray.BarTenderPath);
                strXML.WriteEndElement();

                strXML.WriteStartElement("BarTenderArgs");
                strXML.WriteString(SetupArray.BarTenderArgs);
                strXML.WriteEndElement();

                strXML.WriteStartElement("BarTenderTemplate");
                strXML.WriteString(SetupArray.BarTenderTemplate);
                strXML.WriteEndElement();

                strXML.WriteStartElement("WaitForClearPrinterBuffer");
                strXML.WriteValue(SetupArray.WaitForClearPrinterBuffer);
                strXML.WriteEndElement();



                // End the ItemSettings element
                strXML.WriteEndElement();

                // End the ItemsSettingsList root element
                strXML.WriteEndElement();
            }
            catch (Exception ex)
            {
                // Logging the exception message
                Debug.WriteLine("[RewriteXMLFile] - " + ex.Message);
            }
            finally
            {
                if (strXML != null)
                {
                    strXML.Flush();
                    strXML.Close();
                }
            }
        }
    }
    
}
