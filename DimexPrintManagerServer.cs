using System;
using System.IO;
using System.ServiceProcess;
using System.Threading;
using System.Diagnostics;
using System.Security.Permissions;
using System.Net.Sockets;
using System.Text;

namespace DimexPrintManagerServer
{
    class DimexPrintManagerServer: ServiceBase
    {
        //private const string SOURCE_FOLDER = "C:\\PrintJobs\\Input";
        //private const string TEMP_FOLDER = "C:\\PrintJobs\\Temp";
        //private const string BARTENDER_PATH = @"C:\Program Files\Seagull\BarTender 2016\bartend.exe";
        //private const string PRINTER_NAME = "MyLabelPrinter"; // שם המדפסת ב-Windows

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
            WriteToEventLog("שירות DimexPrintManagerServer מתחיל לפעול.");
            if (!Universal.ReadXMLFile())
                Stop();
            else
            {
                
                WriteToEventLog("Settings.XML read successfull!");
                
                Directory.CreateDirectory(Universal.SetupArray.SourceDir);
                Directory.CreateDirectory(Universal.SetupArray.TempDir);




                fileWatcher = new FileSystemWatcher();
                fileWatcher.Path = Universal.SetupArray.SourceDir;
                fileWatcher.Filter = "*.txt";
                fileWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime;

                fileWatcher.Created += OnFileCreated;

                // התחלת הניטור.
                fileWatcher.EnableRaisingEvents = true;

                WriteToEventLog($"השירות החל לנטר אחר קבצים בתיקייה: {Universal.SetupArray.SourceDir}");
            }
        }

        /// <summary>
        /// מתודה זו מופעלת בכל פעם שקובץ חדש נוצר בתיקיית המקור.
        /// היא מטפלת בלוגיקה של העברת הקובץ והדפסתו.
        /// </summary>
        private void OnFileCreated(object source, FileSystemEventArgs e)
        {
            WriteToEventLog($"זוהה קובץ חדש: {e.FullPath}");

            // העברת הקובץ לתיקייה זמנית כדי לוודא שאין נעילה.
            string fileName = Path.GetFileName(e.FullPath);
            string tempFilePath = Path.Combine(Universal.SetupArray.TempDir, fileName);

            try
            {
                // ממתינים זמן קצר כדי לוודא שהקובץ סיים להיכתב.
                Thread.Sleep(500);
                File.Copy(e.FullPath, tempFilePath);
                WriteToEventLog($"הקובץ הועבר בהצלחה לתיקייה זמנית: {tempFilePath}");
                CheckAndClearPrinterMemory();

                // הדפסת הקובץ באמצעות BarTender.
                PrintLabelWithBarTender(tempFilePath);



                // לאחר ההדפסה, ניתן למחוק את הקובץ הזמני.
                File.Delete(tempFilePath);
                    WriteToEventLog($"הקובץ הזמני נמחק: {tempFilePath}");
            }
                catch (Exception ex)
                {
                    WriteToEventLog($"אירעה שגיאה בעיבוד הקובץ {fileName}: {ex.Message}");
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
                    WriteToEventLog("[Printer " + curPrinterIP + "] Can't connect to printer");
                    Console.WriteLine("[Printer " + curPrinterIP + "] Can't connect to printer");
                }
                else if (client.Connected)
                {
                    sReader = new StreamReader(client.GetStream(), Encoding.Default);
                    sWriter = new StreamWriter(client.GetStream(), Encoding.Default);
                    sWriter.AutoFlush = true;

                    //Memory Clean
                    sWriter.Write("~JA");
                    Thread.Sleep(2000);



                }
            }
            catch (Exception ex)
            {
                WriteToEventLog("[Printer " + curPrinterIP + "] Error while clearing memory: " + ex.Message);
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
                // יצירת מופע חדש של ProcessStartInfo להגדרת התהליך.
                ProcessStartInfo startInfo = new ProcessStartInfo();

                // הגדרת הנתיב המלא לקובץ ההפעלה של BarTender.
                startInfo.FileName = @"C:\Program Files\Seagull\BarTender\bartend.exe";

                // הגדרת הארגומנטים (הפרמטרים) עבור שורת הפקודה.
                // יש להשתמש בתווית @ כדי למנוע בעיות עם מירכאות.
                string arguments = @"C:\Projects\DimexPrintManagerServer\DimexPrintManagerServer\bin\Debug\Tosaf.btw /P /C=3 /D=" + $"{filePath}";

                Console.WriteLine(arguments);
                
                
                startInfo.Arguments = arguments;

                // UseShellExecute=true מאפשר הרצה של התהליך כאילו בוצע דרך Windows Explorer.
                startInfo.UseShellExecute = true;

                // הפעלת התהליך.
                Process.Start(startInfo);

                Console.WriteLine("הדפסת BarTender הופעלה בהצלחה.");
            }
            catch (Exception ex)
            {
                // טיפול בשגיאות, למשל אם קובץ ההפעלה לא נמצא.
                Console.WriteLine($"אירעה שגיאה: {ex.Message}");
                WriteToEventLog($"אירעה שגיאה בהפעלת BarTender: {ex.Message}");
            }
        }


        /// <summary>
        /// מתודת עזר לכתיבת הודעות ליומן האירועים של Windows (Event Log).
        /// זה חיוני לדיבוג שירות שרץ ברקע.
        /// </summary>
        /// <param name="message">ההודעה לכתיבה ביומן.</param>
        private void WriteToEventLog(string message)
        {
            try
            {
                // וודא שמקור האירועים קיים לפני הכתיבה ליומן.
                if (!EventLog.SourceExists(this.ServiceName))
                {
                    EventLog.CreateEventSource(this.ServiceName, "Application");
                }

                EventLog.WriteEntry(this.ServiceName, message);
            }
            catch (Exception ex)
            {
                // אם הכתיבה נכשלת, ייתכן שאין הרשאות מתאימות.
                Console.WriteLine($"אירעה שגיאה בכתיבה ליומן האירועים: {ex.Message}");
            }
        }
        public void OnDebug()
        {
            OnStart(null);
        }

        //protected override void OnStop()
        //{
        //    // עצירת הניטור.
        //    if (fileWatcher != null)
        //    {
        //        fileWatcher.EnableRaisingEvents = false;
        //        fileWatcher.Dispose();
        //    }

        //    WriteToEventLog("שירות DimexPrintManagerServer נעצר.");
        //}

    }
}
