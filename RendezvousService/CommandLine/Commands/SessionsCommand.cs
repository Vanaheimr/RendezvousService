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
    /// 'sessions': every rendezvous open right now.
    /// </summary>
    public sealed class SessionsCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "",
                             "Every rendezvous open now: its ports, profile, state, clients, bytes, age and who opened it.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "sessions";

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var sessions = cli.Manager.Sessions.OrderBy(session => session.CreatedUtc).ToArray();

            if (sessions.Length == 0)
                return Task.FromResult<String[]>([ "No rendezvous is open." ]);

            var now = cli.TimeProvider.GetUtcNow();

            return Task.FromResult<String[]>([
                $"{sessions.Length} rendezvous open:",
                .. sessions.Select(session => "  " + Describe(session, now))
            ]);

        }

        /// <summary>
        /// One rendezvous on one line.
        /// </summary>
        /// <param name="Session">The rendezvous.</param>
        /// <param name="Now">The time now.</param>
        public static String Describe(RendezvousSession  Session,
                                      DateTimeOffset     Now)

            => $"TCP/[{String.Join(", ", Session.Ports)}] {Session.Profile.AsText()}, {Session.State}, " +
               $"{Session.ConnectedClients} client(s), {Format.Bytes(Session.BytesRelayed)}, " +
               $"open for {Format.Duration(Now - Session.CreatedUtc)}, idle for {Format.Duration(Now - Session.LastActivityUtc)}" +
               (Session.EchoToSender          ? ", echoing"                                          : "") +
               (Session.CreatedBy.Count > 0   ? $", opened by {String.Join(", ", Session.CreatedBy)}" : "") +
               (Session.Description is String description ? $": {description}"                    : "");

    }

}
