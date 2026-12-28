using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Threading;
using Aurora.IO;

namespace Serialtest
{
    /// <summary>
    /// Checks Aurora.IO.Serial with a real device: open, receive, close, dispose and open again
    /// </summary>
    internal static class Program
    {
        private const int ShownLines = 5;

        private static string m_Port = string.Empty;
        private static int m_BaudRate = 9600;
        private static int m_Seconds = 5;
        private static string? m_TextToSend;
        private static int m_Failed;
        private static bool m_AnyData;

        private static int Main(string[] args)
        {
            if (!ParseArguments(args))
            {
                ShowUsage();
                return 2;
            }

            Console.WriteLine($"Testing {m_Port} with {m_BaudRate} baud, 8N1, on .NET {Environment.Version}");
            Console.WriteLine(m_TextToSend == null ? "Nothing is sent to the device." : $"'{m_TextToSend}' and CR LF is sent in every round.");

            int first = TestInstance("1. first instance", true, out WeakReference reference, out bool opened);
            if (!opened)
            {
                Console.WriteLine();
                Console.WriteLine("The port could not be opened, test stopped. Is it used by another program?");
                return 1;
            }
            CheckReleased(reference);

            int second = TestInstance("2. new instance after Dispose", false, out reference, out _);
            CheckReleased(reference);
            if (first > 0)
                Report("new instance receives data", second > 0);

            Console.WriteLine();
            Console.WriteLine("3. open and dispose 10 times");
            int succeeded = 0;
            for (int i = 0; i < 10; i++)
            {
                using (Serial serial = new Serial())
                {
                    if (serial.Open(m_Port, m_BaudRate).GetAwaiter().GetResult())
                        succeeded++;
                }
            }
            Report($"opened {succeeded} of 10 times", succeeded == 10);

            Console.WriteLine();
            if (!m_AnyData)
                Console.WriteLine("NOTE: no data was received, receiving is not tested. Let the device send data or use --send.");
            Console.WriteLine(m_Failed == 0 ? "RESULT: OK" : $"RESULT: {m_Failed} check(s) FAILED");
            return m_Failed == 0 ? 0 : 1;
        }

        /// <summary>
        /// Own method, so that no local variable keeps the instance alive afterwards
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int TestInstance(string title, bool reopen, out WeakReference reference, out bool opened)
        {
            Console.WriteLine();
            Console.WriteLine(title);
            int lines = 0;
            Serial serial = new Serial();
            reference = new WeakReference(serial);
            serial.Error += text => Console.WriteLine($"   error: {text}");
            serial.LinesReceived += line =>
            {
                int number = Interlocked.Increment(ref lines);
                if (number <= ShownLines)
                    Console.WriteLine($"   received: {line}");
                else if (number == ShownLines + 1)
                    Console.WriteLine("   received: ...");
            };

            opened = serial.Open(m_Port, m_BaudRate).GetAwaiter().GetResult();
            Report("open", opened && serial.Connected);
            if (opened)
            {
                Receive(serial);
                int received = Volatile.Read(ref lines);
                Console.WriteLine($"   {received} line(s) received");

                if (reopen)
                {
                    Report("close", serial.Close() && !serial.Connected);
                    Report("open the same instance again", serial.Open(m_Port, m_BaudRate).GetAwaiter().GetResult());
                    Interlocked.Exchange(ref lines, 0);
                    Receive(serial);
                    int again = Volatile.Read(ref lines);
                    Console.WriteLine($"   {again} line(s) received");
                    if (received > 0)
                        Report("same instance receives data again", again > 0);
                    received += again;
                }
                lines = received;
            }

            Stopwatch watch = Stopwatch.StartNew();
            serial.Dispose();
            Report($"dispose took {watch.ElapsedMilliseconds} ms", watch.ElapsedMilliseconds < 2000);
            if (lines > 0)
                m_AnyData = true;
            return lines;
        }

        private static void Receive(Serial serial)
        {
            if (m_TextToSend != null)
                serial.SendData(m_TextToSend);
            Console.WriteLine($"   waiting {m_Seconds} s for data ...");
            Thread.Sleep(m_Seconds * 1000);
        }

        private static void CheckReleased(WeakReference reference)
        {
            // a running receiver thread would keep the instance alive
            Report("receiver thread ended", WaitFor(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !reference.IsAlive;
            }));
            Report("port is free for other programs", WaitFor(() =>
            {
                try
                {
                    using (SerialPort port = new SerialPort(m_Port, m_BaudRate))
                        port.Open();
                    return true;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.IO.IOException)
                {
                    return false;
                }
            }));
        }

        private static bool WaitFor(Func<bool> condition)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.ElapsedMilliseconds > 3000)
                    return false;
                Thread.Sleep(50);
            }
            return true;
        }

        private static void Report(string text, bool ok)
        {
            if (!ok)
                m_Failed++;
            Console.WriteLine($"   [{(ok ? "OK" : "FAILED")}] {text}");
        }

        private static bool ParseArguments(string[] args)
        {
            if (args.Length == 0 || args[0].StartsWith("-"))
                return false;
            m_Port = args[0];
            int index = 1;
            if (args.Length > 1 && !args[1].StartsWith("-"))
            {
                if (!int.TryParse(args[1], out m_BaudRate) || m_BaudRate <= 0)
                    return false;
                index = 2;
            }
            for (; index < args.Length; index += 2)
            {
                if (index + 1 >= args.Length)
                    return false;
                switch (args[index])
                {
                    case "--send":
                        m_TextToSend = args[index + 1];
                        break;
                    case "--seconds":
                        if (!int.TryParse(args[index + 1], out m_Seconds) || m_Seconds < 1 || m_Seconds > 3600)
                            return false;
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        private static void ShowUsage()
        {
            Console.WriteLine("Usage: Serialtest <port> [baud rate, default 9600] [--seconds <wait for data, default 5>] [--send <text>]");
            string[] ports = SerialPort.GetPortNames();
            Console.WriteLine(ports.Length == 0 ? "No serial ports found." : $"Available ports: {string.Join(", ", ports)}");
        }
    }
}
