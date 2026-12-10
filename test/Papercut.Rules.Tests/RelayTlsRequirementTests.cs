// Papercut
//
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2026 Jaben Cargman
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Net;
using System.Net.Sockets;
using System.Text;
using AwesomeAssertions;
using NUnit.Framework;
using Papercut.Rules.App.Relaying;
using Papercut.Rules.Domain.Relaying;

namespace Papercut.Rules.Tests;

/// <summary>
///     A relay that doesn't offer STARTTLS (or whose offer was stripped on the way)
///     must never receive the rule's password in the clear.
/// </summary>
[TestFixture]
public class RelayTlsRequirementTests
{
    private const string Password = "probe-secret-7fce";

    [Test]
    public async Task Password_is_not_sent_when_the_server_offers_no_starttls()
    {
        await using var server = PlainSmtpServer.Start();

        var rule = new RelayRule
        {
            SmtpServer = "127.0.0.1",
            SmtpPort = server.Port,
            SmtpUsername = "probe-user",
            SmtpPassword = Password,
            SmtpUseSSL = false
        };

        var connect = async () =>
        {
            using var client = await rule.CreateConnectedSmtpClientAsync(CancellationToken.None);
        };

        await connect.Should().ThrowAsync<Exception>();

        var transcript = await server.TranscriptAsync();
        transcript.Should().NotContain("AUTH", "credentials must wait for TLS");
        transcript.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes($"\0probe-user\0{Password}")));
    }

    [Test]
    public async Task Without_a_password_a_plain_server_still_works()
    {
        await using var server = PlainSmtpServer.Start();

        var rule = new RelayRule { SmtpServer = "127.0.0.1", SmtpPort = server.Port, SmtpUseSSL = false };

        using var client = await rule.CreateConnectedSmtpClientAsync(CancellationToken.None);

        client.IsConnected.Should().BeTrue();
    }

    /// <summary>Answers EHLO with AUTH PLAIN and no STARTTLS, and records what the client sends.</summary>
    private sealed class PlainSmtpServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;

        private readonly Task<string> _session;

        private PlainSmtpServer(TcpListener listener)
        {
            _listener = listener;
            _session = Task.Run(RunAsync);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public static PlainSmtpServer Start()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return new PlainSmtpServer(listener);
        }

        public async Task<string> TranscriptAsync() =>
            await _session.WaitAsync(TimeSpan.FromSeconds(10));

        private async Task<string> RunAsync()
        {
            var transcript = new StringBuilder();

            using var socket = await _listener.AcceptTcpClientAsync();
            await using var stream = socket.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII);
            await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };

            await writer.WriteLineAsync("220 relay-probe.invalid ESMTP ready");

            while (await reader.ReadLineAsync() is { } line)
            {
                transcript.AppendLine(line);

                var command = line.Split(' ')[0].ToUpperInvariant();

                switch (command)
                {
                    case "EHLO":
                        await writer.WriteLineAsync("250-relay-probe.invalid");
                        await writer.WriteLineAsync("250-AUTH PLAIN");
                        await writer.WriteLineAsync("250 SIZE 1000000");
                        break;
                    case "AUTH":
                        await writer.WriteLineAsync("235 2.7.0 Authentication successful");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("221 bye");
                        return transcript.ToString();
                    default:
                        await writer.WriteLineAsync("502 not implemented");
                        break;
                }
            }

            return transcript.ToString();
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();

            try
            {
                await _session.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch
            {
                // the session ends however the client left
            }
        }
    }
}
