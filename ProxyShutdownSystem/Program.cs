using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

namespace ProxyShutdownSystem
{
    class Program
    {
        // Importación para abrir consola desde app invisible
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        static extern bool FreeConsole();

        // Variables de configuración
        static int HORA = 23, MIN = 0, A_CENTRO = 5, A_TOAST = 2, A_EXTRA = 1;
        static DateTime _ultimaHoraSincro;
        static Stopwatch _cronometro = new Stopwatch();
        static string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.proxy");
        static string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log_apagado.txt");

        [STAThread]
        static async Task Main(string[] args)
        {
            CargarConfig();

            // MODO ADMINISTRADOR: Si se ejecuta con el parámetro -admin
            if (args.Length > 0 && args[0] == "-admin")
            {
                AbrirInterfazAdmin();
                // Una vez cerrada la interfaz de admin, el programa termina 
                // para que puedas reiniciarlo como servicio.
                return;
            }

            // MODO SERVICIO: Inicia el bucle de monitoreo
            Log("Servicio PROXY iniciado en modo invisible.");
            await BucleMonitoreo();
        }

        static async Task BucleMonitoreo()
        {
            bool a5 = false, a2 = false, a1 = false;

            while (true)
            {
                await SincronizarHora();
                DateTime ahora = _ultimaHoraSincro.Add(_cronometro.Elapsed);

                DateTime obj = new DateTime(ahora.Year, ahora.Month, ahora.Day, HORA, MIN, 0);
                if (ahora > obj) obj = obj.AddDays(1);

                double minFaltan = (obj - ahora).TotalMinutes;

                // Lógica de Alertas usando los tiempos configurados
                if (minFaltan <= A_CENTRO && minFaltan > (A_CENTRO - 1) && !a5)
                {
                    a5 = true;
                    Task.Run(() => MessageBox.Show($"SISTEMA PROXY: Apagado programado en {A_CENTRO} min.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly));
                }

                if (minFaltan <= A_TOAST && !a2)
                {
                    a2 = true;
                    MostrarToast("Proxy System", $"Quedan {A_TOAST} minutos.");
                }

                if (ahora.Hour == HORA && ahora.Minute == MIN)
                {
                    Log("Hora alcanzada. Apagando equipo.");
                    Process.Start("shutdown", "/s /f /t 30");
                    break;
                }

                await Task.Delay(20000); // Revisar cada 20 seg
            }
        }

        static void AbrirInterfazAdmin()
        {
            AllocConsole();
            Console.Title = "PROXY 2026 - PANEL ADMIN";
            Console.WriteLine("Acceso de Administrador. Ingrese clave:");
            if (Console.ReadLine() == "admin123")
            {
                Console.WriteLine("\n--- CONFIGURACION DE TIEMPOS ---");
                Console.Write($"Nueva Hora Apagado (0-23) [Actual {HORA}]: ");
                int.TryParse(Console.ReadLine(), out HORA);
                Console.Write($"Minutos Alerta Central [Actual {A_CENTRO}]: ");
                int.TryParse(Console.ReadLine(), out A_CENTRO);

                GuardarConfig();
                Console.WriteLine("\nConfiguracion Guardada. Presione una tecla para salir...");
            }
            Console.ReadKey();
            FreeConsole();
        }

        // --- MÉTODOS DE APOYO ---

        static async Task SincronizarHora()
        {
            try
            {
                using (var client = new HttpClient())
                {
                    var resp = await client.GetAsync("https://www.google.com", HttpCompletionOption.ResponseHeadersRead);
                    if (resp.Headers.Date.HasValue)
                    {
                        _ultimaHoraSincro = resp.Headers.Date.Value.LocalDateTime;
                        _cronometro.Restart();
                    }
                }
            }
            catch
            {
                if (_ultimaHoraSincro == default)
                {
                    _ultimaHoraSincro = DateTime.Now;
                    _cronometro.Restart();
                }
            }
        }

        static void MostrarToast(string titulo, string msg)
        {
            var icon = new NotifyIcon() { Visible = true, Icon = SystemIcons.Information, BalloonTipTitle = titulo, BalloonTipText = msg };
            icon.ShowBalloonTip(5000);
            Task.Delay(10000).ContinueWith(t => icon.Dispose());
        }

        static void GuardarConfig() => File.WriteAllText(configPath, $"{HORA}|{MIN}|{A_CENTRO}|{A_TOAST}|{A_EXTRA}");

        static void CargarConfig()
        {
            if (File.Exists(configPath))
            {
                var d = File.ReadAllText(configPath).Split('|');
                HORA = int.Parse(d[0]); MIN = int.Parse(d[1]); A_CENTRO = int.Parse(d[2]);
            }
        }

        static void Log(string m) => File.AppendAllText(logPath, $"{DateTime.Now}: {m}\n");
    }
}