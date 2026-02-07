using System.ServiceProcess;

namespace MiPrimerServer
{
    internal static class Program
    {
        static void Main()
        {
            ServiceBase[] ServicesToRun =
            {
                new MiPrimerServicio()

            };

            ServiceBase.Run(ServicesToRun);

        }
    }
}
