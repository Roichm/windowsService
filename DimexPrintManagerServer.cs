using System;
using System.IO;
using System.ServiceProcess;
using System.Threading;
using System.Diagnostics;
using System.Security.Permissions;
using System.Net.Sockets;
using System.Text;
using Serilog;
using Serilog.Formatting.Json;

namespace DimexPrintManagerServer
{
    class DimexPrintManagerServer: ServiceBase
    {


        private FileSystemWatcher fileWatcher;
        public DimexPrintManagerServer()
        {
            // הגדרת שם השירות כפי שיופיע ברשימת שירותי Windows.
            this.ServiceName = "DimexPrintManagerServer";

            // הגדרת יכולות השירות.
            this.CanStop = true;
            this.CanPauseAndContinue = false;

           
        }

        protected override void OnStart(string[] args)
        {
            if (!Universal.ReadXMLFile())
                Stop();
            else
            {

                Log.Logger = new LoggerConfiguration()
               .WriteTo.File(new JsonFormatter(), Universal.SetupArray.LogsDir)
               .WriteTo.File("all-.logs",
                             rollingInterval: RollingInterval.Day,
                             retainedFileCountLimit: 30)
               .MinimumLevel.Debug()
               .CreateLogger();
                Log.Information("שירות DimexPrintManagerServer מתחיל לפעול.");

                Log.Information("Settings.XML read successfull!");

                string sourceDir = Universal.SetupArray.SourceDir.Replace("\"", "");
                Directory.CreateDirectory(sourceDir);
                string tempDir = Universal.SetupArray.TempDir.Replace("\"", "");
                Directory.CreateDirectory(tempDir);


                fileWatcher = new FileSystemWatcher();
                fileWatcher.Path = sourceDir;
                fileWatcher.Filter = "*.txt";
                fileWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastAccess | NotifyFilters.LastWrite;

                // התחלת הניטור.
                fileWatcher.EnableRaisingEvents = true;

                fileWatcher.Created += OnFileCreated;

                Log.Information($"השירות החל לנטר אחר קבצים בתיקייה: {Universal.SetupArray.SourceDir}");
            }
        }

        /// <summary>
        /// מתודה זו מופעלת בכל פעם שקובץ חדש נוצר בתיקיית המקור.
        /// היא מטפלת בלוגיקה של העברת הקובץ והדפסתו.
        /// </summary>
        private void OnFileCreated(object source, FileSystemEventArgs e)
        {
            Log.Information($"זוהה קובץ חדש: {e.FullPath}");

            // העברת הקובץ לתיקייה זמנית כדי לוודא שאין נעילה.
            string fileName = Path.GetFileName(e.FullPath);
            string tempFilePath = Path.Combine(Universal.SetupArray.TempDir, fileName);

            try
            {
                // ממתינים זמן קצר כדי לוודא שהקובץ סיים להיכתב.
                Thread.Sleep(500);
                File.Copy(e.FullPath, tempFilePath);
                Log.Information($"הקובץ הועבר בהצלחה לתיקייה זמנית: {tempFilePath}");
                CheckAndClearPrinterMemory();

                // הדפסת הקובץ באמצעות BarTender.
                String newTempFilePath = $"\"{tempFilePath}\"";
                PrintLabelWithBarTender(newTempFilePath);

                // לאחר ההדפסה, ניתן למחוק את הקובץ הזמני.
                File.Delete(tempFilePath);
                    Log.Information($"הקובץ הזמני נמחק: {tempFilePath}");
            }
                catch (Exception ex)
                {
                    Log.Error($"אירעה שגיאה בעיבוד הקובץ {fileName}: {ex.Message}");
                }
            }

