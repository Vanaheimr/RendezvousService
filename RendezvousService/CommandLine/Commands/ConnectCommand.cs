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
    /// 'connect': open a rendezvous, as ConnectPorts does over the control endpoint.
    /// </summary>
    /// <remarks>
    /// What is typed is turned into the very command text the control protocol
    /// carries, and parsed by its parser: the command line accepts what the
    /// protocol accepts, and says no in the protocol's words. Nothing of it is a
    /// grammar of its own.
    /// </remarks>
    public sealed class ConnectCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "<port|?> <port|?> [...] [Balanced|Interactive|Bulk] [Echo] [\"description\"]",
                             "Open a rendezvous on the given ports - '?' for any free one.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "connect";

        private static readonly String[] Options = [ "Balanced", "Interactive", "Bulk", "Echo", "NoEcho" ];

        /// <summary>
        /// The transfer profiles and the echo flag.
        /// </summary>
        protected override IEnumerable<String> Values(String[] Arguments)
            => Options;

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var ports        = new List<String>();
            var options      = new List<String>();
            String? description = null;

            foreach (var argument in Arguments.Skip(1))
            {

                if (options.Count == 0 && description is null &&
                    (argument == "?" || UInt16.TryParse(argument, out _)))
                {
                    ports.Add(argument);
                }

                else if (Options.Contains(argument, StringComparer.OrdinalIgnoreCase))
                    options.Add(argument);

                else
                    description = description is null ? argument : description + " " + argument;

            }

            if (ports.Count == 0)
                return Task.FromResult<String[]>([ $"Usage: {Help()}" ]);

            // Who opened it, where nobody said what it is for: the log and
            // 'sessions' show the description, and a rendezvous opened here has
            // no key to name it by.
            description ??= $"opened at the command line by {cli.Session.Who}";

            var text = $"ConnectPorts([{String.Join(", ", ports)}]" +
                       String.Concat(options.Select(option => $", {option}")) +
                       $", \"{description.Replace('"', '\'')}\")";

            if (!CommandParser.TryParse(text, out var command, out var error))
                return Task.FromResult<String[]>([ $"Refused: {error.Message}" ]);

            if (command is not ConnectPortsCommand connectPorts)
                return Task.FromResult<String[]>([ $"Refused: '{text}' is no ConnectPorts command." ]);

            return Task.FromResult<String[]>(
                       cli.Manager.TryConnectPorts(connectPorts, out var session, out var response)
                           ? [ "Opened: " + SessionsCommand.Describe(session, cli.TimeProvider.GetUtcNow()) ]
                           : [ $"Refused: {response.Code} {response.Text}" ]
                   );

        }

    }

}
