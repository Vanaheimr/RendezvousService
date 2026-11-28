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

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// 'who': whoever is at a command line of this service right now.
    /// </summary>
    public sealed class WhoCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "",
                             "Whoever is at a command line of this service now: at the console, or over SSH.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "who";

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var now = cli.TimeProvider.GetUtcNow();

            return Task.FromResult<String[]>([
                .. cli.Sessions.All.Select(session =>
                       $"{session.Who} from {session.From}, for {Format.Duration(now - session.Since)}" +
                       (session.Key is String key ? $", key {key}" : "") +
                       (session.Id == cli.Session.Id ? " (you)" : ""))
            ]);

        }

    }

}
