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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Systemd;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// The command line at the console of this process: in Visual Studio, in a
    /// terminal, in screen - wherever somebody can type at the service.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Not under systemd, and not where there is no terminal: started from a
    /// service manager, a script or in CI, the process has no terminal on its
    /// input, Console.ReadKey throws rather than waiting, and there would be
    /// nobody to type anyway. The output counts too: the prompt is drawn by
    /// moving the cursor, and with the output going into a file or a pipe there
    /// is no cursor to move. Then the service simply runs, and SSH is how it is
    /// typed at.
    /// </para>
    /// <para>
    /// 'quit', Ctrl+D and Ctrl+C stop the service: whoever is at its console
    /// started it. Over SSH 'quit' only leaves the session.
    /// </para>
    /// </remarks>
    public static class LocalConsole
    {

        #region IsAvailable

        /// <summary>
        /// Whether somebody can type at the console of this process: there is a
        /// terminal on both its input and its output, and systemd did not start it.
        /// </summary>
        public static Boolean IsAvailable

            => !Console.IsInputRedirected  &&
               !Console.IsOutputRedirected &&
               !SystemdHelpers.IsSystemdService();

        #endregion

        #region RunAsync(Host, Console)

        /// <summary>
        /// The command line at the console, until 'quit', Ctrl+D or the service
        /// is told to stop - which 'quit' and Ctrl+D then do.
        /// </summary>
        /// <param name="Host">The started host.</param>
        /// <param name="Console">The console, shared with the log.</param>
        public static async Task RunAsync(IHost          Host,
                                          SharedConsole  Console)
        {

            var services      = Host.Services;
            var lifetime      = services.GetRequiredService<IHostApplicationLifetime>();
            var sessions      = services.GetRequiredService<CommandLineSessions>();
            var timeProvider  = services.GetRequiredService<TimeProvider>();
            var logger        = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(LocalConsole).FullName!);
            var session       = new CommandLineSession("console", "console", "local", null, timeProvider.GetUtcNow());

            using var cli     = new RendezvousCLI(services.GetRequiredService<RendezvousManager>(),
                                                  services.GetRequiredService<IOptions<RendezvousOptions>>().Value,
                                                  sessions,
                                                  session,
                                                  timeProvider,
                                                  RendezvousCLI.HistoryPathOf(null)) {
                                    ControlServer  = services.GetRequiredService<ControlServerService>().ControlServer,
                                    SSHEndPoint    = () => services.GetRequiredService<SSHCommandLineService>().LocalEndPoint?.ToString()
                                };

            var stopping      = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var _       = lifetime.ApplicationStopping.Register(() => stopping.TrySetResult());

            sessions.Began(session);

            Console.Write(() => {
                System.Console.WriteLine();
                System.Console.WriteLine("Type 'help' for what can be typed here, 'quit' or Ctrl+C to stop the service.");
                System.Console.WriteLine();
            });

            // From here the log asks the command line for the screen.
            Console.ShareWith(cli.WriteBlock);

            var promptLeft = false;

            try
            {

                // On a thread of its own, because Console.ReadKey blocks the one
                // it is called on.
                var typing = Task.Run(() => cli.Run(lifetime.ApplicationStopping));

                await Task.WhenAny(typing, stopping.Task);

                if (typing.IsFaulted)
                {

                    // A command line that broke is not somebody asking for the
                    // service to stop. The log goes back to the console first:
                    // the command line's way of writing may be what broke.
                    Console.ShareWith(null);

                    logger.LogWarning("The command line at the console stopped working: {Problem} " +
                                      "The service keeps running; Ctrl+C stops it, and SSH still has a command line.",
                                      typing.Exception?.GetBaseException().Message.ReplaceLineEndings(" "));

                    await stopping.Task;

                }

                else if (typing.IsCompleted)
                    lifetime.StopApplication();

                else
                    promptLeft = true;

            }
            finally
            {

                // The console back to the log alone. A prompt left standing -
                // Ctrl+C or SIGTERM stopped the service while somebody was typing -
                // would otherwise be put back under every entry the shutdown
                // writes. Its line is ended first.
                Console.ShareWith(null);

                if (promptLeft)
                    Console.Write(() => System.Console.WriteLine());

                sessions.Ended(session.Id);

            }

        }

        #endregion

    }

}
