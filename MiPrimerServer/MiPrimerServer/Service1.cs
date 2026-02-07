using System.Diagnostics;
using System.ServiceProcess;
using System.Threading;

namespace MiPrimerServer
{
    public partial class MiPrimerServicio : ServiceBase
    {
        private Thread _serverThread;
        private Server _server;
        private EventLog _eventLog;

        public MiPrimerServicio()
        {
            InitializeComponent();

            if (!EventLog.SourceExists(ServiceName))
            {
                EventLog.CreateEventSource(ServiceName, "Application");
            }

            _eventLog = new EventLog
            {
                Source = ServiceName,
                Log = "Application"
            };
        }


        protected override void OnStart(string[] args)
        {
            _eventLog.WriteEntry("Servicio iniciado");

            _serverThread = new Thread(() =>
            {
                _server = new Server(_eventLog);
                _server.InitServer();
            });

            _serverThread.IsBackground = true;
            _serverThread.Start();
        }

        protected override void OnStop()
        {
            _eventLog.WriteEntry("Servicio detenido");
        }
    }
}
