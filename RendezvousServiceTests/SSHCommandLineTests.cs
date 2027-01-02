/*
 * Copyright (c) 2010-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of Vanaheimr RendezvousService <https://www.github.com/Vanaheimr/RendezvousService>
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Text;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using org.GraphDefined.Vanaheimr.Illias;
using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;
using org.GraphDefined.Vanaheimr.Hermod.SSH;
using org.GraphDefined.Vanaheimr.Hermod.SSH.Client;
using org.GraphDefined.Vanaheimr.Rendezvous.Service;

#endregion

namespace org.GraphDefined.Vanaheimr.RendezvousService.Tests
{

    /// <summary>
    /// Tests for the command line over SSH: the host as Program.cs composes it,
    /// and a real SSH client signing in to it.
    /// </summary>
    [TestFixture]
    public class SSHCommandLineTests
    {

        #region (private) Data

        private static readonly SshPty Xterm = new ("xterm", new SshWindowSize(100, 30), new Dictionary<Byte, UInt32>());

        private String       directory  = null!;
        private ISshHostKey  userKey    = null!;

        #endregion

        #region SetUp() / TearDown()

        [SetUp]
        public void SetUp()
        {

            // A state directory of its own per test: the host key, and nothing
            // next to the tests themselves.
            directory = Path.Combine(Path.GetTempPath(), $"rendezvous-ssh-{Guid.NewGuid():N}");
            userKey   = SshHostKey.GenerateEd25519();

        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }

        #endregion

        #region (private) StartHost(params Settings)

        /// <summary>
        /// Start the host as Program.cs composes it, with the command line over
        /// SSH on any free port, and the user key of this test authorized.
        /// </summary>
        private async Task<IHost> StartHost(params (String Key, String Value)[] Settings)
        {

            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

            builder.Configuration.AddInMemoryCollection(
                                      [
                                          new ("Rendezvous:ControlAddress",   "127.0.0.1"),
                                          new ("Rendezvous:ControlPort",      "0"),
                                          new ("Rendezvous:DataAddress",      "127.0.0.1"),
                                          new ("Rendezvous:AutoMaintenance",  "false"),
                                          new ("SSH:Enabled",                 "true"),
                                          new ("SSH:Address",                 "127.0.0.1"),
                                          new ("SSH:Port",                    "0"),
                                          new ("SSH:HostKeyFile",             Path.Combine(directory, SSHOptions.HostKeyFileName)),
                                          new ("SSH:AuthorizedKeys:0",        SshPublicKey.FromHostKey(userKey, "tester").ToAuthorizedKeyLine())
                                      ]
                                  ).
                                  AddInMemoryCollection(
                                      Settings.Select(setting => new KeyValuePair<String, String?>(setting.Key, setting.Value))
                                  );

            builder.Services.AddRendezvousService(builder.Configuration);

            var host = builder.Build();

            await host.StartAsync();

            return host;

        }

        #endregion

        #region (private) Connect(Host, Key = null)

        /// <summary>
        /// Sign in to the command line of the given host, with the user key of
        /// this test or the given one, as 'achim'.
        /// </summary>
        private ValueTask<SSHClient> Connect(IHost         Host,
                                             ISshHostKey?  Key = null)
        {

            var service = Host.Services.GetRequiredService<SSHCommandLineService>();

            return SSHClient.Connect("127.0.0.1",
                                     service.LocalEndPoint!.Value.Port,
                                     new SSHClientOptions {
                                         Username       = User_Id.Parse("achim"),
                                         VerifyHostKey  = blob => blob.AsSpan().SequenceEqual(service.HostKey),
                                         Credentials    = [ Key ?? userKey ]
                                     });

        }

        #endregion

        #region (private) ShellReader

        /// <summary>
        /// Reads what a shell writes, up to one text after the other.
        /// </summary>
        /// <param name="Shell">The shell to read from.</param>
        private sealed class ShellReader(SshClientShell Shell)
        {

            private readonly Decoder  decoder  = Encoding.UTF8.GetDecoder();
            private          String   unread   = "";

            /// <summary>
            /// Read until the shell has written the given text, and return all of
            /// it up to there. What arrived together with it is kept for the next
            /// call: how much comes at once is up to the network.
            /// </summary>
            /// <param name="Text">The text to wait for.</param>
            public async Task<String> ReadUntil(String Text)
            {

                var buffer = new Byte[4096];
                var chars  = new Char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];

                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

                while (true)
                {

                    var found = unread.IndexOf(Text, StringComparison.Ordinal);

                    if (found >= 0)
                    {
                        var upToText = unread[..(found + Text.Length)];
                        unread = unread[upToText.Length..];
                        return upToText;
                    }

                    var read = 0;

                    try
                    {
                        read = await Shell.Output.ReadAsync(buffer, timeout.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        Assert.Fail($"The shell did not write '{Text}' within ten seconds, only: '{unread}'");
                    }

                    if (read == 0)
                        Assert.Fail($"The shell closed before it wrote '{Text}', after: '{unread}'");

                    unread += new String(chars, 0, decoder.GetChars(buffer, 0, read, chars, 0));

                }

            }

        }

        #endregion


        [Test]
        public async Task TheCommandLineIsServedOverSSH()
        {

            using var host = await StartHost();

            try
            {

                await using var client = await Connect(host);
                await using var shell  = await client.OpenShell(Xterm);
                var             reader = new ShellReader(shell);

                var greeting = await reader.ReadUntil(RendezvousCLI.Prompt);

                await shell.WriteAsync("connect ? ? \"over ssh\"\r");
                var opened   = await reader.ReadUntil("Opened: ");
                opened      += await reader.ReadUntil(RendezvousCLI.Prompt);

                await shell.WriteAsync("who\r");
                var who      = await reader.ReadUntil("(you)");

                // The exit status is there a moment after the channel closed, or before.
                await shell.WriteAsync("quit\r");
                await shell.Closed.WaitAsync(TimeSpan.FromSeconds(10));
                var exitStatus = await shell.ExitStatus.WaitAsync(TimeSpan.FromSeconds(10));

                var manager  = host.Services.GetRequiredService<RendezvousManager>();
                var control  = host.Services.GetServices<IHostedService>().OfType<ControlServerService>().Single();

                Assert.Multiple(() => {
                    Assert.That(greeting,                    Does.Contain("signed in as 'achim'"));
                    Assert.That(opened,                      Does.Contain("over ssh"));
                    Assert.That(manager.Count,               Is.EqualTo(1),
                                "What is typed over SSH must do what it says.");
                    Assert.That(manager.Sessions.Single().Description, Is.EqualTo("over ssh"));
                    Assert.That(who,                         Does.Contain("achim from 127.0.0.1"));
                    Assert.That(exitStatus,                  Is.EqualTo(0));
                    Assert.That(control.ControlServer.IsRunning, Is.True,
                                "'quit' over SSH leaves the session, and the service keeps running.");
                    Assert.That(host.Services.GetRequiredService<CommandLineSessions>().All, Is.Empty,
                                "A session that left is no longer in 'who'.");
                });

            }
            finally
            {
                await host.StopAsync();
            }

        }

        [Test]
        public async Task AKeyThatIsNotAuthorizedIsNotLetIn()
        {

            using var host = await StartHost();

            try
            {

                Assert.That(async () => { await using var _ = await Connect(host, SshHostKey.GenerateEd25519()); },
                            Throws.Exception,
                            "Only the keys in SSH:AuthorizedKeys may sign in.");

            }
            finally
            {
                await host.StopAsync();
            }

        }

        [Test]
        public async Task WithoutATerminalTheSessionIsToldWhyAndEnds()
        {

            using var host = await StartHost();

            try
            {

                await using var client = await Connect(host);
                await using var shell  = await client.OpenShell();

                var said = await new ShellReader(shell).ReadUntil("ssh -t");
                await shell.Closed.WaitAsync(TimeSpan.FromSeconds(10));
                var exitStatus = await shell.ExitStatus.WaitAsync(TimeSpan.FromSeconds(10));

                Assert.Multiple(() => {
                    Assert.That(said,               Does.Contain("wants a terminal"));
                    Assert.That(exitStatus,         Is.EqualTo(1));
                });

            }
            finally
            {
                await host.StopAsync();
            }

        }

        [Test]
        public async Task TheHostKeyIsKeptAcrossStarts()
        {

            // A new host key at every start would be a new identity each time,
            // which every client that knew the old one rightly takes for an impostor.
            Byte[]? first;
            Byte[]? second;

            using (var host = await StartHost())
            {
                first = host.Services.GetRequiredService<SSHCommandLineService>().HostKey;
                await host.StopAsync();
            }

            using (var host = await StartHost())
            {
                second = host.Services.GetRequiredService<SSHCommandLineService>().HostKey;
                await host.StopAsync();
            }

            Assert.Multiple(() => {
                Assert.That(first,  Is.Not.Null);
                Assert.That(second, Is.EqualTo(first));
                Assert.That(File.Exists(Path.Combine(directory, SSHOptions.HostKeyFileName)), Is.True);
            });

            if (!OperatingSystem.IsWindows())
                Assert.That(File.GetUnixFileMode(Path.Combine(directory, SSHOptions.HostKeyFileName)),
                            Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite),
                            "Whoever can read the private host key can pass for this service.");

        }

        [Test]
        public async Task TheSSHPortIsNeverUsedForARendezvous()
        {

            using var host = await StartHost();

            try
            {

                var sshPort = host.Services.GetRequiredService<SSHCommandLineService>().LocalEndPoint!.Value.Port;
                var manager = host.Services.GetRequiredService<RendezvousManager>();

                var opened = manager.TryConnectPorts(
                                 new ConnectPortsCommand([PortSpecification.Fixed(sshPort), PortSpecification.Random]),
                                 out _,
                                 out var response
                             );

                Assert.Multiple(() => {
                    Assert.That(opened,        Is.False);
                    Assert.That(response.Code, Is.EqualTo(ResponseCode.PortNotAllowed),
                                "The SSH port lies inside the default data port range and must be reserved against rendezvous.");
                });

            }
            finally
            {
                await host.StopAsync();
            }

        }

        [Test]
        public async Task SwitchedOffNothingListens()
        {

            using var host = await StartHost(("SSH:Enabled", "false"));

            try
            {
                Assert.That(host.Services.GetRequiredService<SSHCommandLineService>().LocalEndPoint, Is.Null);
            }
            finally
            {
                await host.StopAsync();
            }

        }

    }

}