        private void CheckAndClearPrinterMemory()
        {
            // בדיקת תקשורת עם המדפסת וניקוי זיכרון.
            TcpClient client = null;
            StreamWriter sWriter = null;
            StreamReader sReader = null;
            String curPrinterIP = Universal.SetupArray.PrinterIP;

            try
            {
                client = new TcpClient(AddressFamily.InterNetwork);

                IAsyncResult AsyncRes = client.BeginConnect(Universal.SetupArray.PrinterIP, 9100, null, null);

                if (!AsyncRes.AsyncWaitHandle.WaitOne(5000))
                {
                    Log.Information("[Printer " + curPrinterIP + "] Can't connect to printer");
                    Console.WriteLine("[Printer " + curPrinterIP + "] Can't connect to printer");
                }
                else if (client.Connected)
                {
                    sReader = new StreamReader(client.GetStream(), Encoding.Default);
                    sWriter = new StreamWriter(client.GetStream(), Encoding.Default);
                    sWriter.AutoFlush = true;


                    ////Memory Clean
                    //sWriter.Write("~JA");
                    //Thread.Sleep(500);

                    DateTime startTime = DateTime.Now;
                    bool memoryCleared = false;
                    

                    while (!memoryCleared && (DateTime.Now - startTime).TotalSeconds < 60)
                    {
                        //Memory Clean
                        sWriter.Write("~JA");
                        Thread.Sleep(500);

                        // Send the ~HS (Host Status) command to get the printer's status
                        sWriter.Write("~HS");
                        Thread.Sleep(500); // Wait for a brief response time

                        // Read the response from the printer
                        string response = sReader.ReadLine();

                        // Parse the response to check for memory status.
                        // The ~HS response is a comma-separated string.
                       
                        string[] statusFields = response.Split(',');
                        if (statusFields.Length > 4 && statusFields[4] == "000")
                        {
                            memoryCleared = true;
                            Log.Information("[Printer " + curPrinterIP + "] Memory cleared successfully.");
                            Console.WriteLine("[Printer " + curPrinterIP + "] Memory cleared successfully.");
                        }
                    }
                    if (!memoryCleared )
                    {
                        Log.Information("[Printer " + curPrinterIP + "] Warning: Memory did not clear within the specified timeout.");
                        Console.WriteLine("[Printer " + curPrinterIP + "] Warning: Memory did not clear within the specified timeout.");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("[Printer " + curPrinterIP + "] Error while checking/clearing memory: " + ex.Message);
            }
            finally
            {
                if (sWriter != null) sWriter.Close();
                if (sReader != null) sReader.Close();
                if (client != null) client.Close();
            }

        }

        /// <summary>
        /// מתודה זו מפעילה את BarTender באמצעות שורת הפקודה כדי להדפיס את המדבקה.
        /// </summary>
        /// <param name="filePath">הנתיב המלא לקובץ הטקסט הזמני להדפסה.</param>
        private void PrintLabelWithBarTender(string filePath)
        {
            try
            {
                string strArgs = Universal.SetupArray.BarTenderArgs;
                strArgs = strArgs.Replace("%F", Universal.SetupArray.BarTenderTemplate);
                strArgs = strArgs.Replace("%L", filePath);
                strArgs = strArgs.Replace("%P", Universal.SetupArray.PrinterName);
                Console.WriteLine(strArgs);

                // יצירת מופע חדש של ProcessStartInfo להגדרת התהליך.
                ProcessStartInfo startInfo = new ProcessStartInfo();

                startInfo.FileName = Universal.SetupArray.BarTenderPath;
                startInfo.Arguments = strArgs;
               

                Console.WriteLine(Universal.SetupArray.BarTenderPath);
                // הפעלת התהליך.
                Process.Start(startInfo);

                Console.WriteLine("הדפסת BarTender הופעלה בהצלחה.");
            }
            catch (Exception ex)
            {
                // טיפול בשגיאות, למשל אם קובץ ההפעלה לא נמצא.
                Console.WriteLine($"אירעה שגיאה: {ex.Message}");
                Log.Error($"אירעה שגיאה בהפעלת BarTender: {ex.Message}");
            }
        }
        public void OnDebug()
        {
            OnStart(null);
        }
    }
}
