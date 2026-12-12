using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Malco.Diagnostics;

namespace Malco.Panel
{
    internal sealed class PanelServer : IDisposable
    {
        private const int ReadTimeoutMs = 5000;

        private readonly PanelSite _site;
        private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
        private volatile bool _stopped;

        public PanelServer(PanelSite site)
        {
            _site = site;
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            new Thread(Accept) { IsBackground = true, Name = "Malco settings tab" }.Start();
        }

        public int Port { get; }
        public string BaseUrl => "http://127.0.0.1:" + Port + "/";

        public void Dispose()
        {
            _stopped = true;
            _listener.Stop();
        }

        private void Accept()
        {
            while (!_stopped)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception error) when (error is SocketException || error is ObjectDisposedException || error is InvalidOperationException)
                {
                    if (!_stopped) AppLog.Warn("settings tab server stopped: " + error.Message);
                    return;
                }

                ThreadPool.UnsafeQueueUserWorkItem(Serve, client, false);
            }
        }

        private void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var stream = client.GetStream();
                    stream.ReadTimeout = ReadTimeoutMs;
                    stream.WriteTimeout = ReadTimeoutMs;
                    Write(stream, Handle(stream));
                }
                catch (Exception error) when (error is IOException || error is SocketException || error is ObjectDisposedException)
                {
                }
                catch (Exception error)
                {
                    AppLog.Error("settings tab request failed", error);
                }
            }
        }

        private PanelResponse Handle(Stream stream)
        {
            var head = ReadHead(stream, out var leftover);
            if (head == null) return PanelResponse.Empty(400);
            var lines = head.Split("\r\n");
            var parts = lines[0].Split(' ');
            if (parts.Length != 3 || !parts[1].StartsWith('/')) return PanelResponse.Empty(400);
            var method = parts[0];

            var length = 0;
            for (var index = 1; index < lines.Length; index++)
            {
                var colon = lines[index].IndexOf(':');
                if (colon > 0 && string.Equals(lines[index].Substring(0, colon).Trim(), "Content-Length", StringComparison.OrdinalIgnoreCase) &&
                    (!int.TryParse(lines[index].Substring(colon + 1).Trim(), out length) || length < 0))
                {
                    return PanelResponse.Empty(400);
                }
            }

            var body = ReadBody(stream, leftover, length);
            var target = parts[1].Substring(1);
            var mark = target.IndexOf('?');
            var path = mark < 0 ? target : target.Substring(0, mark);
            var query = Query(mark < 0 ? string.Empty : target.Substring(mark + 1));
            return _site.Handle(method, path, query, body);
        }

        private static string ReadHead(Stream stream, out byte[] leftover)
        {
            leftover = Array.Empty<byte>();
            var buffer = new byte[4096];
            var used = 0;
            while (true)
            {
                if (used == buffer.Length) Array.Resize(ref buffer, buffer.Length * 2);
                var read = stream.Read(buffer, used, buffer.Length - used);
                if (read == 0) return null;
                var searchFrom = Math.Max(0, used - 3);
                used += read;
                for (var index = searchFrom; index + 3 < used; index++)
                {
                    if (buffer[index] == '\r' && buffer[index + 1] == '\n' && buffer[index + 2] == '\r' && buffer[index + 3] == '\n')
                    {
                        leftover = buffer.AsSpan(index + 4, used - index - 4).ToArray();
                        return Encoding.ASCII.GetString(buffer, 0, index);
                    }
                }
            }
        }

        private static byte[] ReadBody(Stream stream, byte[] leftover, int length)
        {
            var body = new byte[length];
            var used = Math.Min(length, leftover.Length);
            Array.Copy(leftover, body, used);
            while (used < length)
            {
                var read = stream.Read(body, used, length - used);
                if (read == 0) throw new IOException("request body ended early");
                used += read;
            }

            return body;
        }

        private static Dictionary<string, string> Query(string text)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var equals = pair.IndexOf('=');
                var key = Uri.UnescapeDataString(equals < 0 ? pair : pair.Substring(0, equals));
                result[key] = equals < 0 ? string.Empty : Uri.UnescapeDataString(pair.Substring(equals + 1).Replace('+', ' '));
            }

            return result;
        }

        // The tab runs inside the game's page, a different origin, so every answer carries the cross-origin header.
        private static void Write(Stream stream, PanelResponse response)
        {
            var head = new StringBuilder();
            head.Append("HTTP/1.1 ").Append(response.Status).Append(' ').Append(Reason(response.Status)).Append("\r\n");
            if (response.Type != null) head.Append("Content-Type: ").Append(response.Type).Append("\r\n");
            head.Append("Content-Length: ").Append(response.Body.Length).Append("\r\n");
            head.Append("Access-Control-Allow-Origin: *\r\n");
            head.Append("Cache-Control: no-store\r\nConnection: close\r\n\r\n");
            var bytes = Encoding.ASCII.GetBytes(head.ToString());
            stream.Write(bytes, 0, bytes.Length);
            stream.Write(response.Body, 0, response.Body.Length);
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 404: return "Not Found";
                default: return "Bad Request";
            }
        }
    }
}
