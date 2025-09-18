using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;

namespace DimexPrintManagerServer
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        static void Main()
        {
            RunWithDebugger();

            ServiceBase[] ServicesToRun;
            ServicesToRun = new ServiceBase[] 
            { 
                new Service1() 
            };
            ServiceBase.Run(ServicesToRun);
        }

        static void RunWithDebugger()
        {
            var service = new DimexPrintManagerServer();
            service.OnDebug();

            System.Threading.Thread.Sleep
                (System.Threading.Timeout.Infinite);
        }
    }
}
