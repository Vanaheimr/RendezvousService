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

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using org.GraphDefined.Vanaheimr.CLI;
using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;
using org.GraphDefined.Vanaheimr.Hermod.SSH;
using org.GraphDefined.Vanaheimr.Hermod.SSH.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// The command line of the service over SSH: the same as at the console, on
    /// whatever terminal signed in - and the only one there is where the service
    /// runs without a terminal of its own, under systemd above all.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Hermod's SSH server, with a shell handler and nothing else: no exec, no
    /// SFTP, no tunnels, no shell of the machine. Whoever signs in gets the
    /// command line, on their terminal through Styx's VT100Terminal, with Tab,
    /// Up and Down and a history of their own. 'quit' and Ctrl+D leave the
    /// session; the service keeps running.
    /// </para>
    /// <para>
    /// Signing in takes one of the keys in SSH:AuthorizedKeys or
    /// SSH:AuthorizedKeysFile, and nothing else - no passwords. The login name
    /// is what the history and 'who' call the session.
    /// </para>
    /// <para>
    /// Started after the control endpoint, so that READY=1 comes once both
    /// listen; a taken SSH port fails the start as a taken control port does.
    /// </para>
    /// </remarks>
    public sealed class SSHCommandLineService : IHostedService, IAsyncDisposable
    {

        #region Data

        private readonly RendezvousManager     manager;
        private readonly RendezvousOptions     rendezvousOptions;
        private readonly SSHOptions            sshOptions;
        private readonly CommandLineSessions   sessions;
        private readonly ControlServerService  controlServerService;
        private readonly TimeProvider          timeProvider;
        private readonly ILogger               logger;

        private          SshServer?            server;
        private          IPPort?               reservedPort;
        private readonly Lock                  reservedPortLock = new();

        #endregion

        #region Properties

        /// <summary>
        /// Where the SSH server listens, once it does; null otherwise.
        /// </summary>
        public IPSocket?  LocalEndPoint
            => server?.LocalEndPoint;

        /// <summary>
        /// The public key the SSH server says who it is with, once it listens.
        /// </summary>
        public Byte[]?    HostKey       { get; private set; }

        /// <summary>
        /// Where the private host key is kept: SSH:HostKeyFile, or in the state
        /// directory. The histories of the sessions are kept beside it.
        /// </summary>
        public String     HostKeyPath
            => Path.GetFullPath(sshOptions.HostKeyFile ?? Path.Combine(StateDirectory.Path, SSHOptions.HostKeyFileName));

        #endregion

        #region Constructor(s)

        /// <summary>
        /// Create the command line over SSH.
        /// </summary>
        /// <param name="Manager">The rendezvous the commands are about.</param>
        /// <param name="RendezvousOptions">The configuration of the rendezvous service.</param>
        /// <param name="SSHOptions">The configuration of the command line over SSH.</param>
        /// <param name="Sessions">Every command line being typed at right now.</param>
        /// <param name="ControlServerService">The hosted control endpoint, for where it listens.</param>
        /// <param name="TimeProvider">The clock.</param>
        /// <param name="LoggerFactory">A logger factory.</param>
        public SSHCommandLineService(RendezvousManager            Manager,
                                     IOptions<RendezvousOptions>  RendezvousOptions,
                                     IOptions<SSHOptions>         SSHOptions,
                                     CommandLineSessions          Sessions,
                                     ControlServerService         ControlServerService,
                                     TimeProvider                 TimeProvider,
                                     ILoggerFactory               LoggerFactory)
        {

            this.manager               = Manager;
            this.rendezvousOptions     = RendezvousOptions.Value;
            this.sshOptions            = SSHOptions.Value;
            this.sessions              = Sessions;
            this.controlServerService  = ControlServerService;
            this.timeProvider          = TimeProvider;
            this.logger                = LoggerFactory.CreateLogger<SSHCommandLineService>();

            // Reserve a fixed SSH port before the control endpoint starts, so no
            // rendezvous can claim it in the window before StartAsync binds it.
            if (this.sshOptions.Enabled && !this.sshOptions.Port.IsZero)
                ReservePort(this.sshOptions.Port);

        }

        #endregion


        #region StartAsync(CancellationToken)

        /// <summary>
        /// Start the SSH server, with the host key of this service - made now if
        /// there is none yet.
        /// </summary>
        /// <param name="CancellationToken">A token to cancel starting.</param>
        public async Task StartAsync(CancellationToken CancellationToken)
        {

            if (!sshOptions.Enabled)
            {
                logger.LogInformation("The command line is not served over SSH ({Section}:{Property} is false).",
                                      SSHOptions.SectionName, nameof(SSHOptions.Enabled));
                return;
            }

            var hostKey        = await LoadOrCreateHostKey(CancellationToken);
            var authorizedKeys = await AuthorizedKeys(CancellationToken);

            HostKey = hostKey.PublicKeyBlob;

            var newServer = new SshServer(new SshServerOptions {
                                HostKeys             = [ hostKey ],
                                Authenticator        = SshUserAuthenticator.ForAuthorizedKeys(authorizedKeys, timeProvider),
                                ShellHandler         = ServeCommandLine,
                                ShutdownGracePeriod  = TimeSpan.FromSeconds(3)
                            });

            try
            {
                await newServer.StartAsync(new IPSocket(IPAddress.Parse(sshOptions.Address), sshOptions.Port),
                                           CancellationToken);
            }
            catch
            {
                await newServer.DisposeAsync();
                throw;
            }

            server = newServer;

            if (server.LocalEndPoint is IPSocket local)
                ReservePort(local.Port);

            var fingerprint = $"{hostKey.AlgorithmNames[0]} {SshFingerprint.Sha256(hostKey.PublicKeyBlob)}";

            if (authorizedKeys.Count == 0)
                logger.LogWarning("The command line is served over SSH on {EndPoint}, host key {HostKey} - but no key may sign in yet: " +
                                  "add one to {Section}:{Property}.",
                                  server.LocalEndPoint, fingerprint, SSHOptions.SectionName, nameof(SSHOptions.AuthorizedKeys));

            else
                logger.LogInformation("The command line is served over SSH on {EndPoint}, host key {HostKey}; {Count} key(s) may sign in.",
                                      server.LocalEndPoint, fingerprint, authorizedKeys.Count);

        }

        #endregion

        #region StopAsync(CancellationToken)

        /// <summary>
        /// Stop the SSH server: every session is told and given a moment to say
        /// goodbye, then its connection ends.
        /// </summary>
        /// <param name="CancellationToken">A token to cancel stopping.</param>
        public async Task StopAsync(CancellationToken CancellationToken)
        {

            var stopping = Interlocked.Exchange(ref server, null);

            if (stopping is not null)
                await stopping.DisposeAsync().AsTask().WaitAsync(CancellationToken);

            ReleaseReservedPort();

        }

        #endregion


        #region (private) LoadOrCreateHostKey(CancellationToken)

        /// <summary>
        /// The host key of this service: read where it is, made where there is none.
        /// </summary>
        /// <remarks>
        /// One that is there and can not be read fails the start. Making a new one
        /// instead would be a new identity, which every client that knew the old
        /// one rightly takes for an impostor. Its directory is the service's
        /// alone (0700), the file itself 0600 - Hermod writes it so.
        /// </remarks>
        private async Task<ISshHostKey> LoadOrCreateHostKey(CancellationToken CancellationToken)
        {

            var path      = HostKeyPath;
            var directory = Path.GetDirectoryName(path)!;
            var existed   = File.Exists(path);

            if (!Directory.Exists(directory))
            {
                if (OperatingSystem.IsWindows())
                    Directory.CreateDirectory(directory);
                else
                    Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            try
            {

                var key = await SshKeyGenerator.LoadOrCreateHostKeyAsync(path, CancellationToken: CancellationToken);

                if (!existed)
                    logger.LogInformation("A host key was made for the SSH server: {HostKey}, kept in '{Path}'.",
                                          $"{key.AlgorithmNames[0]} {SshFingerprint.Sha256(key.PublicKeyBlob)}", path);

                return key;

            }
            catch (Exception problem) when (existed)
            {
                throw new InvalidOperationException(
                          $"The SSH host key in '{path}' could not be read: {problem.Message} " +
                          "Repair it, or remove it for a new one - which every client that knows this service will take for another machine.",
                          problem
                      );
            }

        }

        #endregion

        #region (private) AuthorizedKeys(CancellationToken)

        /// <summary>
        /// The keys that may sign in: SSH:AuthorizedKeys, and the lines of
        /// SSH:AuthorizedKeysFile. Both were validated at the start.
        /// </summary>
        private async Task<IReadOnlyList<AuthorizedKey>> AuthorizedKeys(CancellationToken CancellationToken)
        {

            var keys = new List<AuthorizedKey>();

            foreach (var line in sshOptions.AuthorizedKeys)
                if (AuthorizedKeysFile.TryParseLine(line, out var key) && key is not null)
                    keys.Add(key);

            if (sshOptions.AuthorizedKeysFile is String file)
                keys.AddRange(AuthorizedKeysFile.Parse(await File.ReadAllTextAsync(file, CancellationToken)));

            return keys;

        }

        #endregion

        #region (private) ServeCommandLine(Context, CancellationToken)

        /// <summary>
        /// What somebody signed in over SSH gets: the command line, on their
        /// terminal, until they leave, close their window, or the service stops.
        /// </summary>
        /// <param name="Context">The session.</param>
        /// <param name="CancellationToken">Fires when the session is over, or the service is stopping.</param>
        private async ValueTask<Int32> ServeCommandLine(SshShellContext    Context,
                                                        CancellationToken  CancellationToken)
        {

            var signedIn = Context.Session;

            // Without a terminal there is nothing to type at: the line editor
            // draws the prompt by moving the cursor.
            if (Context.Size is not SshWindowSize size)
            {
                await Context.WriteAsync("This is the command line of the rendezvous service, and it wants a terminal: " +
                                         "connect with ssh -t, or with PuTTY.\r\n",
                                         CancellationToken);
                return 1;
            }

            var who      = signedIn.Username.ToString();
            var from     = signedIn.Peer?.ToString() ?? "somewhere";
            var since    = timeProvider.GetUtcNow();
            var session  = new CommandLineSession(signedIn.ConnectionId, who, from, signedIn.PublicKeyFingerprint, since);

            await using var terminal = new VT100Terminal((bytes, ct) => Context.WriteAsync(bytes, ct),
                                                         Width:         Columns(size),
                                                         TimeProvider:  timeProvider);

            Context.WindowChanged += changed => terminal.Width = Columns(changed);
            Context.Signalled     += signal  => { if (signal is "INT" or "TERM") terminal.Interrupt(); };

            using var cli = new RendezvousCLI(terminal,
                                              manager,
                                              rendezvousOptions,
                                              sessions,
                                              session,
                                              timeProvider,
                                              RendezvousCLI.HistoryPathOf(who, Path.GetDirectoryName(HostKeyPath))) {
                                  ControlServer  = controlServerService.ControlServer,
                                  SSHEndPoint    = () => LocalEndPoint?.ToString()
                              };

            sessions.Began(session);

            logger.LogInformation("'{Who}' signed in to the command line over SSH from {From}, key {Key}.",
                                  who, from, signedIn.PublicKeyFingerprint);

            var reading = terminal.ReadFromAsync(Context.Input, CancellationToken);

            try
            {

                terminal.WriteLine($"RendezvousService: signed in as '{who}' from {from}.");
                terminal.WriteLine("Type 'help' for what can be typed here; 'quit' or Ctrl+D leaves, and the service keeps running.");
                terminal.WriteLine();

                await cli.Run(CancellationToken);

                if (Context.Stopping.IsCancellationRequested && !Context.Closed.IsCancellationRequested)
                {
                    terminal.WriteLine();
                    terminal.WriteLine("The rendezvous service is shutting down.");
                }

                if (!Context.Closed.IsCancellationRequested)
                    await terminal.FlushAsync().WaitAsync(TimeSpan.FromSeconds(2));

            }
            catch (Exception) when (Context.Closed.IsCancellationRequested || CancellationToken.IsCancellationRequested)
            {
                // The window was closed in the middle of something.
            }
            catch (IOException)
            {
                // The far end stopped taking what it was sent.
            }
            catch (TimeoutException)
            {
                // The goodbye did not get through in time; the session ends regardless.
            }
            finally
            {

                sessions.Ended(session.Id);

                logger.LogInformation("'{Who}' left the command line over SSH after {Duration}.",
                                      who, Format.Duration(timeProvider.GetUtcNow() - since));

            }

            _ = reading.ContinueWith(task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);

            return 0;

        }

        #endregion

        #region (private static) Columns(Size)

        /// <summary>
        /// How wide the terminal is: what the client said - and 80 where it said
        /// 0, which OpenSSH does when its own output is not a terminal.
        /// </summary>
        private static Int32 Columns(SshWindowSize Size)

            => Size.Columns is > 0 and < 10000
                   ? (Int32) Size.Columns
                   : 80;

        #endregion


        #region DisposeAsync()

        /// <summary>
        /// Stop the SSH server, where it still runs.
        /// </summary>
        public async ValueTask DisposeAsync()
        {

            var stopping = Interlocked.Exchange(ref server, null);

            if (stopping is not null)
                await stopping.DisposeAsync();

            ReleaseReservedPort();

        }

        #region (private) ReservePort(Port) / ReleaseReservedPort()

        private void ReservePort(IPPort Port)
        {

            lock (reservedPortLock)
            {

                if (reservedPort is not null)
                    return;

                manager.ReserveDataPort(Port);
                reservedPort = Port;

            }

        }

        private void ReleaseReservedPort()
        {

            lock (reservedPortLock)
            {

                if (reservedPort is not IPPort port)
                    return;

                reservedPort = null;
                manager.ReleaseDataPort(port);

            }

        }

        #endregion

        #endregion

    }

}
