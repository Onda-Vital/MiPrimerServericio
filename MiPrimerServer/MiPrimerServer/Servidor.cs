using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading;

public class Server
{
    public bool ServerRunning { get; set; } = true;

    private Socket s;

    private readonly EventLog _eventLog;

    // Portos por defecto
    private readonly int[] _portosDefecto = new[] { 31416, 31415 };

    public Server(EventLog eventLog)
    {
        _eventLog = eventLog;
    }


    //Le os portos dende %PROGRAMDATA\portos.txt%. Se falla, usa defautls. Ademais: si hai portos no arquivo, primeiro intenta eses e logo os defautls
    private int[] ObtenerPortos()
    {
        int[] portos = _portosDefecto;

        try
        {
            string portosRuta = Environment.ExpandEnvironmentVariables("%PROGRAMDATA%") + "\\portos.txt";

            if (File.Exists(portosRuta))
            {
                string contenido = File.ReadAllText(portosRuta);
                var desdeArchivo = contenido
                    .Split(new[] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => int.Parse(x.Trim()))
                    .ToArray();

                // Fallback
                portos = desdeArchivo
                    .Concat(_portosDefecto)
                    .Distinct()
                    .ToArray();
            }
        }
        catch (Exception ex)
        {
            // Erro ao ler o arquivo -> visor
            _eventLog.WriteEntry($"Error al leer el archivo de puertos: {ex.Message}", EventLogEntryType.Error);

            // seguimos con defaults
            portos = _portosDefecto;
        }

        return portos;
    }

    public void InitServer()
    {
        int[] portos = ObtenerPortos();

        foreach (var porto in portos)
        {
            try
            {
                s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                IPEndPoint ie = new IPEndPoint(IPAddress.Any, porto);

                s.Bind(ie);
                s.Listen(10);

                // Infomramos ao visor dos portos
                _eventLog.WriteEntry($"Servidor iniciado. Escuchando en el puerto {porto}", EventLogEntryType.Information);

                break; // portos válido
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                // portos ocupado, probamos seguinte
                s?.Close();
                s = null;
            }
            catch (Exception ex)
            {
                s?.Close();
                s = null;
                _eventLog.WriteEntry($"Error al iniciar en el puerto {porto}: {ex.Message}", EventLogEntryType.Error);
            }
        }

        if (s == null)
        {
            _eventLog.WriteEntry("No hay puertos disponibles (ocupados). El servicio finalizará.", EventLogEntryType.Error);
            ServerRunning = false;
            return;
        }

        try
        {
            while (ServerRunning)
            {
                Socket client = s.Accept();
                Thread fio = new Thread(() => ClientDispatcher(client));
                fio.IsBackground = true;
                fio.Start();
            }
        }
        catch (SocketException ex)
        {
            _eventLog.WriteEntry($"SocketException en el bucle principal: {ex.Message}", EventLogEntryType.Error);
        }
        catch (Exception ex)
        {
            _eventLog.WriteEntry($"Error en el bucle principal: {ex.Message}", EventLogEntryType.Error);
        }
        finally
        {
            try { s?.Close(); } catch { /* nada */ }
        }
    }

    private void ClientDispatcher(Socket sClient)
    {
        using (sClient)
        {
            Encoding codificacion = Encoding.UTF8;

            using (NetworkStream ns = new NetworkStream(sClient))
            using (StreamReader sr = new StreamReader(ns, codificacion))
            using (StreamWriter sw = new StreamWriter(ns, codificacion))
            {
                sw.AutoFlush = true;

                string msg = "";
                try
                {
                    msg = sr.ReadLine();

                    if (msg == null)
                        return;

                    LogComando(sClient, msg);

                    switch (msg)
                    {
                        case "all":
                            sw.WriteLine($"A hora e date actual é: {DateTime.Now}");
                            break;

                        case "time":
                            sw.WriteLine($"A hora actual é: {DateTime.Now.ToLongTimeString()}");
                            break;

                        case "date":
                            sw.WriteLine($"A data actual é: {DateTime.Now.ToShortDateString()}");
                            break;

                        default:

                            if (msg.StartsWith("close"))
                            {
                                sw.WriteLine("Comando 'close' deshabilitado en modo servicio.");
                                // Non paramos o servicio
                                break;
                            }

                            _eventLog.WriteEntry($"Comando no válido recibido: {msg}", EventLogEntryType.Warning);
                            sw.WriteLine("Comando non recoñecido");
                            break;
                    }
                }
                catch (IOException ex)
                {
                    _eventLog.WriteEntry($"IOException con cliente: {ex.Message}", EventLogEntryType.Error);
                }
                catch (Exception ex)
                {
                    _eventLog.WriteEntry($"Error con cliente: {ex.Message}", EventLogEntryType.Error);
                }
            }
        }
    }

    private void LogComando(Socket cliente, string comando)
    {
        try
        {
            string ruta = Environment.ExpandEnvironmentVariables("%PROGRAMDATA%") + "\\server.log";
            IPEndPoint ie = (IPEndPoint)cliente.RemoteEndPoint;

            string linea = $"[{DateTime.Now:yyyy/MM/dd HH:mm:ss}-@{ie.Address}:{ie.Port}] {comando}";
            File.AppendAllText(ruta, linea + Environment.NewLine);
        }
        catch (Exception ex)
        {
            // Se da erro o log ao arquivo, o notificamos
            _eventLog.WriteEntry($"Error escribiendo server.log: {ex.Message}", EventLogEntryType.Error);
        }
    }

    //Usamos o close pra deter o ServerRunning
    public bool pechar(string comando)
    {
        string ruta = Environment.ExpandEnvironmentVariables("%PROGRAMDATA%") + "\\contrasinal.txt";
        if (!File.Exists(ruta))
        {
            return false;
        }

        if (comando.StartsWith("close "))
        {
            string c_correcto = File.ReadAllText(ruta);
            if (comando.Substring(6) == c_correcto)
            {
                return true;
            }
        }

        return false;
    }

    public void StopServer()
    {
        // Parada “legal” desde el servicio (services.msc -> Stop)
        ServerRunning = false;
        try { s?.Close(); } catch { /* nada */ }
    }
}