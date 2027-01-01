using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Windows.Forms;

namespace Softbox
{
    static class Program
    {
        static readonly string Name = "Softbox-" + System.Diagnostics.Process.GetCurrentProcess().SessionId;

        [STAThread]
        static int Main(string[] args)
        {
            Command cmd;
            try { cmd = Command.Parse(args); }
            catch (FormatException e) { MessageBox.Show(e.Message, "Softbox"); return 2; }

            bool first;
            using (Mutex mutex = new Mutex(true, "Local\\" + Name, out first))
            {
                if (!first) return Send(args.Length == 0 ? new string[] { "open" } : args);
                if (cmd.Verb == "off" || cmd.Verb == "quit") return 0;

                System.Windows.Application wpf = new System.Windows.Application();
                wpf.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
                App app = new App(new Settings(Settings.DefaultPath));
                wpf.SessionEnding += delegate { app.Shutdown(); };

                Thread pipe = new Thread(delegate() { Listen(wpf, app); });
                pipe.IsBackground = true;
                pipe.Start();

                wpf.Startup += delegate
                {
                    if (args.Length > 0 && cmd.Verb != "background") app.Run(cmd);
                    else if (args.Length == 0) app.OpenFlyout();
                };
                wpf.Run();
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        // A second copy hands its command to the one already running
        static int Send(string[] args)
        {
            try
            {
                using (NamedPipeClientStream c = new NamedPipeClientStream(".", Name, PipeDirection.Out))
                {
                    c.Connect(3000);
                    using (StreamWriter w = new StreamWriter(c)) w.Write(string.Join("\n", args));
                }
                return 0;
            }
            catch (TimeoutException) { return 1; }
            catch (IOException) { return 1; }
        }

        static void Listen(System.Windows.Application wpf, App app)
        {
            while (true)
            {
                try
                {
                    using (NamedPipeServerStream s = new NamedPipeServerStream(Name, PipeDirection.In))
                    {
                        s.WaitForConnection();
                        string text;
                        using (StreamReader r = new StreamReader(s)) text = r.ReadToEnd();
                        Command c = Command.Parse(text.Split('\n'));
                        wpf.Dispatcher.BeginInvoke(new Action(delegate { app.Run(c); }));
                    }
                }
                catch (FormatException) { }
                catch (IOException) { Thread.Sleep(200); }
            }
        }
    }
}
