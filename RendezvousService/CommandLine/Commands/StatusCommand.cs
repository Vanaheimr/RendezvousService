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

using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// 'status': what the service was built from, and the configuration in effect.
    /// </summary>
    public sealed class StatusCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "",
                             "What this service was built from, where it listens, its limits and timeouts.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "status";

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var options  = cli.Options;

            // Where it really listens: port 0 in the configuration is any free one.
            var control  = cli.ControlServer?.LocalSocket?.ToString() ?? $"{options.ControlAddress}:{options.ControlPort}";
            var ssh      = cli.SSHEndPoint?.Invoke() ?? "not served";

            return Task.FromResult<String[]>([
                $"Built from          {String.Join(", ", BuildProvenance.BuiltFrom())}",
                $"Control endpoint    {control}, {options.ControlKeys.Count} key(s), {options.RequiredSignatures} signature(s) required",
                $"Command line (SSH)  {ssh}",
                $"Rendezvous ports    {options.MinDataPort} - {options.MaxDataPort} on {options.DataAddress}",
                $"Rendezvous          {cli.Manager.Count} of at most {options.MaxSessions} open, at most {options.MaxPortsPerSession} ports each",
                $"Timeouts            rendezvous {options.RendezvousTimeout}, idle {options.IdleTimeout}",
                $"Default profile     {options.DefaultProfile.AsText()}",
                $"Command lines       {cli.Sessions.All.Count} in use - 'who' says by whom"
            ]);

        }

    }

}
