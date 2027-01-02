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

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// Registers the rendezvous service within a generic host.
    ///
    /// Program.cs calls this and nothing else, so that a test can compose the
    /// very same host - which top-level statements would not allow.
    /// </summary>
    public static class RendezvousServiceCollectionExtensions
    {

        #region AddRendezvousService(this Services, Configuration)

        /// <summary>
        /// Register everything the rendezvous service consists of: its configuration,
        /// validated during startup, the rendezvous manager, the hosted control
        /// endpoint, the command line over SSH, and what systemd is told.
        /// </summary>
        /// <param name="Services">A service collection.</param>
        /// <param name="Configuration">The configuration holding the sections 'Rendezvous' and 'SSH'.</param>
        public static IServiceCollection AddRendezvousService(this IServiceCollection  Services,
                                                              IConfiguration           Configuration)
        {

            Services.AddSingleton(TimeProvider.System);

            Services.AddSingleton<IValidateOptions<RendezvousOptions>, RendezvousOptionsValidator>();

            Services.AddOptions<RendezvousOptions>().
                     Bind(Configuration.GetSection(RendezvousOptions.SectionName)).
                     ValidateOnStart();

            // The library knows nothing about IOptions or dependency injection, the
            // application hands it what it needs. The manager looks after its own
            // timeouts, therefore there is no janitor to register here.
            Services.AddSingleton(serviceProvider => new RendezvousManager(
                                                         serviceProvider.GetRequiredService<IOptions<RendezvousOptions>>().Value,
                                                         serviceProvider.GetRequiredService<TimeProvider>(),
                                                         serviceProvider.GetRequiredService<ILoggerFactory>()
                                                     ));

            // Once, as itself and as a hosted service: the command line asks it
            // where it really listens.
            Services.AddSingleton<ControlServerService>();
            Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ControlServerService>());

            // The command line over SSH, after the control endpoint: hosted
            // services start in the order they were added, so READY=1 below comes
            // once both listen. The command line at the console is Program.cs's,
            // as it needs a terminal and a started host.
            Services.AddSingleton<IValidateOptions<SSHOptions>, SSHOptionsValidator>();

            Services.AddOptions<SSHOptions>().
                     Bind(Configuration.GetSection(SSHOptions.SectionName)).
                     ValidateOnStart();

            Services.AddSingleton<CommandLineSessions>();
            Services.AddSingleton<SSHCommandLineService>();
            Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<SSHCommandLineService>());

            // Under systemd: READY=1 once every hosted service has started - so
            // only once the control endpoint and the SSH server listen - STOPPING=1
            // when the host begins to stop, and the console log in the journal's format, with
            // its severity. Anywhere else - Windows, 'dotnet run', screen - this
            // registers nothing: it only acts when the process is a systemd service
            // or NOTIFY_SOCKET is set.
            Services.AddSystemd();

            return Services;

        }

        #endregion

    }

}
