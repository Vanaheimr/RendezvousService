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
    /// 'disconnect': close a rendezvous, as DisconnectPorts does over the control
    /// endpoint - any of them: the command line is a trusted caller.
    /// </summary>
    public sealed class DisconnectCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "<port> [...]",
                             "Close the rendezvous that holds the given port(s), whoever opened it.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "disconnect";

        /// <summary>
        /// The ports of the rendezvous open now.
        /// </summary>
        protected override IEnumerable<String> Values(String[] Arguments)

            => cli.Manager.Sessions.
                   SelectMany(session => session.Ports).
                   Select    (port    => port.ToString()).
                   Order();

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var ports = Arguments.Skip(1).ToArray();

            if (ports.Length == 0 || ports.Any(port => !UInt16.TryParse(port, out _)))
                return Task.FromResult<String[]>([ $"Usage: {Help()}" ]);

            var text = $"DisconnectPorts([{String.Join(", ", ports)}], \"closed at the command line by {cli.Session.Who.Replace('"', '\'')}\")";

            if (!CommandParser.TryParse(text, out var command, out var error))
                return Task.FromResult<String[]>([ $"Refused: {error.Message}" ]);

            if (command is not DisconnectPortsCommand disconnectPorts)
                return Task.FromResult<String[]>([ $"Refused: '{text}' is no DisconnectPorts command." ]);

            return Task.FromResult<String[]>(
                       cli.Manager.TryDisconnectPorts(disconnectPorts, out var session, out var response)
                           ? [ $"Closed: TCP/[{String.Join(", ", session.Ports)}]" ]
                           : [ $"Refused: {response.Code} {response.Text}" ]
                   );

        }

    }

}
